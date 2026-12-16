using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Diff;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Rendering;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.Core.Export;

/// <summary>
/// Deterministic Spec Packet (Markdown) and Lightweight Impact Subgraph (JSON) exporter
/// supporting Create Mode (from /graph) and Delta Mode (from /diff).
/// </summary>
public static class SpecPacketExporter
{
    private static readonly JsonSerializerOptions SubgraphJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static SpecPacketArtifact ExportCreate(
        KnowledgeGraphDocument document,
        SpecPacketOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var opts = options ?? new SpecPacketOptions { Mode = SpecPacketMode.Create };
        return ExportCore(document, SpecPacketMode.Create, diff: null, opts);
    }

    public static SpecPacketArtifact ExportDelta(
        KnowledgeGraphDocument baseline,
        KnowledgeGraphDocument current,
        SpecDiffResult? precomputedDiff = null,
        SpecPacketOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(current);

        var diff = precomputedDiff ?? SpecDiffEngine.Diff(baseline, current);
        var opts = options ?? new SpecPacketOptions { Mode = SpecPacketMode.Delta };
        return ExportCore(current, SpecPacketMode.Delta, diff, opts);
    }

    private static SpecPacketArtifact ExportCore(
        KnowledgeGraphDocument document,
        SpecPacketMode mode,
        SpecDiffResult? diff,
        SpecPacketOptions options)
    {
        // 1. Run static linter quality gate (canonical order for input-order invariance)
        var diagnostics = GraphLinter.Lint(document)
            .OrderBy(d => d.Severity)
            .ThenBy(d => d.RuleId, StringComparer.Ordinal)
            .ThenBy(d => d.TargetId, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .ToList();
        var errorCount = diagnostics.Count(d => d.Severity == LintSeverity.Error);
        var warningCount = diagnostics.Count(d => d.Severity == LintSeverity.Warning);

        // 2. Build lookup maps
        var glossaryById = document.Glossary
            .Where(t => !string.IsNullOrWhiteSpace(t.Id))
            .GroupBy(t => t.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var behaviorById = document.BehaviorCatalog
            .Where(b => !string.IsNullOrWhiteSpace(b.BehaviorDefId))
            .GroupBy(b => b.BehaviorDefId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var reqById = document.Requirements
            .Where(r => !string.IsNullOrWhiteSpace(r.Id))
            .GroupBy(r => r.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var journeyById = document.Journeys
            .Where(j => !string.IsNullOrWhiteSpace(j.Id))
            .GroupBy(j => j.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var acById = document.AchievementCriteria
            .Where(a => !string.IsNullOrWhiteSpace(a.Id))
            .GroupBy(a => a.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var traceByAc = AcTraceabilityAnalyzer.AnalyzeAll(document);

        // 3. Determine Target ACs and Lateral Guardrail ACs
        List<string> targetAcIds;
        List<LateralGuardrailInfo> lateralGuardrails;

        if (mode == SpecPacketMode.Delta && diff is not null)
        {
            targetAcIds = (options.TargetAcIds is { Count: > 0 }
                    ? options.TargetAcIds
                    : diff.Impact.DirectlyImpactedAcIds)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            lateralGuardrails = diff.Impact.LaterallyImpactedAcs
                .OrderBy(entry => entry.AcId, StringComparer.Ordinal)
                .Select(entry => new LateralGuardrailInfo(
                    entry.AcId,
                    acById.TryGetValue(entry.AcId, out var ac) ? ac.Title : entry.AcId,
                    entry.SharedStateVariables
                        .OrderBy(id => id, StringComparer.Ordinal)
                        .Select(id => glossaryById.TryGetValue(id, out var t) ? $"{t.CanonicalName} (`{id}`)" : id)
                        .ToList(),
                    entry.TriggeringEntityIds
                        .OrderBy(id => id, StringComparer.Ordinal)
                        .ToList()))
                .ToList();
        }
        else
        {
            targetAcIds = options.TargetAcIds is { Count: > 0 }
                ? options.TargetAcIds.Where(acById.ContainsKey).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList()
                : document.AchievementCriteria
                    .Where(a => !string.IsNullOrWhiteSpace(a.Id))
                    .Select(a => a.Id)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToList();

            var targetSet = new HashSet<string>(targetAcIds, StringComparer.Ordinal);
            var lateralByAc = new Dictionary<string, (SortedSet<string> SharedStates, SortedSet<string> Triggers)>(StringComparer.Ordinal);

            foreach (var targetAcId in targetAcIds)
            {
                if (!traceByAc.TryGetValue(targetAcId, out var trace))
                {
                    continue;
                }

                foreach (var link in trace.LateralImpactAcLinks)
                {
                    if (targetSet.Contains(link.TargetAcId))
                    {
                        continue;
                    }

                    var stateTerms = link.SharedTerms
                        .Where(st => st.ConceptType is ConceptType.StateVariable or ConceptType.LifecycleState)
                        .ToList();

                    if (stateTerms.Count == 0)
                    {
                        continue;
                    }

                    if (!lateralByAc.TryGetValue(link.TargetAcId, out var agg))
                    {
                        agg = (new SortedSet<string>(StringComparer.Ordinal), new SortedSet<string>(StringComparer.Ordinal));
                        lateralByAc[link.TargetAcId] = agg;
                    }

                    foreach (var st in stateTerms)
                    {
                        agg.SharedStates.Add($"{st.CanonicalName} (`{st.TermId}`)");
                    }
                    agg.Triggers.Add(targetAcId);
                }
            }

            lateralGuardrails = lateralByAc
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new LateralGuardrailInfo(
                    kv.Key,
                    acById.TryGetValue(kv.Key, out var ac) ? ac.Title : kv.Key,
                    kv.Value.SharedStates.ToList(),
                    kv.Value.Triggers.ToList()))
                .ToList();
        }

        var lateralAcIds = lateralGuardrails
            .Select(l => l.AcId)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        // 4. Collect scoped requirements (Target composites + atomics + lateral PROHIBIT guardrails on shared controlled states)
        var targetCompositeIds = new HashSet<string>(StringComparer.Ordinal);
        var targetAtomicIds = new HashSet<string>(StringComparer.Ordinal);
        var scopedJourneyIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var acId in targetAcIds)
        {
            if (acById.TryGetValue(acId, out var ac))
            {
                foreach (var compId in ac.LinkedCompositeIds)
                {
                    if (reqById.ContainsKey(compId))
                    {
                        targetCompositeIds.Add(compId);
                    }
                }

                foreach (var jId in ac.LinkedJourneyIds)
                {
                    if (journeyById.ContainsKey(jId))
                    {
                        scopedJourneyIds.Add(jId);
                    }
                }
            }

            if (traceByAc.TryGetValue(acId, out var trace))
            {
                foreach (var atomicId in trace.ResolvedAtomicIds)
                {
                    targetAtomicIds.Add(atomicId);
                }
            }
        }

        // If no ACs exist in document, fall back to all requirements & journeys
        if (targetAcIds.Count == 0 && mode == SpecPacketMode.Create)
        {
            foreach (var req in document.Requirements)
            {
                if (req.NodeKind == RequirementNodeKind.Composite)
                {
                    targetCompositeIds.Add(req.Id);
                }
                else
                {
                    targetAtomicIds.Add(req.Id);
                }
            }

            foreach (var j in document.Journeys)
            {
                scopedJourneyIds.Add(j.Id);
            }
        }

        // Include impacted journeys in Delta Mode
        if (mode == SpecPacketMode.Delta && diff is not null)
        {
            foreach (var jId in diff.Impact.ImpactedJourneyIds)
            {
                if (journeyById.ContainsKey(jId))
                {
                    scopedJourneyIds.Add(jId);
                }
            }
        }

        // Pull in PROHIBIT guardrails from lateral ACs targeting any controlled state touched by targetAtomics
        var touchedTargetStateIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var atomicId in targetAtomicIds)
        {
            if (reqById.TryGetValue(atomicId, out var req) && req.Behavior is not null && !string.IsNullOrWhiteSpace(req.Behavior.TargetTermRef))
            {
                touchedTargetStateIds.Add(req.Behavior.TargetTermRef);
            }
        }

        var lateralProhibitAtomicIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lateral in lateralGuardrails)
        {
            if (!traceByAc.TryGetValue(lateral.AcId, out var latTrace))
            {
                continue;
            }

            foreach (var atomicId in latTrace.ResolvedAtomicIds)
            {
                if (targetAtomicIds.Contains(atomicId))
                {
                    continue;
                }

                if (reqById.TryGetValue(atomicId, out var req)
                    && IsProhibit(req, behaviorById)
                    && req.Behavior is not null
                    && touchedTargetStateIds.Contains(req.Behavior.TargetTermRef))
                {
                    lateralProhibitAtomicIds.Add(atomicId);
                }
            }
        }

        var effectiveAtomicIds = new HashSet<string>(targetAtomicIds, StringComparer.Ordinal);
        effectiveAtomicIds.UnionWith(lateralProhibitAtomicIds);

        // 5. Collect scoped glossary terms
        var scopedTermIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var reqId in targetCompositeIds.Union(effectiveAtomicIds, StringComparer.Ordinal))
        {
            if (reqById.TryGetValue(reqId, out var req))
            {
                CollectRequirementTermIds(req, glossaryById, scopedTermIds);
            }
        }

        foreach (var jId in scopedJourneyIds)
        {
            if (journeyById.TryGetValue(jId, out var journey))
            {
                foreach (var stateId in journey.InitialStates.Keys)
                {
                    if (glossaryById.ContainsKey(stateId))
                    {
                        scopedTermIds.Add(stateId);
                    }
                }
            }
        }

        // 6. Classify Controlled vs. Observed states and expand State-Space Truth Tables
        var allRoles = StateRoleClassifier.Classify(document);
        var scopedRoles = allRoles.Where(r => scopedTermIds.Contains(r.TermId)).ToList();
        var truthTables = StateSpaceExpander.ExpandAll(document, effectiveAtomicIds, options.MaxTruthTableCells);

        // 7. Build Markdown Spec Packet
        var markdown = BuildMarkdown(
            document,
            mode,
            diff,
            diagnostics,
            errorCount,
            warningCount,
            targetAcIds,
            lateralGuardrails,
            targetAtomicIds,
            lateralProhibitAtomicIds,
            scopedJourneyIds,
            scopedTermIds,
            scopedRoles,
            truthTables,
            glossaryById,
            behaviorById,
            reqById,
            journeyById,
            acById,
            options.MaxTruthTableCells);

        // 8. Build Lightweight Impact Subgraph JSON
        var subgraphJson = BuildSubgraphJson(
            document,
            mode,
            diff,
            diagnostics,
            errorCount,
            warningCount,
            targetAcIds,
            lateralAcIds,
            targetCompositeIds,
            effectiveAtomicIds,
            scopedJourneyIds,
            scopedTermIds,
            scopedRoles,
            truthTables,
            glossaryById,
            reqById,
            journeyById,
            acById);

        return new SpecPacketArtifact(
            mode,
            markdown,
            subgraphJson,
            errorCount,
            warningCount,
            diagnostics,
            targetAcIds,
            lateralAcIds);
    }

    private static string BuildMarkdown(
        KnowledgeGraphDocument document,
        SpecPacketMode mode,
        SpecDiffResult? diff,
        List<LintDiagnostic> diagnostics,
        int errorCount,
        int warningCount,
        List<string> targetAcIds,
        List<LateralGuardrailInfo> lateralGuardrails,
        HashSet<string> targetAtomicIds,
        HashSet<string> lateralProhibitAtomicIds,
        HashSet<string> scopedJourneyIds,
        HashSet<string> scopedTermIds,
        List<StateRoleInfo> scopedRoles,
        IReadOnlyList<StateSpaceExpansionResult> truthTables,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById,
        Dictionary<string, BehaviorDefinition> behaviorById,
        Dictionary<string, CanonicalRequirementNode> reqById,
        Dictionary<string, UserJourney> journeyById,
        Dictionary<string, AchievementCriterion> acById,
        int maxCells)
    {
        var sb = new StringBuilder();
        var modeLabel = mode == SpecPacketMode.Create ? "Create" : "Delta";
        var scopeSummary = targetAcIds.Count > 0 ? string.Join(", ", targetAcIds) : "(All Requirements)";

        sb.AppendLine($"# Implementation Spec Packet (Mode: {modeLabel})");
        sb.AppendLine($"- **Project:** {document.Title}");
        sb.AppendLine($"- **Target Scope:** {scopeSummary}");
        sb.AppendLine($"- **Source Schema:** ReqPipeline v2.3 | **Lint Status:** {errorCount} Errors, {warningCount} Warnings");
        sb.AppendLine();

        // Quality gate callout if blocking linter errors exist
        if (errorCount > 0)
        {
            sb.AppendLine("> [!WARNING]");
            sb.AppendLine($"> **Blocking Lint Errors Detected ({errorCount}):** Resolve the following diagnostics before implementing code from this specification:");
            foreach (var err in diagnostics.Where(d => d.Severity == LintSeverity.Error))
            {
                sb.AppendLine($"> - `{err.RuleId}` (`{err.TargetId}`): {err.Message}");
            }
            sb.AppendLine();
        }

        // Fixed Agent Execution Rules (v2.3 Contract)
        sb.AppendLine("### Agent Execution Rules (v2.3 Contract)");
        sb.AppendLine("1. **Strict Vocabulary:** Use exact identifiers from Section 1; never convert state enums to booleans.");
        sb.AppendLine("2. **Controlled vs. Observed State:** Encapsulate Controlled State (`private set`, mutated only via event handler); `Blocked` preserves Controlled State while keeping event-induced Observed State updates applied.");
        sb.AppendLine("3. **Centralized Safety Invariants (DRY):** Implement each `PROHIBIT` check in one shared helper/evaluator; never duplicate safety guards across event handlers.");
        sb.AppendLine("4. **Defense & Traceability:** Throw on undefined event enum values (tag test `[Trait(\"AC\", \"DEFENSE\")]` / `AC=DEFENSE`); tag domain tests with `[Trait(\"AC\", \"...\")]`, `[Trait(\"REQ\", \"...\")]`, and `[Trait(\"JRN\", \"...\")]`.");
        sb.AppendLine("5. **Automation Boundaries:** Do not implement or mock items marked `[OUT OF SCOPE FOR AUTOMATION]` (no fabricated timers, delays, or hardware mocks).");
        sb.AppendLine("6. **Implementation Discretion:** Result DTO shape, `Reason` natural-language text, Observed State setter/input API style, and namespace/project layout remain at implementer discretion.");
        sb.AppendLine();

        // Section 0: Delta Mode Change Summary & Regression Filter
        if (mode == SpecPacketMode.Delta && diff is not null)
        {
            sb.AppendLine("## 0. Change Summary & Regression Filter");
            sb.AppendLine($"- **Comparison:** `{diff.BaselineLabel}` → `{diff.CurrentLabel}`");

            var changed = diff.Entities
                .Where(e => e.Kind != DiffChangeKind.Unchanged)
                .OrderBy(e => e.EntityType)
                .ThenBy(e => e.EntityId, StringComparer.Ordinal)
                .ThenBy(e => e.Kind)
                .ToList();
            if (changed.Count == 0)
            {
                sb.AppendLine("- No structural changes detected.");
            }
            else
            {
                foreach (var entity in changed)
                {
                    var tag = entity.Kind.ToString().ToUpperInvariant();
                    sb.AppendLine($"- `[{tag}]` **{entity.EntityType}** `{entity.EntityId}` — {entity.DisplayLabel}");
                    foreach (var fc in entity.Changes
                        .OrderBy(c => c.FieldName, StringComparer.Ordinal)
                        .ThenBy(c => c.Before, StringComparer.Ordinal)
                        .ThenBy(c => c.After, StringComparer.Ordinal))
                    {
                        sb.AppendLine($"  - `{fc.FieldName}`: `{fc.Before ?? "(none)"}` → `{fc.After ?? "(none)"}`");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(diff.Impact.DotNetTestFilterCommand))
            {
                sb.AppendLine($"- **Selective Test Filter:** `{diff.Impact.DotNetTestFilterCommand}`");
                sb.AppendLine($"- **Impacted AC Tags:** `{diff.Impact.TagList}`");
            }

            if (diff.Impact.OrphanReferences.Count > 0)
            {
                sb.AppendLine("- **Deleted-Reference Orphan Warnings:**");
                foreach (var orphan in diff.Impact.OrphanReferences
                    .OrderBy(o => o.ReferencingEntityType)
                    .ThenBy(o => o.ReferencingEntityId, StringComparer.Ordinal)
                    .ThenBy(o => o.DeletedEntityType)
                    .ThenBy(o => o.DeletedEntityId, StringComparer.Ordinal)
                    .ThenBy(o => o.FieldName, StringComparer.Ordinal))
                {
                    sb.AppendLine($"  - `{orphan.ReferencingEntityType}` `{orphan.ReferencingEntityId}` still references deleted `{orphan.DeletedEntityType}` `{orphan.DeletedEntityId}` in `{orphan.FieldName}`.");
                }
            }

            sb.AppendLine();
        }

        // Section 1: Canonical Vocabulary
        sb.AppendLine("## 1. Canonical Vocabulary (Strict Naming Contract)");
        var scopedTerms = scopedTermIds
            .Where(glossaryById.ContainsKey)
            .Select(id => glossaryById[id])
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();

        var systems = scopedTerms.Where(t => t.ConceptType == ConceptType.System).ToList();
        var actors = scopedTerms.Where(t => t.ConceptType == ConceptType.Actor).ToList();
        var controlled = scopedRoles.Where(r => r.Role == StateRole.Controlled).ToList();
        var observed = scopedRoles.Where(r => r.Role == StateRole.Observed).ToList();
        var events = scopedTerms.Where(t => t.ConceptType == ConceptType.Event).ToList();
        var domainObjects = scopedTerms.Where(t => t.ConceptType is ConceptType.DomainObject or ConceptType.Attribute).ToList();

        if (systems.Count > 0)
        {
            sb.AppendLine($"- **System:** {string.Join(", ", systems.Select(s => $"`{s.CanonicalName}` ({s.Id})"))}");
        }
        if (actors.Count > 0)
        {
            sb.AppendLine($"- **Actor:** {string.Join(", ", actors.Select(a => $"`{a.CanonicalName}` ({a.Id})"))}");
        }
        if (controlled.Count > 0)
        {
            sb.AppendLine("- **Controlled State** *(encapsulated `private set`, mutated only via event handler; invariant on `Blocked`)*:");
            foreach (var st in controlled)
            {
                sb.AppendLine($"  - `{st.CanonicalName}` ({st.TermId}): {FormatEnumWithDefault(st.AllowedValues, st.DefaultValue)}");
            }
        }
        if (observed.Count > 0)
        {
            sb.AppendLine("- **Observed State** *(external/sensor input; event-induced updates remain applied even when Controlled State transition is `Blocked`)*:");
            foreach (var st in observed)
            {
                sb.AppendLine($"  - `{st.CanonicalName}` ({st.TermId}): {FormatEnumWithDefault(st.AllowedValues, st.DefaultValue)}");
            }
        }
        if (events.Count > 0)
        {
            sb.AppendLine($"- **Events:** {string.Join(", ", events.Select(e => $"`{e.CanonicalName}` ({e.Id})"))}");
        }
        if (domainObjects.Count > 0)
        {
            sb.AppendLine($"- **Domain Objects / Attributes:** {string.Join(", ", domainObjects.Select(o => $"`{o.CanonicalName}` ({o.Id})"))}");
        }
        sb.AppendLine("- **TransitionOutcome:** `Transitioned`, `Blocked`, `NoOp`");
        sb.AppendLine();

        // Section 2: Target Achievement Criteria (AC)
        sb.AppendLine("## 2. Target Achievement Criteria (AC)");
        if (targetAcIds.Count == 0)
        {
            sb.AppendLine("- (None)");
        }
        else
        {
            foreach (var acId in targetAcIds)
            {
                if (!acById.TryGetValue(acId, out var ac))
                {
                    sb.AppendLine($"- **`{acId}`** (Deleted / not present in current document)");
                    continue;
                }

                var tags = ac.ViewpointTags.Count > 0 ? $" [{string.Join(", ", ac.ViewpointTags)}]" : string.Empty;
                sb.AppendLine($"- **`{ac.Id}`: {ac.Title}**{tags}");
                if (!string.IsNullOrWhiteSpace(ac.Description))
                {
                    sb.AppendLine($"  - {ac.Description}");
                }
            }
        }
        sb.AppendLine();

        // Section 3: Requirements & Safety Contracts
        sb.AppendLine("## 3. Requirements & Safety Contracts");

        var functionalAtomics = targetAtomicIds
            .Where(reqById.ContainsKey)
            .Select(id => reqById[id])
            .Where(r => !IsProhibit(r, behaviorById))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        var prohibitAtomics = targetAtomicIds
            .Union(lateralProhibitAtomicIds, StringComparer.Ordinal)
            .Where(reqById.ContainsKey)
            .Select(id => reqById[id])
            .Where(r => IsProhibit(r, behaviorById))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        sb.AppendLine("### Functional Requirements (EARS)");
        if (functionalAtomics.Count == 0)
        {
            sb.AppendLine("- (None)");
        }
        else
        {
            foreach (var req in functionalAtomics)
            {
                var ears = RequirementRenderer.Render(document, req);
                sb.AppendLine($"- **`{req.Id}` ({req.Title}):** {ears}");
            }
        }
        sb.AppendLine();

        sb.AppendLine("### Prohibit / Safety Invariants (Centralized DRY Evaluator)");
        if (prohibitAtomics.Count == 0)
        {
            sb.AppendLine("- (None)");
        }
        else
        {
            foreach (var req in prohibitAtomics)
            {
                var ears = RequirementRenderer.Render(document, req);
                var guardrailTag = lateralProhibitAtomicIds.Contains(req.Id) ? " `[Lateral Guardrail]`" : string.Empty;
                sb.AppendLine($"- **`{req.Id}` ({req.Title})**{guardrailTag}: {ears}");
            }
        }
        sb.AppendLine();

        // Section 4: State-Space Truth Table
        sb.AppendLine("## 4. State-Space Truth Table");
        if (truthTables.Count == 0)
        {
            sb.AppendLine("- No Controlled State FSM transitions in the selected scope.");
        }
        else
        {
            foreach (var table in truthTables)
            {
                sb.AppendLine($"### `{table.ControlledStateCanonicalName}` ({table.ControlledStateTermId})");
                if (table.IsExhaustive)
                {
                    sb.AppendLine($"*Exhaustive Cartesian truth table: {table.Rows.Count} / {table.TotalStateSpaceSize} cells (Priority: `NoOp` > `Blocked` > `Transitioned`).*");
                    sb.AppendLine();

                    var headers = new List<string> { "Event", EscapeMarkdownTableCell(table.ControlledStateCanonicalName) };
                    headers.AddRange(table.RelevantObservedStates.Select(o => EscapeMarkdownTableCell(o.CanonicalName)));
                    headers.Add("Outcome");
                    headers.Add("Next State");
                    headers.Add("Rule / Note");

                    sb.AppendLine("| " + string.Join(" | ", headers) + " |");
                    sb.AppendLine("| " + string.Join(" | ", headers.Select(_ => ":---")) + " |");

                    foreach (var row in table.Rows)
                    {
                        var cells = new List<string>
                        {
                            FormatMarkdownCodeCell(row.EventCanonicalName),
                            FormatMarkdownCodeCell(row.ControlledStateValue)
                        };
                        foreach (var obs in table.RelevantObservedStates)
                        {
                            var val = row.ObservedStateValues.TryGetValue(obs.TermId, out var v) ? v : "-";
                            cells.Add(FormatMarkdownCodeCell(val));
                        }
                        cells.Add(row.Outcome == TruthTableOutcome.Unspecified
                            ? EscapeMarkdownTableCell(row.Note)
                            : FormatMarkdownCodeCell(row.Outcome.ToString()));
                        cells.Add(FormatMarkdownCodeCell(row.ResultingControlledState));
                        cells.Add(EscapeMarkdownTableCell(row.Note));
                        sb.AppendLine("| " + string.Join(" | ", cells) + " |");
                    }
                    sb.AppendLine();
                }
                else
                {
                    var totalSizeDisplay = table.TotalStateSpaceSize == long.MaxValue
                        ? $">{long.MaxValue:N0} (overflow)"
                        : table.TotalStateSpaceSize.ToString();
                    sb.AppendLine($"*State Transition Slice (FSM) fallback: total state-space size is {totalSizeDisplay} cells (exceeds {maxCells}-cell exhaustive cap or has no discrete trigger events).*");
                    sb.AppendLine();
                    sb.AppendLine("| Requirement | Kind | Event | From | To | Preconditions |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");
                    foreach (var entry in table.CompactSlice)
                    {
                        var kind = entry.IsProhibit ? "PROHIBIT" : "Transition";
                        sb.AppendLine(
                            $"| {FormatMarkdownCodeCell(entry.RequirementId)} | {kind} | {FormatMarkdownCodeCell(entry.TriggerEventCanonicalName)} | {FormatMarkdownCodeCell(entry.FromValue)} | {FormatMarkdownCodeCell(entry.ToValue)} | {EscapeMarkdownTableCell(entry.PreconditionsSummary)} |");
                    }
                    sb.AppendLine();
                }
            }
        }

        // Section 5: Lateral Impact Guardrails
        sb.AppendLine("## 5. Lateral Impact Guardrails (Shared State Variables & Neighboring ACs to Keep Green)");
        if (lateralGuardrails.Count == 0)
        {
            sb.AppendLine("- No lateral impact ACs outside the target scope.");
        }
        else
        {
            foreach (var lg in lateralGuardrails)
            {
                sb.AppendLine($"- **`{lg.AcId}`: {lg.AcTitle}**");
                sb.AppendLine($"  - Shared State Variables: {string.Join(", ", lg.SharedStateVariables)}");
                sb.AppendLine($"  - Triggered By: {string.Join(", ", lg.TriggeringEntityIds.Select(id => $"`{id}`"))}");
            }
        }
        sb.AppendLine();

        // Section 6: Named Verification Journeys & Automation Boundaries
        sb.AppendLine("## 6. Named Verification Journeys & Automation Boundaries");
        var scopedJourneys = scopedJourneyIds
            .Where(journeyById.ContainsKey)
            .Select(id => journeyById[id])
            .OrderBy(j => j.Id, StringComparer.Ordinal)
            .ToList();

        if (scopedJourneys.Count == 0)
        {
            sb.AppendLine("- No linked journeys in scope.");
        }
        else
        {
            foreach (var journey in scopedJourneys)
            {
                sb.AppendLine($"### `{journey.Id}`: {journey.Title}");
                if (!string.IsNullOrWhiteSpace(journey.Description))
                {
                    sb.AppendLine($"- {journey.Description}");
                }
                if (journey.InitialStates.Count > 0)
                {
                    var initPairs = journey.InitialStates
                        .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv =>
                        {
                            var name = glossaryById.TryGetValue(kv.Key, out var t) ? t.CanonicalName : kv.Key;
                            return $"`{name}={kv.Value}`";
                        });
                    sb.AppendLine($"- **Initial States:** {string.Join(", ", initPairs)}");
                }
                foreach (var step in journey.Steps)
                {
                    sb.AppendLine($"  1. `{step.StepId}` (`{step.RequirementRef}`): {step.UserAction}");
                }
            }
        }
        sb.AppendLine();

        // Automation Boundaries: any AC in target or lateral scope with ManualVerificationNote
        var manualAcs = targetAcIds
            .Union(lateralGuardrails.Select(l => l.AcId), StringComparer.Ordinal)
            .Where(acById.ContainsKey)
            .Select(id => acById[id])
            .Where(ac => !string.IsNullOrWhiteSpace(ac.ManualVerificationNote))
            .OrderBy(ac => ac.Id, StringComparer.Ordinal)
            .ToList();

        sb.AppendLine("### [OUT OF SCOPE FOR AUTOMATION]");
        if (manualAcs.Count == 0)
        {
            sb.AppendLine("- None.");
        }
        else
        {
            sb.AppendLine("Do NOT fabricate timers, delays, or hardware mocks for the following manual verification items:");
            foreach (var ac in manualAcs)
            {
                var tags = ac.ViewpointTags.Count > 0 ? $" (`{string.Join("`, `", ac.ViewpointTags)}`)" : string.Empty;
                sb.AppendLine($"- **`{ac.Id}`**{tags}: {ac.ManualVerificationNote}");
            }
        }
        sb.AppendLine();

        // Section 7: Implementation Discretion
        sb.AppendLine("## 7. Implementation Discretion");
        sb.AppendLine("The following choices are intentionally non-binding and left to the implementer / target language:");
        sb.AppendLine("- Return result DTO structure (record/class/struct fields beyond `TransitionOutcome` and resulting state).");
        sb.AppendLine("- Natural-language `Reason` / diagnostic message wording.");
        sb.AppendLine("- Observed State setter or sensor input API style (properties, update methods, or snapshot parameters).");
        sb.AppendLine("- Namespace, folder, and project layout.");

        return sb.ToString();
    }

    private static string BuildSubgraphJson(
        KnowledgeGraphDocument document,
        SpecPacketMode mode,
        SpecDiffResult? diff,
        List<LintDiagnostic> diagnostics,
        int errorCount,
        int warningCount,
        List<string> targetAcIds,
        List<string> lateralAcIds,
        HashSet<string> targetCompositeIds,
        HashSet<string> effectiveAtomicIds,
        HashSet<string> scopedJourneyIds,
        HashSet<string> scopedTermIds,
        List<StateRoleInfo> scopedRoles,
        IReadOnlyList<StateSpaceExpansionResult> truthTables,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById,
        Dictionary<string, CanonicalRequirementNode> reqById,
        Dictionary<string, UserJourney> journeyById,
        Dictionary<string, AchievementCriterion> acById)
    {
        var allAcIds = targetAcIds.Union(lateralAcIds, StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal);
        var allReqIds = targetCompositeIds.Union(effectiveAtomicIds, StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal);

        var payload = new
        {
            mode,
            sourceSchema = "2.3",
            documentId = document.DocumentId,
            documentVersion = document.DocumentVersion,
            projectTitle = document.Title,
            lintStatus = new
            {
                errorCount,
                warningCount,
                diagnostics
            },
            targetAcIds,
            lateralAcIds,
            stateRoles = scopedRoles,
            glossary = scopedTermIds
                .Where(glossaryById.ContainsKey)
                .OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => glossaryById[id])
                .ToList(),
            requirements = allReqIds
                .Where(reqById.ContainsKey)
                .Select(id => reqById[id])
                .ToList(),
            achievementCriteria = allAcIds
                .Where(acById.ContainsKey)
                .Select(id => acById[id])
                .ToList(),
            journeys = scopedJourneyIds
                .Where(journeyById.ContainsKey)
                .OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => journeyById[id])
                .ToList(),
            truthTables,
            diff = mode == SpecPacketMode.Delta ? diff : null
        };

        return JsonSerializer.Serialize(payload, SubgraphJsonOptions);
    }

