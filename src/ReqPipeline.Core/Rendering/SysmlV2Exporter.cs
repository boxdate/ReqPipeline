using System.Text;
using System.Text.RegularExpressions;
using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Rendering;

public enum SysmlV2ExportScope
{
    Full,
    RequirementsOnly,
    StateMachinesOnly
}

public enum SysmlV2IdentifierMode
{
    AsciiWithDocComments
}

public sealed class SysmlV2ExportOptions
{
    public SysmlV2ExportScope Scope { get; init; } = SysmlV2ExportScope.Full;
    public SysmlV2IdentifierMode IdentifierMode { get; init; } = SysmlV2IdentifierMode.AsciiWithDocComments;
}

public static partial class SysmlV2Exporter
{
    private static readonly HashSet<string> SysmlReservedKeywords = new(StringComparer.Ordinal)
    {
        "about", "abstract", "accept", "action", "actor", "after", "alias", "all", "allocate",
        "allocation", "analysis", "and", "as", "assert", "assign", "assume", "at", "attribute",
        "bind", "binding", "by", "calc", "case", "comment", "concern", "connect", "connection",
        "constraint", "decide", "def", "default", "defined", "dependency", "derived", "do", "doc",
        "else", "end", "entry", "enum", "event", "exhibit", "exit", "expose", "false", "feature",
        "filter", "first", "flow", "for", "fork", "frame", "from", "hastype", "if", "implies",
        "import", "in", "include", "individual", "inout", "interface", "istype", "item", "join",
        "language", "library", "locale", "loop", "merge", "message", "meta", "metadata", "nonunique",
        "not", "null", "objective", "occurrence", "of", "or", "ordered", "out", "package", "parallel",
        "part", "perform", "port", "private", "protected", "public", "redefines", "ref", "references",
        "render", "rendering", "rep", "require", "requirement", "return", "satisfy", "send", "snapshot",
        "specializes", "stakeholder", "standard", "state", "subject", "subsets", "succession", "terminate",
        "then", "timeslice", "to", "transition", "true", "until", "use", "variant", "variation",
        "verification", "verify", "via", "view", "viewpoint", "when", "while", "xor"
    };

    [GeneratedRegex("[^A-Za-z0-9_]+")]
    private static partial Regex InvalidIdentCharsRegex();

    [GeneratedRegex("_+")]
    private static partial Regex MultiUnderscoreRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public static string Export(
        KnowledgeGraphDocument document,
        SysmlV2ExportScope scope = SysmlV2ExportScope.Full)
    {
        return Export(document, new SysmlV2ExportOptions { Scope = scope });
    }

    public static string Export(
        KnowledgeGraphDocument document,
        SysmlV2ExportOptions? options)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= new SysmlV2ExportOptions();

        var glossaryById = new Dictionary<string, ApprovedGlossaryTerm>(StringComparer.Ordinal);
        foreach (var term in document.Glossary)
        {
            if (!string.IsNullOrWhiteSpace(term.Id))
            {
                glossaryById.TryAdd(term.Id, term);
            }
        }

        var behaviorCatalogById = new Dictionary<string, BehaviorDefinition>(StringComparer.Ordinal);
        foreach (var def in document.BehaviorCatalog)
        {
            if (!string.IsNullOrWhiteSpace(def.BehaviorDefId))
            {
                behaviorCatalogById.TryAdd(def.BehaviorDefId, def);
            }
        }

        var rationaleById = new Dictionary<string, RationaleNode>(StringComparer.Ordinal);
        foreach (var rat in document.Rationales)
        {
            if (!string.IsNullOrWhiteSpace(rat.Id))
            {
                rationaleById.TryAdd(rat.Id, rat);
            }
        }

        var requirementById = new Dictionary<string, CanonicalRequirementNode>(StringComparer.Ordinal);
        foreach (var req in document.Requirements)
        {
            if (!string.IsNullOrWhiteSpace(req.Id))
            {
                requirementById.TryAdd(req.Id, req);
            }
        }

        var fsmModels = FsmGraphBuilder.Build(document);

        var packageName = GetSafePackageName(document);
        var sb = new StringBuilder();
        sb.AppendLine($"package {packageName} {{");
        sb.AppendLine($"    doc /* {BuildPackageDoc(document)} */");

