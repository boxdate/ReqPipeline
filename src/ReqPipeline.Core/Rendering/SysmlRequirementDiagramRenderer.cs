using System.Text;
using System.Text.RegularExpressions;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Rendering;

public sealed class SysmlRequirementDiagramOptions
{
    public string? RationaleIdFilter { get; init; }
    public bool IncludeAtomics { get; init; } = true;
    public bool IncludeVerificationLinks { get; init; } = true;
    public bool IncludeJourneys { get; init; } = false;
    public int MaxTitleLength { get; init; } = 28;
}

public static partial class SysmlRequirementDiagramRenderer
{
    private const string VerifyEdgeColor = "#0D9488";
    private const string TestEdgeColor = "#2563EB";
    private const string DeriveEdgeColor = "#A8A29E";

    [GeneratedRegex("[^A-Za-z0-9_]+")]
    private static partial Regex InvalidNodeIdCharsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public static string Render(
        KnowledgeGraphDocument document,
        SysmlRequirementDiagramOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= new SysmlRequirementDiagramOptions();

        var filter = string.IsNullOrWhiteSpace(options.RationaleIdFilter)
            ? null
            : options.RationaleIdFilter.Trim();

        var behaviorCatalogById = new Dictionary<string, BehaviorDefinition>(StringComparer.Ordinal);
        foreach (var def in document.BehaviorCatalog)
        {
            if (!string.IsNullOrWhiteSpace(def.BehaviorDefId))
            {
                behaviorCatalogById.TryAdd(def.BehaviorDefId, def);
            }
        }

        // 1. Select visible rationales
        var visibleRationales = document.Rationales
            .Where(r => !string.IsNullOrWhiteSpace(r.Id))
            .Where(r => filter is null || string.Equals(r.Id, filter, StringComparison.Ordinal))
            .ToList();
        var visibleRationaleIds = new HashSet<string>(
            visibleRationales.Select(r => r.Id),
            StringComparer.Ordinal);

        // 2. Select visible composites
        var allComposites = document.Requirements
            .Where(r => !string.IsNullOrWhiteSpace(r.Id) && r.NodeKind == RequirementNodeKind.Composite)
            .ToList();

        var visibleComposites = allComposites
            .Where(c => filter is null || c.RationaleRefs.Any(r => string.Equals(r, filter, StringComparison.Ordinal)))
            .ToList();
        var visibleCompositeIds = new HashSet<string>(
            visibleComposites.Select(c => c.Id),
            StringComparer.Ordinal);

        // 3. Select visible atomics (when IncludeAtomics is enabled)
        var visibleAtomics = new List<CanonicalRequirementNode>();
        if (options.IncludeAtomics)
        {
            foreach (var req in document.Requirements)
            {
                if (string.IsNullOrWhiteSpace(req.Id) || req.NodeKind != RequirementNodeKind.Atomic)
                {
                    continue;
                }

                var hasVisibleParent = !string.IsNullOrWhiteSpace(req.ParentRequirementId)
                    && visibleCompositeIds.Contains(req.ParentRequirementId);

                if (filter is null)
                {
                    visibleAtomics.Add(req);
                }
                else if (hasVisibleParent
                    || (string.IsNullOrWhiteSpace(req.ParentRequirementId)
                        && req.RationaleRefs.Any(r => string.Equals(r, filter, StringComparison.Ordinal))))
                {
                    visibleAtomics.Add(req);
                }
            }
        }

        // 4. Select visible Achievement Criteria (when IncludeVerificationLinks is enabled)
        var visibleAcs = new List<AchievementCriterion>();
        if (options.IncludeVerificationLinks)
        {
            foreach (var ac in document.AchievementCriteria)
            {
                if (string.IsNullOrWhiteSpace(ac.Id))
                {
                    continue;
                }

                if (filter is null)
                {
                    visibleAcs.Add(ac);
                }
                else
                {
                    var matchesRationale = string.Equals(ac.RationaleId, filter, StringComparison.Ordinal);
                    var verifiesVisibleComposite = ac.LinkedCompositeIds.Any(id => visibleCompositeIds.Contains(id));
                    if (matchesRationale || verifiesVisibleComposite)
                    {
                        visibleAcs.Add(ac);
                    }
                }
            }
        }

        // 5. Select visible Journeys (when IncludeVerificationLinks && IncludeJourneys are enabled)
        var visibleJourneys = new List<UserJourney>();
        if (options.IncludeVerificationLinks && options.IncludeJourneys && visibleAcs.Count > 0)
        {
            var referencedJourneyIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ac in visibleAcs)
            {
                foreach (var jrnId in ac.LinkedJourneyIds)
                {
                    if (!string.IsNullOrWhiteSpace(jrnId))
                    {
                        referencedJourneyIds.Add(jrnId);
                    }
                }
            }

            foreach (var journey in document.Journeys)
            {
                if (!string.IsNullOrWhiteSpace(journey.Id) && referencedJourneyIds.Contains(journey.Id))
                {
                    visibleJourneys.Add(journey);
                }
            }
        }

