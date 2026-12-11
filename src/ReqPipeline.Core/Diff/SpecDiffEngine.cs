using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Diff;

/// <summary>
/// Pure deterministic ID-keyed structural diff engine comparing a Baseline and Current
/// <see cref="KnowledgeGraphDocument"/> across Glossary, BehaviorCatalog, Rationales,
/// Composite/Atomic Requirements, FSM Transitions, Journeys, and AchievementCriteria.
/// </summary>
public static class SpecDiffEngine
{
    public static class EntityTypes
    {
        public const string Glossary = "Glossary";
        public const string BehaviorDef = "BehaviorDef";
        public const string Rationale = "Rationale";
        public const string CompositeReq = "CompositeReq";
        public const string AtomicReq = "AtomicReq";
        public const string Transition = "Transition";
        public const string Journey = "Journey";
        public const string AchievementCriterion = "AC";
    }

    public static SpecDiffResult Diff(
        KnowledgeGraphDocument baseline,
        KnowledgeGraphDocument current,
        bool includeUnchanged = false,
        string? baselineLabel = null,
        string? currentLabel = null)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(current);

        var resolvedBaselineLabel = ResolveLabel(baselineLabel, baseline.DocumentVersion, "Baseline");
        var resolvedCurrentLabel = ResolveLabel(currentLabel, current.DocumentVersion, "Current");

        var entities = new List<EntityDiff>();

        DiffGlossary(baseline.Glossary, current.Glossary, includeUnchanged, entities);
        DiffBehaviorCatalog(baseline.BehaviorCatalog, current.BehaviorCatalog, includeUnchanged, entities);
        DiffRationales(baseline.Rationales, current.Rationales, includeUnchanged, entities);
        DiffRequirements(baseline, current, includeUnchanged, entities);
        DiffTransitions(baseline, current, includeUnchanged, entities);
        DiffJourneys(baseline.Journeys, current.Journeys, includeUnchanged, entities);
        DiffAchievementCriteria(baseline.AchievementCriteria, current.AchievementCriteria, includeUnchanged, entities);

        var impact = ChangeImpactAnalyzer.Analyze(baseline, current, entities);