    private sealed record LateralGuardrailInfo(
        string AcId,
        string AcTitle,
        IReadOnlyList<string> SharedStateVariables,
        IReadOnlyList<string> TriggeringEntityIds);

    private static bool IsProhibit(
        CanonicalRequirementNode req,
        Dictionary<string, BehaviorDefinition> behaviorById) =>
        req.Behavior is not null
        && !string.IsNullOrWhiteSpace(req.Behavior.BehaviorDefRef)
        && behaviorById.TryGetValue(req.Behavior.BehaviorDefRef, out var def)
        && def.Effect == SemanticEffect.Prohibit;

    private static void CollectRequirementTermIds(
        CanonicalRequirementNode req,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById,
        HashSet<string> target)
    {
        AddIfKnown(req.SubjectSystemRef, glossaryById, target);
        AddIfKnown(req.ActorRef, glossaryById, target);
        AddIfKnown(req.TriggerEventRef, glossaryById, target);
        foreach (var pre in req.Preconditions)
        {
            AddIfKnown(pre.StateTermRef, glossaryById, target);
        }
        if (req.Behavior is not null)
        {
            AddIfKnown(req.Behavior.TargetTermRef, glossaryById, target);
        }
    }

    private static void AddIfKnown(
        string? termId,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById,
        HashSet<string> target)
    {
        if (!string.IsNullOrWhiteSpace(termId) && glossaryById.ContainsKey(termId))
        {
            target.Add(termId);
        }
    }