        // 0-item safe handling: return empty string so UI renders EmptyState without calling Mermaid.
        if (visibleRationales.Count == 0
            && visibleComposites.Count == 0
            && visibleAtomics.Count == 0
            && visibleAcs.Count == 0
            && visibleJourneys.Count == 0)
        {
            return string.Empty;
        }

        var usedNodeIds = new HashSet<string>(StringComparer.Ordinal);
        var rationaleNodeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var compositeNodeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var atomicNodeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var acNodeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var journeyNodeIds = new Dictionary<string, string>(StringComparer.Ordinal);

        var rationaleClassMembers = new List<string>();
        var compositeClassMembers = new List<string>();
        var atomicClassMembers = new List<string>();
        var prohibitClassMembers = new List<string>();
        var verificationClassMembers = new List<string>();
        var journeyClassMembers = new List<string>();

        var sb = new StringBuilder();
        sb.AppendLine("flowchart TB");

        // Emit Rationale nodes (rounded rectangle)
        foreach (var rat in visibleRationales)
        {
            var nodeId = AllocateNodeId("rat", rat.Id, usedNodeIds);
            if (!rationaleNodeIds.TryAdd(rat.Id, nodeId))
            {
                continue;
            }

            var label = BuildNodeLabel("«rationale»", rat.Id, rat.Title, options.MaxTitleLength);
            sb.AppendLine($"    {nodeId}(\"{label}\")");
            rationaleClassMembers.Add(nodeId);
        }

        // Emit Composite requirement nodes (rectangle)
        foreach (var comp in visibleComposites)
        {
            var nodeId = AllocateNodeId("req", comp.Id, usedNodeIds);
            if (!compositeNodeIds.TryAdd(comp.Id, nodeId))
            {
                continue;
            }

            var label = BuildNodeLabel("«requirement»", comp.Id, comp.Title, options.MaxTitleLength);
            sb.AppendLine($"    {nodeId}[\"{label}\"]");
            compositeClassMembers.Add(nodeId);
        }

        // Emit Atomic requirement nodes (rectangle; Prohibit vs normal)
        foreach (var atomic in visibleAtomics)
        {
            var nodeId = AllocateNodeId("req", atomic.Id, usedNodeIds);
            if (!atomicNodeIds.TryAdd(atomic.Id, nodeId))
            {
                continue;
            }

            var isProhibit = IsProhibitRequirement(atomic, behaviorCatalogById);
            var stereotype = isProhibit ? "«prohibit»" : "«requirement»";
            var label = BuildNodeLabel(stereotype, atomic.Id, atomic.Title, options.MaxTitleLength);
            sb.AppendLine($"    {nodeId}[\"{label}\"]");

            if (isProhibit)
            {
                prohibitClassMembers.Add(nodeId);
            }
            else
            {
                atomicClassMembers.Add(nodeId);
            }
        }

        // Emit Achievement Criterion nodes (subroutine / double-bordered rectangle)
        foreach (var ac in visibleAcs)
        {
            var nodeId = AllocateNodeId("ac", ac.Id, usedNodeIds);
            if (!acNodeIds.TryAdd(ac.Id, nodeId))
            {
                continue;
            }

            var label = BuildNodeLabel("«verification»", ac.Id, ac.Title, options.MaxTitleLength);
            sb.AppendLine($"    {nodeId}[[\"{label}\"]]");
            verificationClassMembers.Add(nodeId);
        }

