using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Diff;

/// <summary>
/// XDDP change impact propagation engine:
/// 1. Direct Impact (changed ACs, Journeys, or ACs linked to changed requirements/transitions)
/// 2. Lateral Impact (non-direct ACs sharing at least one StateVariable/LifecycleState with changed entities or direct ACs)
/// 3. Deleted-Reference Orphan Check (surviving ACs/Journeys still referencing deleted entities)
/// 4. Selective test filter command generation (xUnit --filter and plain AC tag list)
/// </summary>
public static class ChangeImpactAnalyzer
{
    public static ChangeImpactResult Analyze(
        KnowledgeGraphDocument baseline,
        KnowledgeGraphDocument current,
        IReadOnlyList<EntityDiff> diffs)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(diffs);

        var changedDiffs = diffs.Where(d => d.Kind != DiffChangeKind.Unchanged).ToList();
        if (changedDiffs.Count == 0)
        {
            return new ChangeImpactResult([], [], [], string.Empty)
            {
                OrphanReferences = [],
                TagList = string.Empty
            };
        }

        var changedAcIds = new HashSet<string>(StringComparer.Ordinal);
        var changedReqIds = new HashSet<string>(StringComparer.Ordinal);
        var changedJourneyIds = new HashSet<string>(StringComparer.Ordinal);
        var changedGlossaryIds = new HashSet<string>(StringComparer.Ordinal);
        var deletedReqIds = new HashSet<string>(StringComparer.Ordinal);
        var deletedGlossaryIds = new HashSet<string>(StringComparer.Ordinal);
        var deletedJourneyIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var diff in changedDiffs)
        {
            switch (diff.EntityType)
            {
                case SpecDiffEngine.EntityTypes.AchievementCriterion:
                    changedAcIds.Add(diff.EntityId);
                    break;
                case SpecDiffEngine.EntityTypes.CompositeReq:
                case SpecDiffEngine.EntityTypes.AtomicReq:
                    changedReqIds.Add(diff.EntityId);
                    if (diff.Kind == DiffChangeKind.Deleted)
                    {
                        deletedReqIds.Add(diff.EntityId);
                    }
                    break;
                case SpecDiffEngine.EntityTypes.Transition:
                    // Transition EntityId format is "{StateTermId}:{RequirementId}"
                    var sepIdx = diff.EntityId.IndexOf(':');
                    if (sepIdx >= 0 && sepIdx + 1 < diff.EntityId.Length)
                    {
                        changedReqIds.Add(diff.EntityId[(sepIdx + 1)..]);
                    }
                    break;
                case SpecDiffEngine.EntityTypes.Journey:
                    changedJourneyIds.Add(diff.EntityId);
                    if (diff.Kind == DiffChangeKind.Deleted)
                    {
                        deletedJourneyIds.Add(diff.EntityId);
                    }
                    break;
                case SpecDiffEngine.EntityTypes.Glossary:
                    changedGlossaryIds.Add(diff.EntityId);
                    if (diff.Kind == DiffChangeKind.Deleted)
                    {
                        deletedGlossaryIds.Add(diff.EntityId);
                    }
                    break;
            }
        }

        // Build lookup indices for both current and baseline (needed for deleted entities)
        var currentTraceByAc = AcTraceabilityAnalyzer.AnalyzeAll(current);
        var baselineTraceByAc = AcTraceabilityAnalyzer.AnalyzeAll(baseline);

        var currentGlossaryById = BuildGlossaryMap(current);
        var baselineGlossaryById = BuildGlossaryMap(baseline);
        var currentReqsById = BuildRequirementMap(current);
        var baselineReqsById = BuildRequirementMap(baseline);
        var currentJourneysById = BuildJourneyMap(current);

        // 1. Direct Impact on ACs
        var directlyImpactedAcIds = new HashSet<string>(changedAcIds, StringComparer.Ordinal);

        foreach (var ac in current.AchievementCriteria)
        {
            if (string.IsNullOrWhiteSpace(ac.Id))
            {
                continue;
            }

            if (directlyImpactedAcIds.Contains(ac.Id))
            {
                continue;
            }

            var linkedToChangedComposite = ac.LinkedCompositeIds.Any(changedReqIds.Contains);
            var linkedToChangedJourney = ac.LinkedJourneyIds.Any(changedJourneyIds.Contains);
            var linkedToChangedAtomic = currentTraceByAc.TryGetValue(ac.Id, out var trace)
                && trace.ResolvedAtomicIds.Any(changedReqIds.Contains);

            var linkedJourneyUsesChangedReq = ac.LinkedJourneyIds.Any(jId =>
                currentJourneysById.TryGetValue(jId, out var j)
                && j.Steps.Any(s => !string.IsNullOrWhiteSpace(s.RequirementRef) && changedReqIds.Contains(s.RequirementRef)));

            if (linkedToChangedComposite || linkedToChangedJourney || linkedToChangedAtomic || linkedJourneyUsesChangedReq)
            {
                directlyImpactedAcIds.Add(ac.Id);
            }
        }

        // Also check baseline ACs that still exist in current if a deleted child requirement belonged to their composite
        foreach (var ac in current.AchievementCriteria)
        {
            if (string.IsNullOrWhiteSpace(ac.Id) || directlyImpactedAcIds.Contains(ac.Id))
            {
                continue;
            }

            if (baselineTraceByAc.TryGetValue(ac.Id, out var baseTrace)
                && baseTrace.ResolvedAtomicIds.Any(changedReqIds.Contains))
            {
                directlyImpactedAcIds.Add(ac.Id);
            }
        }

        // 2. Direct Impact on Journeys
        var impactedJourneyIds = new HashSet<string>(changedJourneyIds, StringComparer.Ordinal);
        foreach (var journey in current.Journeys)
        {
            if (string.IsNullOrWhiteSpace(journey.Id))
            {
                continue;
            }

            var touchesChangedReq = journey.Steps.Any(s =>
                !string.IsNullOrWhiteSpace(s.RequirementRef) && changedReqIds.Contains(s.RequirementRef));
            var touchesChangedState = journey.InitialStates.Keys.Any(changedGlossaryIds.Contains);

            if (touchesChangedReq || touchesChangedState)
            {
                impactedJourneyIds.Add(journey.Id);
            }
        }

        // Any journey linked to a directly impacted AC is also in the impacted journey set
        foreach (var ac in current.AchievementCriteria)
        {
            if (!string.IsNullOrWhiteSpace(ac.Id) && directlyImpactedAcIds.Contains(ac.Id))
            {
                foreach (var jId in ac.LinkedJourneyIds)
                {
                    if (!string.IsNullOrWhiteSpace(jId))
                    {
                        impactedJourneyIds.Add(jId);
                    }
                }
            }
        }

        // 3. Lateral Impact via shared StateVariables / LifecycleStates
        // Map: stateTermId -> set of triggering entity IDs (changed requirements, changed glossary state terms, or directly impacted ACs)
        var triggeringEntitiesByState = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void RegisterTrigger(string stateTermId, string triggerId)
        {
            if (!IsStateTerm(stateTermId, currentGlossaryById, baselineGlossaryById))
            {
                return;
            }

            if (!triggeringEntitiesByState.TryGetValue(stateTermId, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                triggeringEntitiesByState[stateTermId] = set;
            }

            set.Add(triggerId);
        }

        // 3a. Changed glossary state variables themselves
        foreach (var termId in changedGlossaryIds)
        {
            RegisterTrigger(termId, termId);
        }

        // 3b. Changed requirements (current and baseline for deletions/modifications)
        foreach (var reqId in changedReqIds)
        {
            if (currentReqsById.TryGetValue(reqId, out var currReq))
            {
                foreach (var termId in CollectRequirementStateTerms(currReq))
                {
                    RegisterTrigger(termId, reqId);
                }
            }

            if (baselineReqsById.TryGetValue(reqId, out var baseReq))
            {
                foreach (var termId in CollectRequirementStateTerms(baseReq))
                {
                    RegisterTrigger(termId, reqId);
                }
            }
        }

        // 3c. Directly impacted ACs' referenced state variables
        foreach (var directAcId in directlyImpactedAcIds)
        {
            if (currentTraceByAc.TryGetValue(directAcId, out var currTrace))
            {
                foreach (var termId in currTrace.ReferencedTermIds)
                {
                    RegisterTrigger(termId, directAcId);
                }
            }
            else if (baselineTraceByAc.TryGetValue(directAcId, out var baseTrace))
            {
                foreach (var termId in baseTrace.ReferencedTermIds)
                {
                    RegisterTrigger(termId, directAcId);
                }
            }
        }

        var laterallyImpactedAcs = new List<LateralImpactEntry>();
        foreach (var ac in current.AchievementCriteria)
        {
            if (string.IsNullOrWhiteSpace(ac.Id) || directlyImpactedAcIds.Contains(ac.Id))
            {
                continue;
            }

            if (!currentTraceByAc.TryGetValue(ac.Id, out var trace))
            {
                continue;
            }

            var sharedStates = new SortedSet<string>(StringComparer.Ordinal);
            var triggers = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var termId in trace.ReferencedTermIds)
            {
                if (triggeringEntitiesByState.TryGetValue(termId, out var triggerSet))
                {
                    sharedStates.Add(termId);
                    foreach (var t in triggerSet)
                    {
                        triggers.Add(t);
                    }
                }
            }

            if (sharedStates.Count > 0)
            {
                laterallyImpactedAcs.Add(new LateralImpactEntry(
                    ac.Id,
                    sharedStates.ToList(),
                    triggers.ToList()));
            }
        }

        laterallyImpactedAcs.Sort((a, b) => string.Compare(a.AcId, b.AcId, StringComparison.Ordinal));

        // 4. Deleted-Reference Orphan Check
        var orphans = DetectOrphanReferences(current, deletedReqIds, deletedGlossaryIds, deletedJourneyIds);

        // 5. Selective Test Filter Output (Direct U Lateral)
        var sortedDirectAcs = directlyImpactedAcIds.OrderBy(id => id, StringComparer.Ordinal).ToList();
        var sortedImpactedJourneys = impactedJourneyIds.OrderBy(id => id, StringComparer.Ordinal).ToList();

        var allImpactedAcIds = sortedDirectAcs
            .Union(laterallyImpactedAcs.Select(l => l.AcId), StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        var filterCommand = allImpactedAcIds.Count > 0
            ? $"dotnet test --filter \"{string.Join("|", allImpactedAcIds.Select(id => $"AC={id}"))}\""
            : string.Empty;

        var tagList = string.Join(", ", allImpactedAcIds);

        return new ChangeImpactResult(
            sortedDirectAcs,
            laterallyImpactedAcs,
            sortedImpactedJourneys,
            filterCommand)
        {
            OrphanReferences = orphans,
            TagList = tagList
        };
    }

    private static List<OrphanReferenceWarning> DetectOrphanReferences(
        KnowledgeGraphDocument current,
        HashSet<string> deletedReqIds,
        HashSet<string> deletedGlossaryIds,
        HashSet<string> deletedJourneyIds)
    {
        var warnings = new List<OrphanReferenceWarning>();

        foreach (var ac in current.AchievementCriteria)
        {
            foreach (var compId in ac.LinkedCompositeIds)
            {
                if (deletedReqIds.Contains(compId))
                {
                    warnings.Add(new OrphanReferenceWarning(
                        SpecDiffEngine.EntityTypes.AchievementCriterion,
                        ac.Id,
                        SpecDiffEngine.EntityTypes.CompositeReq,
                        compId,
                        nameof(AchievementCriterion.LinkedCompositeIds)));
                }
            }

            foreach (var jId in ac.LinkedJourneyIds)
            {
                if (deletedJourneyIds.Contains(jId))
                {
                    warnings.Add(new OrphanReferenceWarning(
                        SpecDiffEngine.EntityTypes.AchievementCriterion,
                        ac.Id,
                        SpecDiffEngine.EntityTypes.Journey,
                        jId,
                        nameof(AchievementCriterion.LinkedJourneyIds)));
                }
            }
        }

        foreach (var journey in current.Journeys)
        {
            foreach (var stateId in journey.InitialStates.Keys)
            {
                if (deletedGlossaryIds.Contains(stateId))
                {
                    warnings.Add(new OrphanReferenceWarning(
                        SpecDiffEngine.EntityTypes.Journey,
                        journey.Id,
                        SpecDiffEngine.EntityTypes.Glossary,
                        stateId,
                        nameof(UserJourney.InitialStates)));
                }
            }

            foreach (var step in journey.Steps)
            {
                if (!string.IsNullOrWhiteSpace(step.RequirementRef) && deletedReqIds.Contains(step.RequirementRef))
                {
                    warnings.Add(new OrphanReferenceWarning(
                        SpecDiffEngine.EntityTypes.Journey,
                        journey.Id,
                        SpecDiffEngine.EntityTypes.AtomicReq,
                        step.RequirementRef,
                        $"Steps[{step.StepId}].RequirementRef"));
                }
            }
        }

        warnings.Sort((a, b) =>
        {
            var cmp = string.Compare(a.ReferencingEntityId, b.ReferencingEntityId, StringComparison.Ordinal);
            if (cmp != 0) return cmp;
            cmp = string.Compare(a.DeletedEntityId, b.DeletedEntityId, StringComparison.Ordinal);
            return cmp != 0 ? cmp : string.Compare(a.FieldName, b.FieldName, StringComparison.Ordinal);
        });

        return warnings;
    }

    private static bool IsStateTerm(
        string termId,
        Dictionary<string, ApprovedGlossaryTerm> currentGlossary,
        Dictionary<string, ApprovedGlossaryTerm> baselineGlossary)
    {
        if (currentGlossary.TryGetValue(termId, out var currTerm))
        {
            return currTerm.ConceptType is ConceptType.StateVariable or ConceptType.LifecycleState;
        }

        if (baselineGlossary.TryGetValue(termId, out var baseTerm))
        {
            return baseTerm.ConceptType is ConceptType.StateVariable or ConceptType.LifecycleState;
        }

        return false;
    }

    private static IEnumerable<string> CollectRequirementStateTerms(CanonicalRequirementNode req)
    {
        foreach (var pre in req.Preconditions)
        {
            if (!string.IsNullOrWhiteSpace(pre.StateTermRef))
            {
                yield return pre.StateTermRef;
            }
        }

        if (req.Behavior is not null && !string.IsNullOrWhiteSpace(req.Behavior.TargetTermRef))
        {
            yield return req.Behavior.TargetTermRef;
        }
    }

    private static Dictionary<string, ApprovedGlossaryTerm> BuildGlossaryMap(KnowledgeGraphDocument doc)
    {
        var map = new Dictionary<string, ApprovedGlossaryTerm>(StringComparer.Ordinal);
        foreach (var term in doc.Glossary)
        {
            if (!string.IsNullOrWhiteSpace(term.Id))
            {
                map.TryAdd(term.Id, term);
            }
        }
        return map;
    }

    private static Dictionary<string, CanonicalRequirementNode> BuildRequirementMap(KnowledgeGraphDocument doc)
    {
        var map = new Dictionary<string, CanonicalRequirementNode>(StringComparer.Ordinal);
        foreach (var req in doc.Requirements)
        {
            if (!string.IsNullOrWhiteSpace(req.Id))
            {
                map.TryAdd(req.Id, req);
            }
        }
        return map;
    }

    private static Dictionary<string, UserJourney> BuildJourneyMap(KnowledgeGraphDocument doc)
    {
        var map = new Dictionary<string, UserJourney>(StringComparer.Ordinal);
        foreach (var j in doc.Journeys)
        {
            if (!string.IsNullOrWhiteSpace(j.Id))
            {
                map.TryAdd(j.Id, j);
            }
        }
        return map;
    }
}