        var usedPackageIdentifiers = new HashSet<string>(StringComparer.Ordinal);
        var glossaryIdentMap = AllocateGlossaryIdentifiers(document.Glossary, usedPackageIdentifiers);
        var rationaleIdentMap = AllocateRationaleIdentifiers(document.Rationales, usedPackageIdentifiers);
        var requirementIdentMap = AllocateRequirementIdentifiers(document.Requirements, usedPackageIdentifiers);
        var acIdentMap = AllocateAcIdentifiers(document.AchievementCriteria, usedPackageIdentifiers);

        var hasAnySectionContent = false;

        // === 1. Glossary ===
        var glossarySection = BuildGlossarySection(
            document,
            options.Scope,
            fsmModels,
            glossaryById,
            behaviorCatalogById,
            glossaryIdentMap);
        if (!string.IsNullOrEmpty(glossarySection))
        {
            sb.AppendLine();
            sb.Append(glossarySection);
            hasAnySectionContent = true;
        }

        // === 2. Requirements (USDM) ===
        if (options.Scope is SysmlV2ExportScope.Full or SysmlV2ExportScope.RequirementsOnly)
        {
            var requirementsSection = BuildRequirementsSection(
                document,
                glossaryById,
                behaviorCatalogById,
                rationaleById,
                rationaleIdentMap,
                requirementIdentMap);
            if (!string.IsNullOrEmpty(requirementsSection))
            {
                sb.AppendLine();
                sb.Append(requirementsSection);
                hasAnySectionContent = true;
            }

            // === 3. Verification (WDD Achievement Criteria) ===
            var verificationSection = BuildVerificationSection(
                document,
                requirementIdentMap,
                acIdentMap);
            if (!string.IsNullOrEmpty(verificationSection))
            {
                sb.AppendLine();
                sb.Append(verificationSection);
                hasAnySectionContent = true;
            }
        }

        // === 4. State Machines (FSM) ===
        if (options.Scope is SysmlV2ExportScope.Full or SysmlV2ExportScope.StateMachinesOnly)
        {
            var fsmSection = BuildStateMachinesSection(
                document,
                fsmModels,
                glossaryById,
                behaviorCatalogById,
                requirementById,
                glossaryIdentMap);
            if (!string.IsNullOrEmpty(fsmSection))
            {
                sb.AppendLine();
                sb.Append(fsmSection);
                hasAnySectionContent = true;
            }
        }

        if (!hasAnySectionContent)
        {
            sb.AppendLine("    /* No model elements defined in this scope. */");
        }