        // Emit Journey nodes (stadium shape)
        foreach (var journey in visibleJourneys)
        {
            var nodeId = AllocateNodeId("jrn", journey.Id, usedNodeIds);
            if (!journeyNodeIds.TryAdd(journey.Id, nodeId))
            {
                continue;
            }

            var label = BuildNodeLabel("«testCase / E2E»", journey.Id, journey.Title, options.MaxTitleLength);
            sb.AppendLine($"    {nodeId}([\"{label}\"])");
            journeyClassMembers.Add(nodeId);
        }

        // Emit edges and track 0-based edge index for deterministic linkStyle coloring
        var edgeIndex = 0;
        var linkStyles = new List<(int Index, string Color)>();
        var emittedEdges = new HashSet<string>(StringComparer.Ordinal);

        // 1. Rationale --> Composite (solid)
        foreach (var comp in visibleComposites)
        {
            if (!compositeNodeIds.TryGetValue(comp.Id, out var compNodeId))
            {
                continue;
            }

            foreach (var ratId in comp.RationaleRefs)
            {
                if (rationaleNodeIds.TryGetValue(ratId, out var ratNodeId))
                {
                    var key = $"{ratNodeId}-->{compNodeId}";
                    if (emittedEdges.Add(key))
                    {
                        sb.AppendLine($"    {ratNodeId} --> {compNodeId}");
                        edgeIndex++;
                    }
                }
            }
        }

