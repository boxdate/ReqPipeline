using System.Text.RegularExpressions;
using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.Core.Graph;

/// <summary>
/// Per-node lint diagnostic summary attached to a graph node in <see cref="TraceGraphViewModel"/>.
/// </summary>
public sealed record GraphLintNodeAnnotation(
    string NodeId,
    LintSeverity HighestSeverity,
    int ErrorCount,
    int WarningCount,
    IReadOnlyList<LintDiagnostic> Diagnostics,
    string QuickFixRoute,
    string QuickFixLabel);

/// <summary>
/// High-contrast conflict edge synthesized for pairwise LINT-008 requirement guard conflicts.
/// </summary>
public sealed record GraphLintConflictEdge(
    string Id,
    string Source,
    string Target,
    string RuleId,
    LintSeverity Severity,
    string Label,
    string Message);

/// <summary>
/// Complete deterministic mapping of <see cref="GraphLinter"/> diagnostics onto a
/// <see cref="TraceGraphViewModel"/>.
/// </summary>
public sealed record GraphLintOverlayResult(
    int TotalErrorCount,
    int TotalWarningCount,
    IReadOnlyDictionary<string, GraphLintNodeAnnotation> NodeAnnotations,
    IReadOnlyList<GraphLintConflictEdge> ConflictEdges,
    IReadOnlyList<LintDiagnostic> AllDiagnostics,
    IReadOnlyList<LintDiagnostic> UnmappedDiagnostics);

/// <summary>
/// Maps static <see cref="GraphLinter"/> diagnostics to graph node severity badges,
/// quick-fix navigation targets, and LINT-008 conflict edges.
/// Pure deterministic function with zero UI dependencies.
/// </summary>
public static class GraphLintOverlay
{
    public const string ConflictEdgeRelation = "LintConflict";

    private static readonly Regex ConflictPeerRegex = new(
        @"Conflicts with requirement '([^']+)'(?:\s+under\s+[^\(]+\(([^)]+)\))?",
        RegexOptions.Compiled);

    public static GraphLintOverlayResult Build(
        KnowledgeGraphDocument document,
        TraceGraphViewModel viewModel,
        IReadOnlyList<LintDiagnostic>? precomputedDiagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(viewModel);

        var diagnostics = precomputedDiagnostics is not null
            ? precomputedDiagnostics.ToList()
            : GraphLinter.Lint(document);

        var totalErrors = diagnostics.Count(d => d.Severity == LintSeverity.Error);
        var totalWarnings = diagnostics.Count(d => d.Severity == LintSeverity.Warning);

        var nodesById = new Dictionary<string, TraceGraphNode>(StringComparer.Ordinal);
        foreach (var node in viewModel.Nodes)
        {
            if (!string.IsNullOrWhiteSpace(node.Id))
            {
                nodesById.TryAdd(node.Id, node);
            }
        }

        // Map FreeTextEscapeRecord ID -> owning RequirementId so escape diagnostics surface on the requirement node
        var escapeToReqId = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var escape in document.EscapeRecords)
        {
            if (!string.IsNullOrWhiteSpace(escape.Id) && !string.IsNullOrWhiteSpace(escape.RequirementId))
            {
                escapeToReqId.TryAdd(escape.Id, escape.RequirementId);
            }
        }

        var diagnosticsByNodeId = new Dictionary<string, List<LintDiagnostic>>(StringComparer.Ordinal);
        var unmapped = new List<LintDiagnostic>();
        var conflictEdgesById = new Dictionary<string, GraphLintConflictEdge>(StringComparer.Ordinal);

        foreach (var diag in diagnostics)
        {
            var resolvedNodeId = ResolveTargetNodeId(diag.TargetId, nodesById, escapeToReqId);
            if (resolvedNodeId is null)
            {
                unmapped.Add(diag);
                continue;
            }

            if (!diagnosticsByNodeId.TryGetValue(resolvedNodeId, out var list))
            {
                list = [];
                diagnosticsByNodeId[resolvedNodeId] = list;
            }
            list.Add(diag);

            // Synthesize deduplicated conflict edge for LINT-008 pairs when both requirements are in the graph
            if (string.Equals(diag.RuleId, GraphLinter.RuleRequirementConflict, StringComparison.Ordinal))
            {
                TryRegisterConflictEdge(resolvedNodeId, diag, nodesById, conflictEdgesById);
            }
        }

        var nodeAnnotations = new Dictionary<string, GraphLintNodeAnnotation>(StringComparer.Ordinal);
        foreach (var kv in diagnosticsByNodeId.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var nodeId = kv.Key;
            var nodeDiags = kv.Value
                .OrderBy(d => d.Severity) // Error (0) before Warning (1)
                .ThenBy(d => d.RuleId, StringComparer.Ordinal)
                .ThenBy(d => d.Message, StringComparer.Ordinal)
                .ToList();

            var errorCount = nodeDiags.Count(d => d.Severity == LintSeverity.Error);
            var warningCount = nodeDiags.Count(d => d.Severity == LintSeverity.Warning);
            var highestSeverity = errorCount > 0 ? LintSeverity.Error : LintSeverity.Warning;
            var (route, label) = ResolveQuickFixNavigation(nodesById[nodeId], nodeDiags);

            nodeAnnotations[nodeId] = new GraphLintNodeAnnotation(
                NodeId: nodeId,
                HighestSeverity: highestSeverity,
                ErrorCount: errorCount,
                WarningCount: warningCount,
                Diagnostics: nodeDiags,
                QuickFixRoute: route,
                QuickFixLabel: label);
        }