    private static string FormatEnumWithDefault(IReadOnlyList<string> allowedValues, string? defaultValue)
    {
        if (allowedValues.Count == 0)
        {
            return "(untyped)";
        }

        return string.Join(" | ", allowedValues.Select(v =>
            string.Equals(v, defaultValue, StringComparison.Ordinal)
                ? $"`{v}` (default)"
                : $"`{v}`"));
    }

    private static string EscapeMarkdownTableCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(value.Length + 8);
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '\r')
            {
                if (i + 1 < value.Length && value[i + 1] == '\n')
                {
                    i++;
                }
                sb.Append(' ');
            }
            else if (ch == '\n' || char.IsControl(ch))
            {
                sb.Append(' ');
            }
            else if (ch == '|')
            {
                sb.Append(@"\|");
            }
            else
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private static string FormatMarkdownCodeCell(string? value)
    {
        var escaped = EscapeMarkdownTableCell(value);
        if (!escaped.Contains('`', StringComparison.Ordinal))
        {
            return $"`{escaped}`";
        }

        // CommonMark: use a backtick fence longer than any consecutive backtick run in content
        var maxRun = 0;
        var currentRun = 0;
        foreach (var ch in escaped)
        {
            if (ch == '`')
            {
                currentRun++;
                if (currentRun > maxRun)
                {
                    maxRun = currentRun;
                }
            }
            else
            {
                currentRun = 0;
            }
        }

        var fence = new string('`', maxRun + 1);
        var needsPadding = escaped.StartsWith('`') || escaped.EndsWith('`') || escaped.StartsWith(' ') || escaped.EndsWith(' ');
        return needsPadding ? $"{fence} {escaped} {fence}" : $"{fence}{escaped}{fence}";
    }
}