        // 2. Composite --> Atomic (solid), or Rationale --> orphan Atomic (solid)
        foreach (var atomic in visibleAtomics)
        {
            if (!atomicNodeIds.TryGetValue(atomic.Id, out var atomicNodeId))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(atomic.ParentRequirementId)
                && compositeNodeIds.TryGetValue(atomic.ParentRequirementId, out var parentNodeId))
            {
                var key = $"{parentNodeId}-->{atomicNodeId}";
                if (emittedEdges.Add(key))
                {
                    sb.AppendLine($"    {parentNodeId} --> {atomicNodeId}");
                    edgeIndex++;
                }
            }
            else
            {
                foreach (var ratId in atomic.RationaleRefs)
                {
                    if (rationaleNodeIds.TryGetValue(ratId, out var ratNodeId))
                    {
                        var key = $"{ratNodeId}-->{atomicNodeId}";
                        if (emittedEdges.Add(key))
                        {
                            sb.AppendLine($"    {ratNodeId} --> {atomicNodeId}");
                            edgeIndex++;
                        }
                    }
                }
            }
        }

        // 3. AC -. "«verify»" .-> Composite (teal dashed)
        //    and Rationale -. "«derive»" .-> AC (light gray dashed) when AC has no linked visible Composite
        foreach (var ac in visibleAcs)
        {
            if (!acNodeIds.TryGetValue(ac.Id, out var acNodeId))
            {
                continue;
            }

            var linkedCompositeCount = 0;
            foreach (var compId in ac.LinkedCompositeIds)
            {
                if (compositeNodeIds.TryGetValue(compId, out var compNodeId))
                {
                    var key = $"{acNodeId}-verify->{compNodeId}";
                    if (emittedEdges.Add(key))
                    {
                        sb.AppendLine($"    {acNodeId} -. \"«verify»\" .-> {compNodeId}");
                        linkStyles.Add((edgeIndex, VerifyEdgeColor));
                        edgeIndex++;
                        linkedCompositeCount++;
                    }
                }
            }

            if (linkedCompositeCount == 0
                && !string.IsNullOrWhiteSpace(ac.RationaleId)
                && rationaleNodeIds.TryGetValue(ac.RationaleId, out var ratNodeId))
            {
                var key = $"{ratNodeId}-derive->{acNodeId}";
                if (emittedEdges.Add(key))
                {
                    sb.AppendLine($"    {ratNodeId} -. \"«derive»\" .-> {acNodeId}");
                    linkStyles.Add((edgeIndex, DeriveEdgeColor));
                    edgeIndex++;
                }
            }

            // 4. AC -. "«test»" .-> Journey (blue dashed)
            if (options.IncludeJourneys)
            {
                foreach (var jrnId in ac.LinkedJourneyIds)
                {
                    if (journeyNodeIds.TryGetValue(jrnId, out var jrnNodeId))
                    {
                        var key = $"{acNodeId}-test->{jrnNodeId}";
                        if (emittedEdges.Add(key))
                        {
                            sb.AppendLine($"    {acNodeId} -. \"«test»\" .-> {jrnNodeId}");
                            linkStyles.Add((edgeIndex, TestEdgeColor));
                            edgeIndex++;
                        }
                    }
                }
            }
        }

        // Emit Warm CUD classDefs
        sb.AppendLine("    classDef rationale fill:#F3F1EC,stroke:#A8A29E,stroke-width:1.5px,color:#292524;");
        sb.AppendLine("    classDef composite fill:#FFFFFF,stroke:#57534E,stroke-width:2px,color:#1C1917;");
        sb.AppendLine("    classDef atomic fill:#FFFFFF,stroke:#D6D3CD,stroke-width:1px,color:#292524;");
        sb.AppendLine("    classDef prohibit fill:#FEF2F2,stroke:#DC2626,stroke-width:1.5px,color:#991B1B;");
        sb.AppendLine("    classDef verification fill:#F0FDFA,stroke:#0D9488,stroke-width:1.5px,stroke-dasharray:5 3,color:#115E59;");
        sb.AppendLine("    classDef journey fill:#EFF6FF,stroke:#2563EB,stroke-width:1.5px,color:#1E40AF;");

        AppendClassAssignment(sb, rationaleClassMembers, "rationale");
        AppendClassAssignment(sb, compositeClassMembers, "composite");
        AppendClassAssignment(sb, atomicClassMembers, "atomic");
        AppendClassAssignment(sb, prohibitClassMembers, "prohibit");
        AppendClassAssignment(sb, verificationClassMembers, "verification");
        AppendClassAssignment(sb, journeyClassMembers, "journey");

        // Emit deterministic linkStyle directives
        foreach (var (idx, color) in linkStyles)
        {
            sb.AppendLine($"    linkStyle {idx} stroke:{color},stroke-width:1.6px;");
        }

        return sb.ToString().TrimEnd();
    }

    private static bool IsProhibitRequirement(
        CanonicalRequirementNode req,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById)
    {
        if (req.Behavior is null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(req.Behavior.BehaviorDefRef)
            && behaviorCatalogById.TryGetValue(req.Behavior.BehaviorDefRef, out var def))
        {
            return def.Effect == SemanticEffect.Prohibit;
        }

        return !string.IsNullOrWhiteSpace(req.Behavior.ProhibitedBehaviorDefRef);
    }

    private static string AllocateNodeId(string prefix, string rawId, HashSet<string> usedNodeIds)
    {
        var sanitized = InvalidNodeIdCharsRegex().Replace(rawId.Trim(), "_").Trim('_');
        var baseId = string.IsNullOrEmpty(sanitized)
            ? $"{prefix}_item"
            : $"{prefix}_{sanitized}";

        var candidate = baseId;
        var suffix = 2;
        while (!usedNodeIds.Add(candidate))
        {
            candidate = $"{baseId}_{suffix}";
            suffix++;
        }

        return candidate;
    }

    private static string BuildNodeLabel(string stereotype, string id, string? title, int maxTitleLength)
    {
        var safeId = EscapeMermaidText(NormalizeSingleLine(id));
        var normalizedTitle = NormalizeSingleLine(title);

        if (string.IsNullOrEmpty(normalizedTitle))
        {
            return $"{stereotype}<br/>{safeId}";
        }

        var truncatedTitle = Truncate(normalizedTitle, maxTitleLength);
        var safeTitle = EscapeMermaidText(truncatedTitle);
        return $"{stereotype}<br/>{safeId}<br/>{safeTitle}";
    }

    private static string NormalizeSingleLine(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return WhitespaceRegex().Replace(value.Trim(), " ");
    }

    private static string Truncate(string value, int maxLength)
    {
        if (maxLength <= 0 || value.Length <= maxLength)
        {
            return value;
        }

        return string.Concat(value.AsSpan(0, maxLength), "…");
    }

    private static string EscapeMermaidText(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }

    private static void AppendClassAssignment(StringBuilder sb, List<string> nodeIds, string className)
    {
        if (nodeIds.Count == 0)
        {
            return;
        }

        sb.AppendLine($"    class {string.Join(",", nodeIds)} {className};");
    }
}