        sb.AppendLine("}");
        return sb.ToString().TrimEnd() + Environment.NewLine;
    }

    public static string GetSafePackageName(KnowledgeGraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(document.DocumentId))
        {
            return "ReqPipelineProject";
        }

        return SanitizeIdentifier(
            document.DocumentId,
            fallbackPrefix: "ReqPipelineProject",
            fallbackIndex: null,
            digitPrefix: "N_");
    }

    public static string SanitizeIdentifier(
        string? raw,
        string fallbackPrefix = "Item",
        int? fallbackIndex = null,
        string digitPrefix = "N_")
    {
        var sanitized = string.IsNullOrWhiteSpace(raw)
            ? string.Empty
            : InvalidIdentCharsRegex().Replace(raw.Trim(), "_");

        sanitized = MultiUnderscoreRegex().Replace(sanitized, "_").Trim('_');

        if (string.IsNullOrEmpty(sanitized))
        {
            return fallbackIndex.HasValue
                ? $"{fallbackPrefix}_{fallbackIndex.Value}"
                : fallbackPrefix;
        }

        if (char.IsDigit(sanitized[0]))
        {
            sanitized = digitPrefix + sanitized;
        }

        if (SysmlReservedKeywords.Contains(sanitized))
        {
            sanitized = $"{fallbackPrefix}_{sanitized}";
        }

        return sanitized;
    }

    public static string EscapeComment(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var singleLine = WhitespaceRegex().Replace(text.Trim(), " ");
        return singleLine
            .Replace("*/", "* /", StringComparison.Ordinal)
            .Replace("/*", "/ *", StringComparison.Ordinal);
    }

    public static string EscapeShortName(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return string.Empty;
        }

        var singleLine = WhitespaceRegex().Replace(id.Trim(), " ");
        return singleLine
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "\\'", StringComparison.Ordinal);
    }

    private static string BuildPackageDoc(KnowledgeGraphDocument document)
    {
        var parts = new List<string>();
        var docId = string.IsNullOrWhiteSpace(document.DocumentId) ? "UNSPECIFIED" : document.DocumentId.Trim();
        var schema = string.IsNullOrWhiteSpace(document.SchemaVersion)
            ? KnowledgeGraphDocument.CurrentSchemaVersion
            : document.SchemaVersion.Trim();

        parts.Add($"Generated by ReqPipeline V2.2 ({docId}, Schema {schema})");

        if (!string.IsNullOrWhiteSpace(document.Title))
        {
            parts.Add(document.Title.Trim());
        }

        if (!string.IsNullOrWhiteSpace(document.Description))
        {
            parts.Add(document.Description.Trim());
        }

        return EscapeComment(string.Join(" | ", parts));
    }

    private static Dictionary<string, string> AllocateGlossaryIdentifiers(
        IReadOnlyList<ApprovedGlossaryTerm> glossary,
        HashSet<string> usedIdentifiers)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var fallbackIndex = 1;

        foreach (var term in glossary)
        {
            if (string.IsNullOrWhiteSpace(term.Id) || map.ContainsKey(term.Id))
            {
                continue;
            }

            var prefix = term.ConceptType switch
            {
                ConceptType.Event => "Event",
                ConceptType.LifecycleState => "StateDef",
                ConceptType.StateVariable or ConceptType.Attribute => "Attr",
                _ => "Item"
            };

            var baseName = SanitizeIdentifier(term.Id, prefix, fallbackIndex);
            var unique = MakeUniqueIdentifier(baseName, usedIdentifiers);
            map[term.Id] = unique;
            fallbackIndex++;
        }

        return map;
    }

    private static Dictionary<string, string> AllocateRationaleIdentifiers(
        IReadOnlyList<RationaleNode> rationales,
        HashSet<string> usedIdentifiers)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var fallbackIndex = 1;

        foreach (var rat in rationales)
        {
            if (string.IsNullOrWhiteSpace(rat.Id) || map.ContainsKey(rat.Id))
            {
                continue;
            }

            var baseName = SanitizeIdentifier(rat.Id, "Concern", fallbackIndex);
            var unique = MakeUniqueIdentifier(baseName, usedIdentifiers);
            map[rat.Id] = unique;
            fallbackIndex++;
        }

        return map;
    }

    private static Dictionary<string, string> AllocateRequirementIdentifiers(
        IReadOnlyList<CanonicalRequirementNode> requirements,
        HashSet<string> usedIdentifiers)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var fallbackIndex = 1;

        foreach (var req in requirements)
        {
            if (string.IsNullOrWhiteSpace(req.Id) || map.ContainsKey(req.Id))
            {
                continue;
            }

            var baseName = SanitizeIdentifier(req.Id, "Req", fallbackIndex);
            var unique = MakeUniqueIdentifier(baseName, usedIdentifiers);
            map[req.Id] = unique;
            fallbackIndex++;
        }

        return map;
    }

    private static Dictionary<string, string> AllocateAcIdentifiers(
        IReadOnlyList<AchievementCriterion> criteria,
        HashSet<string> usedIdentifiers)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var fallbackIndex = 1;

        foreach (var ac in criteria)
        {
            if (string.IsNullOrWhiteSpace(ac.Id) || map.ContainsKey(ac.Id))
            {
                continue;
            }

            var baseName = SanitizeIdentifier(ac.Id, "Ac", fallbackIndex);
            var unique = MakeUniqueIdentifier(baseName, usedIdentifiers);
            map[ac.Id] = unique;
            fallbackIndex++;
        }

        return map;
    }

    private static string MakeUniqueIdentifier(string baseName, HashSet<string> usedIdentifiers)
    {
        var candidate = baseName;
        var suffix = 2;
        while (!usedIdentifiers.Add(candidate))
        {
            candidate = $"{baseName}_{suffix}";
            suffix++;
        }

        return candidate;
    }

    private static string BuildGlossarySection(
        KnowledgeGraphDocument document,
        SysmlV2ExportScope scope,
        IReadOnlyList<FsmModel> fsmModels,
        IReadOnlyDictionary<string, ApprovedGlossaryTerm> glossaryById,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById,
        IReadOnlyDictionary<string, string> glossaryIdentMap)
    {
        var selectedTerms = new List<ApprovedGlossaryTerm>();

        if (scope == SysmlV2ExportScope.StateMachinesOnly)
        {
            var fsmRelatedTermIds = CollectFsmRelatedTermIds(document, fsmModels, behaviorCatalogById);
            foreach (var term in document.Glossary)
            {
                if (string.IsNullOrWhiteSpace(term.Id) || term.ConceptType == ConceptType.LifecycleState)
                {
                    continue;
                }

                if (term.ConceptType is ConceptType.Event or ConceptType.Attribute or ConceptType.StateVariable
                    || fsmRelatedTermIds.Contains(term.Id))
                {
                    selectedTerms.Add(term);
                }
            }
        }
        else
        {
            foreach (var term in document.Glossary)
            {
                if (string.IsNullOrWhiteSpace(term.Id))
                {
                    continue;
                }

                // In Full scope, LifecycleState terms are emitted as state def in Section 4.
                if (scope == SysmlV2ExportScope.Full
                    && term.ConceptType == ConceptType.LifecycleState
                    && term.LogicalType.Kind == LogicalTypeKind.Enum)
                {
                    continue;
                }

                selectedTerms.Add(term);
            }
        }

        if (selectedTerms.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.AppendLine("    // === 1. Glossary (Domain Types & Events) ===");

        foreach (var term in selectedTerms)
        {
            if (!glossaryIdentMap.TryGetValue(term.Id, out var safeId))
            {
                continue;
            }

            var displayName = term.GetDisplayName();
            var nameMeta = !string.IsNullOrWhiteSpace(term.CanonicalName)
                && !string.Equals(term.CanonicalName, displayName, StringComparison.Ordinal)
                ? $"{displayName} ({term.CanonicalName})"
                : displayName;

            var descSuffix = string.IsNullOrWhiteSpace(term.Description)
                ? string.Empty
                : $": {term.Description}";

            switch (term.ConceptType)
            {
                case ConceptType.System:
                case ConceptType.DomainObject:
                    sb.AppendLine($"    part def {safeId} {{");
                    sb.AppendLine($"        doc /* [{term.ConceptType}] {EscapeComment(nameMeta + descSuffix)} */");
                    sb.AppendLine("    }");
                    break;

                case ConceptType.Actor:
                    sb.AppendLine($"    part def {safeId} {{");
                    sb.AppendLine($"        doc /* Actor: {EscapeComment(nameMeta + descSuffix)} */");
                    sb.AppendLine("    }");
                    break;

                case ConceptType.Event:
                    sb.AppendLine($"    item def {safeId}; /* {EscapeComment(nameMeta)} */");
                    break;

                case ConceptType.Attribute:
                case ConceptType.StateVariable:
                case ConceptType.LifecycleState:
                    var valuesMeta = FormatAllowedValues(term.LogicalType);
                    var commentText = term.ConceptType == ConceptType.LifecycleState
                        ? $"LifecycleState: {nameMeta}{valuesMeta}"
                        : $"{nameMeta}{valuesMeta}";
                    sb.AppendLine($"    attribute def {safeId}; /* {EscapeComment(commentText)} */");
                    break;
            }
        }

        return sb.ToString();
    }

    private static HashSet<string> CollectFsmRelatedTermIds(
        KnowledgeGraphDocument document,
        IReadOnlyList<FsmModel> fsmModels,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var lifecycleIds = new HashSet<string>(fsmModels.Select(m => m.StateTermId), StringComparer.Ordinal);

        foreach (var model in fsmModels)
        {
            foreach (var tr in model.Transitions)
            {
                if (!string.IsNullOrWhiteSpace(tr.TriggerEventRef))
                {
                    ids.Add(tr.TriggerEventRef);
                }
            }
        }

        foreach (var req in document.Requirements)
        {
            if (req.NodeKind != RequirementNodeKind.Atomic || req.Behavior is null)
            {
                continue;
            }

            if (!lifecycleIds.Contains(req.Behavior.TargetTermRef))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(req.TriggerEventRef))
            {
                ids.Add(req.TriggerEventRef);
            }

            foreach (var pre in req.Preconditions)
            {
                if (!string.IsNullOrWhiteSpace(pre.StateTermRef))
                {
                    ids.Add(pre.StateTermRef);
                }
            }
        }

        return ids;
    }

    private static string FormatAllowedValues(LogicalTypeDefinition logicalType)
    {
        if (logicalType.Kind == LogicalTypeKind.Boolean)
        {
            return " [true, false]";
        }

        if (logicalType.Kind == LogicalTypeKind.Enum && logicalType.AllowedValues.Count > 0)
        {
            var items = logicalType.AllowedValues
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v =>
                {
                    var label = logicalType.GetValueLabel(v);
                    return string.Equals(label, v, StringComparison.Ordinal)
                        ? v
                        : $"{v}={label}";
                });
            return $" [{string.Join(", ", items)}]";
        }

        return string.Empty;
    }

    private static string BuildRequirementsSection(
        KnowledgeGraphDocument document,
        IReadOnlyDictionary<string, ApprovedGlossaryTerm> glossaryById,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById,
        IReadOnlyDictionary<string, RationaleNode> rationaleById,
        IReadOnlyDictionary<string, string> rationaleIdentMap,
        IReadOnlyDictionary<string, string> requirementIdentMap)
    {
        if (document.Rationales.Count == 0 && document.Requirements.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.AppendLine("    // === 2. Requirements (USDM) ===");

        // Emit Rationales as concern defs
        foreach (var rat in document.Rationales)
        {
            if (string.IsNullOrWhiteSpace(rat.Id) || !rationaleIdentMap.TryGetValue(rat.Id, out var safeRatId))
            {
                continue;
            }

            var docParts = new List<string> { $"[{rat.Id}] {rat.Title}" };
            if (!string.IsNullOrWhiteSpace(rat.Description))
            {
                docParts.Add(rat.Description);
            }
            if (!string.IsNullOrWhiteSpace(rat.Stakeholder))
            {
                docParts.Add($"Stakeholder: {rat.Stakeholder}");
            }

            sb.AppendLine($"    concern def {safeRatId} {{");
            sb.AppendLine($"        doc /* {EscapeComment(string.Join(" | ", docParts))} */");
            sb.AppendLine("    }");
        }

        var composites = document.Requirements
            .Where(r => !string.IsNullOrWhiteSpace(r.Id) && r.NodeKind == RequirementNodeKind.Composite)
            .ToList();
        var compositeIdSet = new HashSet<string>(composites.Select(c => c.Id), StringComparer.Ordinal);

        var atomicsByParent = document.Requirements
            .Where(r => !string.IsNullOrWhiteSpace(r.Id)
                && r.NodeKind == RequirementNodeKind.Atomic
                && !string.IsNullOrWhiteSpace(r.ParentRequirementId)
                && compositeIdSet.Contains(r.ParentRequirementId))
            .GroupBy(r => r.ParentRequirementId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var orphanAtomics = document.Requirements
            .Where(r => !string.IsNullOrWhiteSpace(r.Id)
                && r.NodeKind == RequirementNodeKind.Atomic
                && (string.IsNullOrWhiteSpace(r.ParentRequirementId)
                    || !compositeIdSet.Contains(r.ParentRequirementId)))
            .ToList();

        foreach (var comp in composites)
        {
            if (!requirementIdentMap.TryGetValue(comp.Id, out var safeCompId))
            {
                continue;
            }

            var docText = BuildCompositeDoc(comp, rationaleById);
            sb.AppendLine($"    requirement <'{EscapeShortName(comp.Id)}'> {safeCompId} {{");
            sb.AppendLine($"        doc /* {EscapeComment(docText)} */");

            if (atomicsByParent.TryGetValue(comp.Id, out var children))
            {
                foreach (var child in children)
                {
                    AppendAtomicRequirement(
                        sb,
                        child,
                        indent: "        ",
                        document.Language,
                        glossaryById,
                        behaviorCatalogById,
                        document.EscapeRecords,
                        requirementIdentMap);
                }
            }

            sb.AppendLine("    }");
        }

        foreach (var orphan in orphanAtomics)
        {
            AppendAtomicRequirement(
                sb,
                orphan,
                indent: "    ",
                document.Language,
                glossaryById,
                behaviorCatalogById,
                document.EscapeRecords,
                requirementIdentMap);
        }

        return sb.ToString();
    }

    private static string BuildCompositeDoc(
        CanonicalRequirementNode composite,
        IReadOnlyDictionary<string, RationaleNode> rationaleById)
    {
        var parts = new List<string>();

        foreach (var ratRef in composite.RationaleRefs)
        {
            if (rationaleById.TryGetValue(ratRef, out var rat))
            {
                parts.Add($"[{rat.Id}] {rat.Title}");
            }
            else if (!string.IsNullOrWhiteSpace(ratRef))
            {
                parts.Add($"[{ratRef}]");
            }
        }

        if (!string.IsNullOrWhiteSpace(composite.Title))
        {
            parts.Add(composite.Title);
        }

        if (!string.IsNullOrWhiteSpace(composite.Summary))
        {
            parts.Add(composite.Summary);
        }

        return string.Join(" | ", parts);
    }

    private static void AppendAtomicRequirement(
        StringBuilder sb,
        CanonicalRequirementNode atomic,
        string indent,
        string language,
        IReadOnlyDictionary<string, ApprovedGlossaryTerm> glossaryById,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById,
        IReadOnlyList<FreeTextEscapeRecord> escapeRecords,
        IReadOnlyDictionary<string, string> requirementIdentMap)
    {
        if (!requirementIdentMap.TryGetValue(atomic.Id, out var safeAtomicId))
        {
            return;
        }

        var isProhibit = IsProhibitRequirement(atomic, behaviorCatalogById);
        var tag = isProhibit ? "Prohibit" : "Normal";
        var renderedSentence = RequirementRenderer.Render(
            atomic,
            glossaryById,
            language,
            escapeRecords,
            behaviorCatalogById);

        sb.AppendLine();
        sb.AppendLine($"{indent}requirement <'{EscapeShortName(atomic.Id)}'> {safeAtomicId} {{");
        sb.AppendLine($"{indent}    doc /* [{tag}] {EscapeComment(renderedSentence)} */");
        sb.AppendLine($"{indent}}}");
    }

    private static string BuildVerificationSection(
        KnowledgeGraphDocument document,
        IReadOnlyDictionary<string, string> requirementIdentMap,
        IReadOnlyDictionary<string, string> acIdentMap)
    {
        if (document.AchievementCriteria.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.AppendLine("    // === 3. Verification (WDD Achievement Criteria) ===");

        foreach (var ac in document.AchievementCriteria)
        {
            if (string.IsNullOrWhiteSpace(ac.Id) || !acIdentMap.TryGetValue(ac.Id, out var safeAcId))
            {
                continue;
            }

            var docParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(ac.Title))
            {
                docParts.Add(ac.Title);
            }
            if (!string.IsNullOrWhiteSpace(ac.Description))
            {
                docParts.Add(ac.Description);
            }
            if (!string.IsNullOrWhiteSpace(ac.RationaleId))
            {
                docParts.Add($"Rationale: {ac.RationaleId}");
            }
            if (ac.LinkedJourneyIds.Count > 0)
            {
                docParts.Add($"Journeys: {string.Join(", ", ac.LinkedJourneyIds)}");
            }
            if (ac.ViewpointTags.Count > 0)
            {
                docParts.Add($"Tags: {string.Join(", ", ac.ViewpointTags)}");
            }
            if (!string.IsNullOrWhiteSpace(ac.ManualVerificationNote))
            {
                docParts.Add($"Manual: {ac.ManualVerificationNote}");
            }

            sb.AppendLine($"    verification <'{EscapeShortName(ac.Id)}'> {safeAcId} {{");
            sb.AppendLine($"        doc /* {EscapeComment(string.Join(" | ", docParts))} */");
            sb.AppendLine("        objective {");

            var verifyTargets = ac.LinkedCompositeIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (verifyTargets.Count == 0)
            {
                sb.AppendLine("            /* No linked composite requirements */");
            }
            else
            {
                foreach (var compId in verifyTargets)
                {
                    var targetIdent = requirementIdentMap.TryGetValue(compId, out var mapped)
                        ? mapped
                        : SanitizeIdentifier(compId, "Req");
                    sb.AppendLine($"            verify {targetIdent};");
                }
            }

            sb.AppendLine("        }");
            sb.AppendLine("    }");
        }

        return sb.ToString();
    }

    private static string BuildStateMachinesSection(
        KnowledgeGraphDocument document,
        IReadOnlyList<FsmModel> fsmModels,
        IReadOnlyDictionary<string, ApprovedGlossaryTerm> glossaryById,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById,
        IReadOnlyDictionary<string, CanonicalRequirementNode> requirementById,
        IReadOnlyDictionary<string, string> glossaryIdentMap)
    {
        if (fsmModels.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.AppendLine("    // === 4. State Machines (FSM) ===");

        foreach (var model in fsmModels)
        {
            var stateDefIdent = glossaryIdentMap.TryGetValue(model.StateTermId, out var mappedTermIdent)
                ? mappedTermIdent
                : SanitizeIdentifier(model.StateTermId, "StateDef");

            var stateDoc = !string.IsNullOrWhiteSpace(model.CanonicalName)
                && !string.Equals(model.CanonicalName, model.DisplayName, StringComparison.Ordinal)
                ? $"{model.DisplayName} ({model.CanonicalName})"
                : model.DisplayName;

            sb.AppendLine($"    state def {stateDefIdent} {{");
            sb.AppendLine($"        doc /* {EscapeComment(stateDoc)} */");

            // Allocate deterministic safe identifiers for each state inside this state def
            var usedStateNames = new HashSet<string>(StringComparer.Ordinal);
            var stateIdentMap = new Dictionary<string, string>(StringComparer.Ordinal);
            var stateFallbackIndex = 1;

            foreach (var state in model.States)
            {
                var baseName = SanitizeIdentifier(
                    state.Value,
                    fallbackPrefix: "State",
                    fallbackIndex: stateFallbackIndex,
                    digitPrefix: "S_");
                var uniqueName = MakeUniqueIdentifier(baseName, usedStateNames);
                stateIdentMap[state.Value] = uniqueName;
                stateFallbackIndex++;
            }

            if (!string.IsNullOrWhiteSpace(model.InitialState)
                && stateIdentMap.TryGetValue(model.InitialState, out var safeInitialState))
            {
                sb.AppendLine($"        entry; then {safeInitialState};");
            }

            if (model.States.Count > 0)
            {
                sb.AppendLine();
                foreach (var state in model.States)
                {
                    var safeState = stateIdentMap[state.Value];
                    var needsComment = !string.Equals(state.Label, safeState, StringComparison.Ordinal)
                        || !string.Equals(state.Value, safeState, StringComparison.Ordinal);

                    if (needsComment)
                    {
                        var comment = string.Equals(state.Label, state.Value, StringComparison.Ordinal)
                            ? state.Value
                            : $"{state.Label} ({state.Value})";
                        sb.AppendLine($"        state {safeState}; /* {EscapeComment(comment)} */");
                    }
                    else
                    {
                        sb.AppendLine($"        state {safeState};");
                    }
                }
            }

            // Transitions
            var transitionIndex = 1;
            foreach (var transition in model.Transitions)
            {
                if (!stateIdentMap.TryGetValue(transition.FromValue, out var safeFrom)
                    || !stateIdentMap.TryGetValue(transition.ToValue, out var safeTo))
                {
                    continue;
                }

                requirementById.TryGetValue(transition.RequirementId, out var sourceReq);
                var guardText = sourceReq is not null
                    ? FormatGuardPreconditions(sourceReq.Preconditions, glossaryById, document.IsJapanese)
                    : null;

                sb.AppendLine();
                sb.AppendLine($"        transition t_{transitionIndex:000}");
                sb.AppendLine($"            first {safeFrom}");

                if (!string.IsNullOrWhiteSpace(transition.TriggerEventRef))
                {
                    var eventIdent = glossaryIdentMap.TryGetValue(transition.TriggerEventRef, out var mappedEvt)
                        ? mappedEvt
                        : SanitizeIdentifier(transition.TriggerEventRef, "Event");
                    sb.AppendLine($"            accept {eventIdent}");
                }

                if (!string.IsNullOrWhiteSpace(guardText))
                {
                    sb.AppendLine($"            /* if {EscapeComment(guardText)} */");
                }

                if (!string.IsNullOrWhiteSpace(transition.RequirementId))
                {
                    var reqNote = string.IsNullOrWhiteSpace(transition.RequirementTitle)
                        ? transition.RequirementId
                        : $"{transition.RequirementId}: {transition.RequirementTitle}";
                    sb.AppendLine($"            /* do {EscapeComment(reqNote)} */");
                }

                sb.AppendLine($"            then {safeTo};");
                transitionIndex++;
            }

            // Explicit Prohibit / Interlock requirements targeting this LifecycleState
            var prohibitReqs = document.Requirements
                .Where(r => r.NodeKind == RequirementNodeKind.Atomic
                    && r.Behavior is not null
                    && string.Equals(r.Behavior.TargetTermRef, model.StateTermId, StringComparison.Ordinal)
                    && IsProhibitRequirement(r, behaviorCatalogById))
                .ToList();

            if (prohibitReqs.Count > 0)
            {
                sb.AppendLine();
                foreach (var req in prohibitReqs)
                {
                    var fromText = !string.IsNullOrWhiteSpace(req.Behavior?.FromValue)
                        ? req.Behavior.FromValue!
                        : "*";

                    var triggerText = "(state-driven)";
                    if (!string.IsNullOrWhiteSpace(req.TriggerEventRef))
                    {
                        triggerText = glossaryIdentMap.TryGetValue(req.TriggerEventRef, out var mappedEvt)
                            ? mappedEvt
                            : SanitizeIdentifier(req.TriggerEventRef, "Event");
                    }

                    var guardText = FormatGuardPreconditions(req.Preconditions, glossaryById, document.IsJapanese);
                    var guardSegment = string.IsNullOrWhiteSpace(guardText)
                        ? string.Empty
                        : $" (if {guardText})";

                    var prohibitedAction = ResolveProhibitedActionLabel(req.Behavior!, behaviorCatalogById, document.IsJapanese);
                    var actionSegment = string.IsNullOrWhiteSpace(prohibitedAction)
                        ? req.Id
                        : $"{prohibitedAction} / {req.Id}";

                    var rawAnnotation = $"[PROHIBIT / INTERLOCK] {fromText} + {triggerText}{guardSegment} -> blocked ({actionSegment})";
                    sb.AppendLine($"        /* {EscapeComment(rawAnnotation)} */");
                }
            }

            sb.AppendLine("    }");
        }

        return sb.ToString();
    }

    private static string? FormatGuardPreconditions(
        IReadOnlyList<PreconditionClause> preconditions,
        IReadOnlyDictionary<string, ApprovedGlossaryTerm> glossaryById,
        bool isJapanese)
    {
        if (preconditions.Count == 0)
        {
            return null;
        }

        var parts = new List<string>(preconditions.Count);
        foreach (var clause in preconditions)
        {
            var termName = glossaryById.TryGetValue(clause.StateTermRef, out var term)
                ? (isJapanese ? term.GetDisplayName() : term.CanonicalName)
                : clause.StateTermRef;

            var values = clause.ExpectedValues
                .Select(v => term is not null && isJapanese ? term.LogicalType.GetValueLabel(v) : v)
                .ToList();

            var expr = clause.Operator switch
            {
                ComparisonOperator.EQ => $"{termName} == {string.Join(" | ", values)}",
                ComparisonOperator.NEQ => $"{termName} != {string.Join(" | ", values)}",
                ComparisonOperator.IN => $"{termName} in [{string.Join(", ", values)}]",
                _ => $"{termName} == {string.Join(", ", values)}"
            };
            parts.Add(expr);
        }

        return string.Join(" && ", parts);
    }

    private static string? ResolveProhibitedActionLabel(
        BehaviorNode behavior,
        IReadOnlyDictionary<string, BehaviorDefinition> behaviorCatalogById,
        bool isJapanese)
    {
        if (string.IsNullOrWhiteSpace(behavior.ProhibitedBehaviorDefRef))
        {
            return null;
        }

        if (behaviorCatalogById.TryGetValue(behavior.ProhibitedBehaviorDefRef, out var def))
        {
            return isJapanese && !string.IsNullOrWhiteSpace(def.JapaneseLabel)
                ? def.JapaneseLabel
                : def.CanonicalLabel;
        }

        return behavior.ProhibitedBehaviorDefRef;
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
}