        return new SpecDiffResult(
            resolvedBaselineLabel,
            resolvedCurrentLabel,
            entities,
            impact);
    }

    private static string ResolveLabel(string? explicitLabel, string? documentVersion, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(explicitLabel))
        {
            return explicitLabel.Trim();
        }

        if (!string.IsNullOrWhiteSpace(documentVersion))
        {
            return documentVersion.Trim();
        }

        return fallback;
    }

    private static void DiffGlossary(
        List<ApprovedGlossaryTerm> baselineItems,
        List<ApprovedGlossaryTerm> currentItems,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ToIdMap(baselineItems, t => t.Id);
        var currMap = ToIdMap(currentItems, t => t.Id);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Glossary, id, FormatGlossaryLabel(c!), DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Glossary, id, FormatGlossaryLabel(b!), DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var changes = CompareGlossaryTerm(b!, c!);
                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(EntityTypes.Glossary, id, FormatGlossaryLabel(c!), DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(EntityTypes.Glossary, id, FormatGlossaryLabel(c!), DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private static List<FieldChange> CompareGlossaryTerm(ApprovedGlossaryTerm b, ApprovedGlossaryTerm c)
    {
        var changes = new List<FieldChange>();
        CompareString("CanonicalName", b.CanonicalName, c.CanonicalName, changes);
        CompareString("DisplayName", b.DisplayName, c.DisplayName, changes);
        CompareString("ConceptType", b.ConceptType.ToString(), c.ConceptType.ToString(), changes);
        CompareString("Namespace", b.Namespace, c.Namespace, changes);
        CompareString("Description", b.Description, c.Description, changes);
        CompareString("Unit", b.Unit, c.Unit, changes);
        CompareString("AbstractionNote", b.AbstractionNote, c.AbstractionNote, changes);
        CompareList("Aliases", b.Aliases, c.Aliases, changes);
        CompareList("DeprecatedLabels", b.DeprecatedLabels, c.DeprecatedLabels, changes);
        CompareString("LogicalType.Kind", b.LogicalType.Kind.ToString(), c.LogicalType.Kind.ToString(), changes);
        CompareList("LogicalType.AllowedValues", b.LogicalType.AllowedValues, c.LogicalType.AllowedValues, changes);
        CompareDictionary("LogicalType.ValueLabels", b.LogicalType.ValueLabels, c.LogicalType.ValueLabels, changes);
        return changes;
    }

    private static void DiffBehaviorCatalog(
        List<BehaviorDefinition> baselineItems,
        List<BehaviorDefinition> currentItems,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ToIdMap(baselineItems, x => x.BehaviorDefId);
        var currMap = ToIdMap(currentItems, x => x.BehaviorDefId);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.BehaviorDef, id, c!.CanonicalLabel, DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.BehaviorDef, id, b!.CanonicalLabel, DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var changes = new List<FieldChange>();
                CompareString("CanonicalLabel", b!.CanonicalLabel, c!.CanonicalLabel, changes);
                CompareString("JapaneseLabel", b.JapaneseLabel, c.JapaneseLabel, changes);
                CompareString("Description", b.Description, c.Description, changes);
                CompareString("Effect", b.Effect.ToString(), c.Effect.ToString(), changes);
                CompareList("AllowedTargetTypes", b.AllowedTargetTypes.Select(t => t.ToString()), c.AllowedTargetTypes.Select(t => t.ToString()), changes);
                CompareString("RequiresFromValue", b.RequiresFromValue.ToString(), c.RequiresFromValue.ToString(), changes);
                CompareString("RequiresToValue", b.RequiresToValue.ToString(), c.RequiresToValue.ToString(), changes);
                CompareString("JapaneseTemplate", b.JapaneseTemplate, c.JapaneseTemplate, changes);
                CompareString("EnglishTemplate", b.EnglishTemplate, c.EnglishTemplate, changes);

                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(EntityTypes.BehaviorDef, id, c.CanonicalLabel, DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(EntityTypes.BehaviorDef, id, c.CanonicalLabel, DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private static void DiffRationales(
        List<RationaleNode> baselineItems,
        List<RationaleNode> currentItems,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ToIdMap(baselineItems, x => x.Id);
        var currMap = ToIdMap(currentItems, x => x.Id);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Rationale, id, c!.Title, DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Rationale, id, b!.Title, DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var changes = new List<FieldChange>();
                CompareString("Title", b!.Title, c!.Title, changes);
                CompareString("Description", b.Description, c.Description, changes);
                CompareString("Stakeholder", b.Stakeholder, c.Stakeholder, changes);

                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(EntityTypes.Rationale, id, c.Title, DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(EntityTypes.Rationale, id, c.Title, DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private static void DiffRequirements(
        KnowledgeGraphDocument baseline,
        KnowledgeGraphDocument current,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ToIdMap(baseline.Requirements, x => x.Id);
        var currMap = ToIdMap(current.Requirements, x => x.Id);

        var baseBehaviors = ToIdMap(baseline.BehaviorCatalog, x => x.BehaviorDefId);
        var currBehaviors = ToIdMap(current.BehaviorCatalog, x => x.BehaviorDefId);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                var entityType = ResolveReqEntityType(c!.NodeKind);
                output.Add(new EntityDiff(entityType, id, c.Title, DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                var entityType = ResolveReqEntityType(b!.NodeKind);
                output.Add(new EntityDiff(entityType, id, b.Title, DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var entityType = ResolveReqEntityType(c!.NodeKind);
                var changes = CompareRequirement(b!, c!, baseBehaviors, currBehaviors);
                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(entityType, id, c.Title, DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(entityType, id, c.Title, DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private static List<FieldChange> CompareRequirement(
        CanonicalRequirementNode b,
        CanonicalRequirementNode c,
        Dictionary<string, BehaviorDefinition> baseBehaviors,
        Dictionary<string, BehaviorDefinition> currBehaviors)
    {
        var changes = new List<FieldChange>();
        CompareString("Title", b.Title, c.Title, changes);
        CompareString("Summary", b.Summary, c.Summary, changes);
        CompareString("Namespace", b.Namespace, c.Namespace, changes);
        CompareString("NodeKind", b.NodeKind.ToString(), c.NodeKind.ToString(), changes);
        CompareString("ParentRequirementId", b.ParentRequirementId, c.ParentRequirementId, changes);
        CompareList("RationaleRefs", b.RationaleRefs, c.RationaleRefs, changes);
        CompareString("EarsPattern", b.EarsPattern.ToString(), c.EarsPattern.ToString(), changes);
        CompareString("SubjectSystemRef", b.SubjectSystemRef, c.SubjectSystemRef, changes);
        CompareString("ActorRef", b.ActorRef, c.ActorRef, changes);
        CompareString("TriggerEventRef", b.TriggerEventRef, c.TriggerEventRef, changes);
        CompareString("Preconditions", FormatPreconditions(b.Preconditions), FormatPreconditions(c.Preconditions), changes);

        var bIsProhibit = IsProhibit(b.Behavior, baseBehaviors);
        var cIsProhibit = IsProhibit(c.Behavior, currBehaviors);
        if (bIsProhibit != cIsProhibit)
        {
            changes.Add(new FieldChange("IsProhibit", bIsProhibit.ToString(), cIsProhibit.ToString()));
        }

        CompareString("Behavior.BehaviorDefRef", b.Behavior?.BehaviorDefRef, c.Behavior?.BehaviorDefRef, changes);
        CompareString("Behavior.TargetTermRef", b.Behavior?.TargetTermRef, c.Behavior?.TargetTermRef, changes);
        CompareString("Behavior.FromValue", b.Behavior?.FromValue, c.Behavior?.FromValue, changes);
        CompareString("Behavior.ToValue", b.Behavior?.ToValue, c.Behavior?.ToValue, changes);
        CompareString("Behavior.ProhibitedBehaviorDefRef", b.Behavior?.ProhibitedBehaviorDefRef, c.Behavior?.ProhibitedBehaviorDefRef, changes);
        CompareString("Behavior.ProhibitedToValue", b.Behavior?.ProhibitedToValue, c.Behavior?.ProhibitedToValue, changes);
        CompareString("Behavior.Timing", b.Behavior?.Timing.ToString(), c.Behavior?.Timing.ToString(), changes);
        CompareString("Behavior.Notes", b.Behavior?.Notes, c.Behavior?.Notes, changes);

        return changes;
    }

    private static void DiffTransitions(
        KnowledgeGraphDocument baseline,
        KnowledgeGraphDocument current,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ExtractTransitionMap(baseline);
        var currMap = ExtractTransitionMap(current);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Transition, id, FormatTransitionLabel(c!), DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Transition, id, FormatTransitionLabel(b!), DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var changes = new List<FieldChange>();
                CompareString("StateTermId", b!.StateTermId, c!.StateTermId, changes);
                CompareString("FromValue", b.Transition.FromValue, c.Transition.FromValue, changes);
                CompareString("ToValue", b.Transition.ToValue, c.Transition.ToValue, changes);
                CompareString("TriggerEventRef", b.Transition.TriggerEventRef, c.Transition.TriggerEventRef, changes);
                CompareString("RequirementTitle", b.Transition.RequirementTitle, c.Transition.RequirementTitle, changes);

                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(EntityTypes.Transition, id, FormatTransitionLabel(c), DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(EntityTypes.Transition, id, FormatTransitionLabel(c), DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private sealed record TransitionEntry(string StateTermId, string StateCanonicalName, FsmTransition Transition);

    private static Dictionary<string, TransitionEntry> ExtractTransitionMap(KnowledgeGraphDocument doc)
    {
        var result = new Dictionary<string, TransitionEntry>(StringComparer.Ordinal);
        foreach (var fsm in FsmGraphBuilder.Build(doc))
        {
            foreach (var tr in fsm.Transitions)
            {
                var key = $"{fsm.StateTermId}:{tr.RequirementId}";
                result.TryAdd(key, new TransitionEntry(fsm.StateTermId, fsm.CanonicalName, tr));
            }
        }

        return result;
    }

    private static string FormatTransitionLabel(TransitionEntry entry)
    {
        var trigger = !string.IsNullOrWhiteSpace(entry.Transition.TriggerCanonicalName)
            ? $" [{entry.Transition.TriggerCanonicalName}]"
            : string.Empty;
        return $"{entry.StateCanonicalName}: {entry.Transition.FromValue} -> {entry.Transition.ToValue}{trigger}";
    }

    private static void DiffJourneys(
        List<UserJourney> baselineItems,
        List<UserJourney> currentItems,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ToIdMap(baselineItems, x => x.Id);
        var currMap = ToIdMap(currentItems, x => x.Id);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Journey, id, c!.Title, DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.Journey, id, b!.Title, DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var changes = new List<FieldChange>();
                CompareString("Title", b!.Title, c!.Title, changes);
                CompareString("Description", b.Description, c.Description, changes);
                CompareDictionary("InitialStates", b.InitialStates, c.InitialStates, changes);
                CompareString("Steps", FormatSteps(b.Steps), FormatSteps(c.Steps), changes);

                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(EntityTypes.Journey, id, c.Title, DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(EntityTypes.Journey, id, c.Title, DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private static void DiffAchievementCriteria(
        List<AchievementCriterion> baselineItems,
        List<AchievementCriterion> currentItems,
        bool includeUnchanged,
        List<EntityDiff> output)
    {
        var baseMap = ToIdMap(baselineItems, x => x.Id);
        var currMap = ToIdMap(currentItems, x => x.Id);

        foreach (var id in AllSortedIds(baseMap.Keys, currMap.Keys))
        {
            var inBase = baseMap.TryGetValue(id, out var b);
            var inCurr = currMap.TryGetValue(id, out var c);

            if (!inBase && inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.AchievementCriterion, id, c!.Title, DiffChangeKind.Added, []));
            }
            else if (inBase && !inCurr)
            {
                output.Add(new EntityDiff(EntityTypes.AchievementCriterion, id, b!.Title, DiffChangeKind.Deleted, []));
            }
            else if (inBase && inCurr)
            {
                var changes = new List<FieldChange>();
                CompareString("RationaleId", b!.RationaleId, c!.RationaleId, changes);
                CompareString("Title", b.Title, c.Title, changes);
                CompareString("Description", b.Description, c.Description, changes);
                CompareList("LinkedCompositeIds", b.LinkedCompositeIds, c.LinkedCompositeIds, changes);
                CompareList("LinkedJourneyIds", b.LinkedJourneyIds, c.LinkedJourneyIds, changes);
                CompareList("ViewpointTags", b.ViewpointTags, c.ViewpointTags, changes);
                CompareString("ManualVerificationNote", b.ManualVerificationNote, c.ManualVerificationNote, changes);

                if (changes.Count > 0)
                {
                    output.Add(new EntityDiff(EntityTypes.AchievementCriterion, id, c.Title, DiffChangeKind.Modified, changes));
                }
                else if (includeUnchanged)
                {
                    output.Add(new EntityDiff(EntityTypes.AchievementCriterion, id, c.Title, DiffChangeKind.Unchanged, []));
                }
            }
        }
    }

    private static string ResolveReqEntityType(RequirementNodeKind kind) =>
        kind == RequirementNodeKind.Composite ? EntityTypes.CompositeReq : EntityTypes.AtomicReq;

    private static bool IsProhibit(BehaviorNode? behavior, Dictionary<string, BehaviorDefinition> catalog) =>
        behavior is not null
        && !string.IsNullOrWhiteSpace(behavior.BehaviorDefRef)
        && catalog.TryGetValue(behavior.BehaviorDefRef, out var def)
        && def.Effect == SemanticEffect.Prohibit;

    private static string FormatGlossaryLabel(ApprovedGlossaryTerm term) =>
        !string.IsNullOrWhiteSpace(term.DisplayName) && !string.Equals(term.DisplayName, term.CanonicalName, StringComparison.Ordinal)
            ? $"{term.CanonicalName} ({term.DisplayName})"
            : term.CanonicalName;

    private static string FormatPreconditions(List<PreconditionClause> preconditions)
    {
        if (preconditions.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(" AND ", preconditions.Select(p =>
            $"{p.StateTermRef} {p.Operator} [{string.Join(", ", p.ExpectedValues)}]"));
    }

    private static string FormatSteps(List<JourneyStep> steps)
    {
        if (steps.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(" -> ", steps.Select(s =>
            $"{s.StepId}:{s.RequirementRef}({s.UserAction})"));
    }

    private static void CompareString(string fieldName, string? before, string? after, List<FieldChange> changes)
    {
        var normBefore = string.IsNullOrEmpty(before) ? null : before;
        var normAfter = string.IsNullOrEmpty(after) ? null : after;
        if (!string.Equals(normBefore, normAfter, StringComparison.Ordinal))
        {
            changes.Add(new FieldChange(fieldName, normBefore, normAfter));
        }
    }

    private static void CompareList(string fieldName, IEnumerable<string> before, IEnumerable<string> after, List<FieldChange> changes)
    {
        var beforeStr = string.Join(", ", before);
        var afterStr = string.Join(", ", after);
        if (!string.Equals(beforeStr, afterStr, StringComparison.Ordinal))
        {
            changes.Add(new FieldChange(
                fieldName,
                string.IsNullOrEmpty(beforeStr) ? null : beforeStr,
                string.IsNullOrEmpty(afterStr) ? null : afterStr));
        }
    }

    private static void CompareDictionary(
        string fieldName,
        IDictionary<string, string> before,
        IDictionary<string, string> after,
        List<FieldChange> changes)
    {
        var beforeStr = FormatDict(before);
        var afterStr = FormatDict(after);
        if (!string.Equals(beforeStr, afterStr, StringComparison.Ordinal))
        {
            changes.Add(new FieldChange(
                fieldName,
                string.IsNullOrEmpty(beforeStr) ? null : beforeStr,
                string.IsNullOrEmpty(afterStr) ? null : afterStr));
        }
    }

    private static string FormatDict(IDictionary<string, string> dict)
    {
        if (dict.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(", ", dict
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{kv.Key}={kv.Value}"));
    }

    private static Dictionary<string, T> ToIdMap<T>(IEnumerable<T> items, Func<T, string> idSelector)
    {
        var map = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var id = idSelector(item);
            if (!string.IsNullOrWhiteSpace(id))
            {
                map.TryAdd(id, item);
            }
        }

        return map;
    }

    private static List<string> AllSortedIds(IEnumerable<string> a, IEnumerable<string> b) =>
        a.Union(b, StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
}