        var sortedConflictEdges = conflictEdgesById.Values
            .OrderBy(e => e.Source, StringComparer.Ordinal)
            .ThenBy(e => e.Target, StringComparer.Ordinal)
            .ToList();

        var sortedUnmapped = unmapped
            .OrderBy(d => d.Severity)
            .ThenBy(d => d.RuleId, StringComparer.Ordinal)
            .ThenBy(d => d.TargetId, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .ToList();

        return new GraphLintOverlayResult(
            TotalErrorCount: totalErrors,
            TotalWarningCount: totalWarnings,
            NodeAnnotations: nodeAnnotations,
            ConflictEdges: sortedConflictEdges,
            AllDiagnostics: diagnostics,
            UnmappedDiagnostics: sortedUnmapped);
    }

    /// <summary>
    /// Resolves the authoring route and button label for a single diagnostic on a graph node.
    /// </summary>
    public static (string Route, string Label) ResolveQuickFixForDiagnostic(
        TraceGraphNode node,
        LintDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(diagnostic);

        if (node.Kind == TraceGraphNodeKinds.Glossary
            || diagnostic.RuleId is GraphLinter.RuleUnusedGlossaryTerm
                or GraphLinter.RuleGlossarySymbolConvention
                or GraphLinter.RuleGlossaryValueLabelsIntegrity
                or GraphLinter.RuleFsmCompleteness)
        {
            return ("/glossary", "Fix in Glossary");
        }

        if (diagnostic.RuleId == GraphLinter.RuleBehaviorFieldIntegrity
            || (diagnostic.RuleId == GraphLinter.RuleMissingReference
                && diagnostic.Message.Contains("BehaviorCatalog", StringComparison.Ordinal)))
        {
            return ("/behaviors", "Fix in Behaviors");
        }

        if (node.Kind == TraceGraphNodeKinds.Journey)
        {
            return ("/journey", "Fix in Journey");
        }

        return ("/", "Fix in Workbench");
    }

    private static string? ResolveTargetNodeId(
        string? targetId,
        Dictionary<string, TraceGraphNode> nodesById,
        Dictionary<string, string> escapeToReqId)
    {
        if (string.IsNullOrWhiteSpace(targetId))
        {
            return null;
        }

        if (nodesById.ContainsKey(targetId))
        {
            return targetId;
        }

        if (escapeToReqId.TryGetValue(targetId, out var reqId) && nodesById.ContainsKey(reqId))
        {
            return reqId;
        }

        return null;
    }

    private static void TryRegisterConflictEdge(
        string sourceReqId,
        LintDiagnostic diagnostic,
        Dictionary<string, TraceGraphNode> nodesById,
        Dictionary<string, GraphLintConflictEdge> conflictEdgesById)
    {
        var match = ConflictPeerRegex.Match(diagnostic.Message);
        if (!match.Success)
        {
            return;
        }

        var peerId = match.Groups[1].Value;
        if (string.IsNullOrWhiteSpace(peerId)
            || string.Equals(sourceReqId, peerId, StringComparison.Ordinal)
            || !nodesById.ContainsKey(peerId))
        {
            return;
        }

        var (first, second) = string.Compare(sourceReqId, peerId, StringComparison.Ordinal) < 0
            ? (sourceReqId, peerId)
            : (peerId, sourceReqId);

        var edgeId = $"edge:{ConflictEdgeRelation}:{first}<->{second}";
        if (conflictEdgesById.ContainsKey(edgeId))
        {
            return;
        }

        var reason = match.Groups[2].Success && !string.IsNullOrWhiteSpace(match.Groups[2].Value)
            ? match.Groups[2].Value.Trim()
            : "guard conflict";

        conflictEdgesById[edgeId] = new GraphLintConflictEdge(
            Id: edgeId,
            Source: first,
            Target: second,
            RuleId: GraphLinter.RuleRequirementConflict,
            Severity: LintSeverity.Error,
            Label: $"{GraphLinter.RuleRequirementConflict}: {reason}",
            Message: diagnostic.Message);
    }

    private static (string Route, string Label) ResolveQuickFixNavigation(
        TraceGraphNode node,
        List<LintDiagnostic> nodeDiagnostics)
    {
        if (nodeDiagnostics.Count > 0)
        {
            return ResolveQuickFixForDiagnostic(node, nodeDiagnostics[0]);
        }

        return node.TargetRoute switch
        {
            "/glossary" => ("/glossary", "Fix in Glossary"),
            "/behaviors" => ("/behaviors", "Fix in Behaviors"),
            "/journey" => ("/journey", "Fix in Journey"),
            _ => ("/", "Fix in Workbench")
        };
    }
}
