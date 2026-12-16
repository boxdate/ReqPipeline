using System.Text.Json.Serialization;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Export;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TruthTableOutcome
{
    NoOp,
    Blocked,
    Transitioned,
    Unspecified
}

public sealed record TruthTableRow(
    string ControlledStateValue,
    IReadOnlyDictionary<string, string> ObservedStateValues,
    string EventId,
    string EventCanonicalName,
    TruthTableOutcome Outcome,
    string ResultingControlledState,
    IReadOnlyList<string> MatchedRequirementIds,
    string Note);

public sealed record FsmSliceEntry(
    string RequirementId,
    string RequirementTitle,
    string FromValue,
    string ToValue,
    string TriggerEventCanonicalName,
    string PreconditionsSummary,
    bool IsProhibit);

public sealed record StateSpaceExpansionResult(
    string ControlledStateTermId,
    string ControlledStateCanonicalName,
    IReadOnlyList<StateRoleInfo> RelevantObservedStates,
    IReadOnlyList<string> ScopedEventIds,
    IReadOnlyList<string> ScopedEventNames,
    long TotalStateSpaceSize,
    bool IsExhaustive,
    IReadOnlyList<TruthTableRow> Rows,
    IReadOnlyList<FsmSliceEntry> CompactSlice);

/// <summary>
/// Expands the Cartesian truth table (Controlled States x Relevant Observed States x Scoped Events)
/// for each Controlled State when total cells <= MaxCells (default 64).
/// Priority order: Already in target state (NoOp) > PROHIBIT (Blocked) > Transitioned > [UNSPECIFIED].
/// Falls back to a compact FSM slice table when total cells exceed MaxCells.
/// </summary>
public static class StateSpaceExpander
{
    public const int DefaultMaxCells = 64;
    public const string UnspecifiedMarker = "[UNSPECIFIED — clarify or treat as NoOp]";

    public static IReadOnlyList<StateSpaceExpansionResult> ExpandAll(
        KnowledgeGraphDocument document,
        ISet<string>? scopedAtomicIds = null,
        int maxCells = DefaultMaxCells)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (maxCells < 1)
        {
            maxCells = DefaultMaxCells;
        }

        var roles = StateRoleClassifier.Classify(document);
        var controlledStates = roles
            .Where(r => r.Role == StateRole.Controlled)
            .OrderBy(r => r.TermId, StringComparer.Ordinal)
            .ToList();

        var results = new List<StateSpaceExpansionResult>();
        foreach (var controlled in controlledStates)
        {
            var expanded = ExpandForControlledState(document, controlled, roles, scopedAtomicIds, maxCells);
            if (expanded is not null)
            {
                results.Add(expanded);
            }
        }

        return results;
    }

    public static StateSpaceExpansionResult? ExpandForControlledState(
        KnowledgeGraphDocument document,
        StateRoleInfo controlledState,
        IReadOnlyList<StateRoleInfo> allRoles,
        ISet<string>? scopedAtomicIds = null,
        int maxCells = DefaultMaxCells)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(controlledState);
        ArgumentNullException.ThrowIfNull(allRoles);

        if (controlledState.AllowedValues.Count == 0)
        {
            return null;
        }

        var glossaryById = document.Glossary
            .Where(t => !string.IsNullOrWhiteSpace(t.Id))
            .GroupBy(t => t.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var behaviorById = document.BehaviorCatalog
            .Where(b => !string.IsNullOrWhiteSpace(b.BehaviorDefId))
            .GroupBy(b => b.BehaviorDefId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var roleById = allRoles
            .Where(r => !string.IsNullOrWhiteSpace(r.TermId))
            .GroupBy(r => r.TermId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        // Collect all scoped Atomic requirements targeting this Controlled State
        var transitions = new List<CanonicalRequirementNode>();
        var prohibits = new List<CanonicalRequirementNode>();

        foreach (var req in document.Requirements)
        {
            if (req.NodeKind != RequirementNodeKind.Atomic
                || req.Behavior is null
                || !string.Equals(req.Behavior.TargetTermRef, controlledState.TermId, StringComparison.Ordinal))
            {
                continue;
            }

            if (scopedAtomicIds is not null && !scopedAtomicIds.Contains(req.Id))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(req.Behavior.BehaviorDefRef)
                || !behaviorById.TryGetValue(req.Behavior.BehaviorDefRef, out var def))
            {
                continue;
            }

            if (def.Effect == SemanticEffect.MutateState)
            {
                transitions.Add(req);
            }
            else if (def.Effect == SemanticEffect.Prohibit)
            {
                prohibits.Add(req);
            }
        }

        if (transitions.Count == 0 && prohibits.Count == 0)
        {
            return null;
        }

        transitions.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.Ordinal));
        prohibits.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.Ordinal));

        // Relevant observed states: Observed states referenced in preconditions of transitions/prohibits
        var observedStateIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var req in transitions.Concat(prohibits))
        {
            foreach (var pre in req.Preconditions)
            {
                if (!string.IsNullOrWhiteSpace(pre.StateTermRef)
                    && roleById.TryGetValue(pre.StateTermRef, out var roleInfo)
                    && roleInfo.Role == StateRole.Observed
                    && roleInfo.AllowedValues.Count > 0)
                {
                    observedStateIds.Add(pre.StateTermRef);
                }
            }
        }

        var relevantObserved = observedStateIds.Select(id => roleById[id]).ToList();

        // Scoped events: distinct TriggerEventRefs from transitions and prohibits
        var eventIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var req in transitions.Concat(prohibits))
        {
            if (!string.IsNullOrWhiteSpace(req.TriggerEventRef))
            {
                eventIds.Add(req.TriggerEventRef);
            }
        }

        var scopedEventIds = eventIds.ToList();
        var scopedEventNames = scopedEventIds
            .Select(id => glossaryById.TryGetValue(id, out var t) ? t.CanonicalName : id)
            .ToList();

        // Build compact FSM slice (always useful for fallback and summary)
        var compactSlice = BuildCompactSlice(transitions, prohibits, glossaryById);

        // Compute Cartesian product size safely without throwing OverflowException
        long totalSize = controlledState.AllowedValues.Count;
        var overflowed = false;
        foreach (var obs in relevantObserved)
        {
            var factor = obs.AllowedValues.Count;
            if (factor > 0 && totalSize > long.MaxValue / factor)
            {
                totalSize = long.MaxValue;
                overflowed = true;
                break;
            }

            totalSize *= factor;
        }

        var effectiveEventCount = Math.Max(1, scopedEventIds.Count);
        if (!overflowed)
        {
            if (effectiveEventCount > 0 && totalSize > long.MaxValue / effectiveEventCount)
            {
                totalSize = long.MaxValue;
            }
            else
            {
                totalSize *= effectiveEventCount;
            }
        }

        if (scopedEventIds.Count == 0 || totalSize > maxCells)
        {
            return new StateSpaceExpansionResult(
                controlledState.TermId,
                controlledState.CanonicalName,
                relevantObserved,
                scopedEventIds,
                scopedEventNames,
                totalSize,
                IsExhaustive: false,
                Rows: [],
                CompactSlice: compactSlice);
        }

        // Expand Cartesian product deterministically:
        // Event -> Controlled State -> Observed States (in TermId order, AllowedValues order)
        var observedCombos = BuildObservedCombinations(relevantObserved);
        var rows = new List<TruthTableRow>((int)totalSize);

        for (var eIdx = 0; eIdx < scopedEventIds.Count; eIdx++)
        {
            var eventId = scopedEventIds[eIdx];
            var eventName = scopedEventNames[eIdx];

            foreach (var controlledVal in controlledState.AllowedValues)
            {
                foreach (var obsCombo in observedCombos)
                {
                    var row = EvaluateCell(
                        controlledState.TermId,
                        controlledVal,
                        obsCombo,
                        eventId,
                        eventName,
                        transitions,
                        prohibits);
                    rows.Add(row);
                }
            }
        }

        return new StateSpaceExpansionResult(
            controlledState.TermId,
            controlledState.CanonicalName,
            relevantObserved,
            scopedEventIds,
            scopedEventNames,
            totalSize,
            IsExhaustive: true,
            Rows: rows,
            CompactSlice: compactSlice);
    }

    private static TruthTableRow EvaluateCell(
        string controlledTermId,
        string controlledVal,
        IReadOnlyDictionary<string, string> observedValues,
        string eventId,
        string eventName,
        List<CanonicalRequirementNode> transitions,
        List<CanonicalRequirementNode> prohibits)
    {
        var stateSnapshot = new Dictionary<string, string>(observedValues, StringComparer.Ordinal)
        {
            [controlledTermId] = controlledVal
        };

        // Transitions triggered by this event (or eventless transitions)
        var eventTransitions = transitions
            .Where(t => string.IsNullOrWhiteSpace(t.TriggerEventRef)
                || string.Equals(t.TriggerEventRef, eventId, StringComparison.Ordinal))
            .ToList();

        // Priority 1: Already in target state (NoOp)
        // If there is at least one transition for this event targeting controlledVal,
        // and NO transition for this event leaves controlledVal to a different state.
        var targetsCurrentState = eventTransitions.Where(t =>
            string.Equals(t.Behavior?.ToValue, controlledVal, StringComparison.Ordinal)).ToList();
        var leavesCurrentState = eventTransitions.Where(t =>
            (string.IsNullOrWhiteSpace(t.Behavior?.FromValue) || string.Equals(t.Behavior.FromValue, controlledVal, StringComparison.Ordinal))
            && !string.Equals(t.Behavior?.ToValue, controlledVal, StringComparison.Ordinal)).ToList();

        if (targetsCurrentState.Count > 0 && leavesCurrentState.Count == 0)
        {
            return new TruthTableRow(
                controlledVal,
                observedValues,
                eventId,
                eventName,
                TruthTableOutcome.NoOp,
                controlledVal,
                targetsCurrentState.Select(t => t.Id).OrderBy(id => id, StringComparer.Ordinal).ToList(),
                $"Already in target state `{controlledVal}`");
        }

        // Priority 2: PROHIBIT (Blocked)
        // Check prohibit rules whose trigger matches (or is state-driven/null), preconditions hold,
        // and whose prohibited action/toValue applies to at least one candidate transition leaving controlledVal
        // (or applies unconditionally to this event).
        var matchingProhibits = new List<CanonicalRequirementNode>();
        foreach (var p in prohibits)
        {
            var triggerMatches = string.IsNullOrWhiteSpace(p.TriggerEventRef)
                || string.Equals(p.TriggerEventRef, eventId, StringComparison.Ordinal);
            if (!triggerMatches || !PreconditionsHold(p.Preconditions, stateSnapshot))
            {
                continue;
            }

            if (ProhibitAppliesToEventTransitions(p, leavesCurrentState))
            {
                matchingProhibits.Add(p);
            }
        }

        if (matchingProhibits.Count > 0)
        {
            var ids = matchingProhibits.Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
            return new TruthTableRow(
                controlledVal,
                observedValues,
                eventId,
                eventName,
                TruthTableOutcome.Blocked,
                controlledVal,
                ids,
                $"Blocked by {string.Join(", ", ids)}");
        }

        // Priority 3: Transitioned
        var matchingTransitions = leavesCurrentState
            .Where(t => PreconditionsHold(t.Preconditions, stateSnapshot))
            .ToList();

        if (matchingTransitions.Count > 0)
        {
            var chosen = matchingTransitions
                .OrderBy(t => t.Id, StringComparer.Ordinal)
                .First();
            var toVal = chosen.Behavior?.ToValue ?? controlledVal;
            var ids = matchingTransitions.Select(t => t.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var note = matchingTransitions.Count > 1
                ? $"Transitioned to `{toVal}` (AMBIGUOUS: {string.Join(", ", ids)})"
                : $"Transitioned to `{toVal}` ({chosen.Id})";

            return new TruthTableRow(
                controlledVal,
                observedValues,
                eventId,
                eventName,
                TruthTableOutcome.Transitioned,
                toVal,
                ids,
                note);
        }

        // Fallback: Unspecified gap
        return new TruthTableRow(
            controlledVal,
            observedValues,
            eventId,
            eventName,
            TruthTableOutcome.Unspecified,
            controlledVal,
            [],
            UnspecifiedMarker);
    }

    private static bool ProhibitAppliesToEventTransitions(
        CanonicalRequirementNode prohibit,
        List<CanonicalRequirementNode> candidateTransitions)
    {
        var pb = prohibit.Behavior;
        if (pb is null)
        {
            return false;
        }

        // If prohibit explicitly specifies a trigger event and no specific prohibited behavior, it directly blocks this event.
        if (candidateTransitions.Count == 0)
        {
            return !string.IsNullOrWhiteSpace(prohibit.TriggerEventRef);
        }

        foreach (var tr in candidateTransitions)
        {
            if (tr.Behavior is null)
            {
                continue;
            }

            var actionMatches = string.IsNullOrWhiteSpace(pb.ProhibitedBehaviorDefRef)
                || string.Equals(pb.ProhibitedBehaviorDefRef, tr.Behavior.BehaviorDefRef, StringComparison.Ordinal);

            var toValueMatches = string.IsNullOrWhiteSpace(pb.ProhibitedToValue)
                || string.Equals(pb.ProhibitedToValue, tr.Behavior.ToValue, StringComparison.Ordinal);

            if (actionMatches && toValueMatches)
            {
                return true;
            }
        }

        return false;
    }

    private static bool PreconditionsHold(
        List<PreconditionClause> preconditions,
        IReadOnlyDictionary<string, string> stateSnapshot)
    {
        foreach (var clause in preconditions)
        {
            if (string.IsNullOrWhiteSpace(clause.StateTermRef))
            {
                continue;
            }

            if (!stateSnapshot.TryGetValue(clause.StateTermRef, out var actual))
            {
                // State not in snapshot — cannot evaluate as satisfied
                return false;
            }

            var satisfied = clause.Operator switch
            {
                ComparisonOperator.EQ or ComparisonOperator.IN =>
                    clause.ExpectedValues.Contains(actual, StringComparer.Ordinal),
                ComparisonOperator.NEQ =>
                    !clause.ExpectedValues.Contains(actual, StringComparer.Ordinal),
                _ => false
            };

            if (!satisfied)
            {
                return false;
            }
        }

        return true;
    }

    private static List<IReadOnlyDictionary<string, string>> BuildObservedCombinations(
        List<StateRoleInfo> observedStates)
    {
        var combos = new List<Dictionary<string, string>> { new(StringComparer.Ordinal) };

        foreach (var obs in observedStates)
        {
            var next = new List<Dictionary<string, string>>(combos.Count * obs.AllowedValues.Count);
            foreach (var existing in combos)
            {
                foreach (var val in obs.AllowedValues)
                {
                    var clone = new Dictionary<string, string>(existing, StringComparer.Ordinal)
                    {
                        [obs.TermId] = val
                    };
                    next.Add(clone);
                }
            }
            combos = next;
        }

        return combos.Cast<IReadOnlyDictionary<string, string>>().ToList();
    }

    private static List<FsmSliceEntry> BuildCompactSlice(
        List<CanonicalRequirementNode> transitions,
        List<CanonicalRequirementNode> prohibits,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById)
    {
        var list = new List<FsmSliceEntry>();

        foreach (var req in transitions.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            list.Add(new FsmSliceEntry(
                req.Id,
                req.Title,
                req.Behavior?.FromValue ?? "*",
                req.Behavior?.ToValue ?? "*",
                ResolveTermName(req.TriggerEventRef, glossaryById),
                FormatPreconditions(req.Preconditions, glossaryById),
                IsProhibit: false));
        }

        foreach (var req in prohibits.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            list.Add(new FsmSliceEntry(
                req.Id,
                req.Title,
                "*",
                $"PROHIBIT({req.Behavior?.ProhibitedBehaviorDefRef ?? "*"})",
                ResolveTermName(req.TriggerEventRef, glossaryById),
                FormatPreconditions(req.Preconditions, glossaryById),
                IsProhibit: true));
        }

        return list;
    }

    private static string ResolveTermName(string? termId, Dictionary<string, ApprovedGlossaryTerm> glossaryById)
    {
        if (string.IsNullOrWhiteSpace(termId))
        {
            return "(state-driven)";
        }

        return glossaryById.TryGetValue(termId, out var term) ? term.CanonicalName : termId;
    }

    private static string FormatPreconditions(
        List<PreconditionClause> preconditions,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById)
    {
        if (preconditions.Count == 0)
        {
            return "-";
        }

        return string.Join(" AND ", preconditions
            .OrderBy(p => p.StateTermRef, StringComparer.Ordinal)
            .ThenBy(p => p.Operator)
            .ThenBy(p => string.Join("|", p.ExpectedValues), StringComparer.Ordinal)
            .Select(p =>
            {
                var name = glossaryById.TryGetValue(p.StateTermRef, out var t) ? t.CanonicalName : p.StateTermRef;
                var op = p.Operator switch
                {
                    ComparisonOperator.EQ => "==",
                    ComparisonOperator.NEQ => "!=",
                    ComparisonOperator.IN => "IN",
                    _ => p.Operator.ToString()
                };
                return $"{name} {op} {string.Join("|", p.ExpectedValues)}";
            }));
    }
}
