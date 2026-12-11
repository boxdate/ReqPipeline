using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Testing;

namespace ReqPipeline.Core.Analysis;

public static class KnowledgeGraphViewModelBuilder
{
    private const int DefaultLabelMaxLength = 22;

    public static bool IsGraphEligibleConceptType(ConceptType conceptType) =>
        conceptType is ConceptType.LifecycleState
            or ConceptType.StateVariable
            or ConceptType.DomainObject
            or ConceptType.Attribute
            or ConceptType.Event;

    public static TraceGraphViewModel Build(
        KnowledgeGraphDocument document,
        TraceGraphBuildOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var opts = options ?? new TraceGraphBuildOptions();
        var viewModel = new TraceGraphViewModel();
        var addedNodeIds = new HashSet<string>(StringComparer.Ordinal);
        var addedEdgeIds = new HashSet<string>(StringComparer.Ordinal);

        void AddNode(TraceGraphNode node)
        {
            if (string.IsNullOrWhiteSpace(node.Id) || !addedNodeIds.Add(node.Id))
            {
                return;
            }

            viewModel.Nodes.Add(node);
        }

        void AddEdge(
            string relation,
            string source,
            string target,
            string label = "",
            List<string>? sharedTermNames = null,
            string? explicitId = null)
        {
            if (string.IsNullOrWhiteSpace(source)
                || string.IsNullOrWhiteSpace(target)
                || !addedNodeIds.Contains(source)
                || !addedNodeIds.Contains(target))
            {
                return;
            }

            var edgeId = explicitId ?? $"edge:{relation}:{source}->{target}";
            if (!addedEdgeIds.Add(edgeId))
            {
                return;
            }

            viewModel.Edges.Add(new TraceGraphEdge
            {
                Id = edgeId,
                Source = source,
                Target = target,
                Relation = relation,
                Label = label,
                SharedTermNames = sharedTermNames ?? new List<string>()
            });
        }

        // Lookup dictionaries
        var glossaryById = new Dictionary<string, ApprovedGlossaryTerm>(StringComparer.Ordinal);
        foreach (var term in document.Glossary)
        {
            if (!string.IsNullOrWhiteSpace(term.Id))
            {
                glossaryById.TryAdd(term.Id, term);
            }
        }

        var behaviorById = new Dictionary<string, BehaviorDefinition>(StringComparer.Ordinal);
        foreach (var behavior in document.BehaviorCatalog)
        {
            if (!string.IsNullOrWhiteSpace(behavior.BehaviorDefId))
            {
                behaviorById.TryAdd(behavior.BehaviorDefId, behavior);
            }
        }

        var requirementsById = new Dictionary<string, CanonicalRequirementNode>(StringComparer.Ordinal);
        var childrenByParentId = new Dictionary<string, List<CanonicalRequirementNode>>(StringComparer.Ordinal);
        foreach (var req in document.Requirements)
        {
            if (!string.IsNullOrWhiteSpace(req.Id))
            {
                requirementsById.TryAdd(req.Id, req);
            }

            if (!string.IsNullOrWhiteSpace(req.ParentRequirementId))
            {
                if (!childrenByParentId.TryGetValue(req.ParentRequirementId, out var children))
                {
                    children = [];
                    childrenByParentId[req.ParentRequirementId] = children;
                }

                children.Add(req);
            }
        }

        // 1. Rationale nodes
        var orderedRationales = document.Rationales
            .Where(r => !string.IsNullOrWhiteSpace(r.Id))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        foreach (var rat in orderedRationales)
        {
            AddNode(new TraceGraphNode
            {
                Id = rat.Id,
                Kind = TraceGraphNodeKinds.Rationale,
                Label = FormatIdTitleLabel(rat.Id, rat.Title),
                FullTitle = string.IsNullOrWhiteSpace(rat.Title) ? rat.Id : rat.Title,
                Description = rat.Description ?? string.Empty,
                SubKind = string.IsNullOrWhiteSpace(rat.Stakeholder) ? null : rat.Stakeholder,
                TargetRoute = "/"
            });
        }

        // 2. Composite requirement nodes
        var orderedComposites = document.Requirements
            .Where(r => r.NodeKind == RequirementNodeKind.Composite && !string.IsNullOrWhiteSpace(r.Id))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        var compositeIdSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in orderedComposites)
        {
            compositeIdSet.Add(comp.Id);
            AddNode(new TraceGraphNode
            {
                Id = comp.Id,
                Kind = TraceGraphNodeKinds.Composite,
                Label = FormatIdTitleLabel(comp.Id, comp.Title),
                FullTitle = string.IsNullOrWhiteSpace(comp.Title) ? comp.Id : comp.Title,
                Description = comp.Summary ?? string.Empty,
                SubKind = string.IsNullOrWhiteSpace(comp.Namespace) ? comp.EarsPattern.ToString() : comp.Namespace,
                TargetRoute = "/"
            });
        }

        // Contains edges: Rationale -> Composite
        foreach (var comp in orderedComposites)
        {
            var rationaleRefs = comp.RationaleRefs
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal);

            foreach (var ratId in rationaleRefs)
            {
                AddEdge(TraceGraphEdgeRelations.Contains, ratId, comp.Id);
            }
        }

        // 3. Atomic / Prohibit requirement nodes
        var orderedAtomics = document.Requirements
            .Where(r => r.NodeKind == RequirementNodeKind.Atomic && !string.IsNullOrWhiteSpace(r.Id))
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        if (opts.IncludeAtomic)
        {
            foreach (var atomic in orderedAtomics)
            {
                var isProhibit = IsProhibitRequirement(atomic, behaviorById);
                AddNode(new TraceGraphNode
                {
                    Id = atomic.Id,
                    Kind = isProhibit ? TraceGraphNodeKinds.Prohibit : TraceGraphNodeKinds.Atomic,
                    Label = FormatIdTitleLabel(atomic.Id, atomic.Title),
                    FullTitle = string.IsNullOrWhiteSpace(atomic.Title) ? atomic.Id : atomic.Title,
                    Description = atomic.Summary ?? string.Empty,
                    SubKind = atomic.EarsPattern.ToString(),
                    TargetRoute = "/"
                });
            }
        }

        // Derive edges: Composite -> Composite / Atomic / Prohibit
        foreach (var req in document.Requirements
            .Where(r => !string.IsNullOrWhiteSpace(r.Id) && !string.IsNullOrWhiteSpace(r.ParentRequirementId))
            .OrderBy(r => r.ParentRequirementId, StringComparer.Ordinal)
            .ThenBy(r => r.Id, StringComparer.Ordinal))
        {
            AddEdge(TraceGraphEdgeRelations.Derive, req.ParentRequirementId!, req.Id);
        }

        // 4. Glossary nodes & UsesTerm edges (excluding System and Actor)
        if (opts.IncludeGlossary)
        {
            var pendingUsesTermEdges = new List<(string SourceId, string TermId)>();
            var referencedTermIds = new HashSet<string>(StringComparer.Ordinal);

            if (opts.IncludeAtomic)
            {
                foreach (var atomic in orderedAtomics)
                {
                    if (!addedNodeIds.Contains(atomic.Id))
                    {
                        continue;
                    }

                    var eligibleTerms = new HashSet<string>(StringComparer.Ordinal);
                    CollectEligibleTerms(atomic, glossaryById, eligibleTerms);

                    foreach (var termId in eligibleTerms.OrderBy(id => id, StringComparer.Ordinal))
                    {
                        referencedTermIds.Add(termId);
                        pendingUsesTermEdges.Add((atomic.Id, termId));
                    }
                }
            }
            else
            {
                // When Atomic nodes are hidden, bridge Composite -> Glossary so Glossary nodes stay connected
                foreach (var comp in orderedComposites)
                {
                    if (!addedNodeIds.Contains(comp.Id))
                    {
                        continue;
                    }

                    var eligibleTerms = new HashSet<string>(StringComparer.Ordinal);
                    CollectEligibleTerms(comp, glossaryById, eligibleTerms);
                    foreach (var descendant in ResolveDescendantRequirements(comp.Id, childrenByParentId))
                    {
                        CollectEligibleTerms(descendant, glossaryById, eligibleTerms);
                    }

                    foreach (var termId in eligibleTerms.OrderBy(id => id, StringComparer.Ordinal))
                    {
                        referencedTermIds.Add(termId);
                        pendingUsesTermEdges.Add((comp.Id, termId));
                    }
                }
            }

            foreach (var term in document.Glossary
                .Where(t => !string.IsNullOrWhiteSpace(t.Id)
                            && IsGraphEligibleConceptType(t.ConceptType)
                            && (opts.IncludeUnreferencedGlossary || referencedTermIds.Contains(t.Id)))
                .OrderBy(t => t.Id, StringComparer.Ordinal))
            {
                var displayName = term.GetDisplayName();
                AddNode(new TraceGraphNode
                {
                    Id = term.Id,
                    Kind = TraceGraphNodeKinds.Glossary,
                    Label = Truncate(displayName, 20),
                    FullTitle = displayName,
                    Description = term.Description ?? string.Empty,
                    SubKind = term.ConceptType.ToString(),
                    TargetRoute = "/glossary"
                });
            }

            foreach (var (sourceId, termId) in pendingUsesTermEdges)
            {
                AddEdge(TraceGraphEdgeRelations.UsesTerm, sourceId, termId);
            }
        }

        // 5. AchievementCriterion (AC) nodes & Verify edges
        var orderedAcs = document.AchievementCriteria
            .Where(ac => !string.IsNullOrWhiteSpace(ac.Id))
            .OrderBy(ac => ac.Id, StringComparer.Ordinal)
            .ToList();

        var hasAcs = orderedAcs.Count > 0;
        Dictionary<string, AcTraceabilityResult>? acAnalysis = null;

        if (hasAcs)
        {
            acAnalysis = AcTraceabilityAnalyzer.AnalyzeAll(document);

            foreach (var ac in orderedAcs)
            {
                AddNode(new TraceGraphNode
                {
                    Id = ac.Id,
                    Kind = TraceGraphNodeKinds.Ac,
                    Label = FormatIdTitleLabel(ac.Id, ac.Title),
                    FullTitle = string.IsNullOrWhiteSpace(ac.Title) ? ac.Id : ac.Title,
                    Description = ac.Description ?? string.Empty,
                    SubKind = ac.ViewpointTags.Count > 0 ? string.Join(" / ", ac.ViewpointTags) : null,
                    TargetRoute = "/"
                });

                var linkedComposites = ac.LinkedCompositeIds
                    .Where(id => !string.IsNullOrWhiteSpace(id) && compositeIdSet.Contains(id))
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal);

                foreach (var compId in linkedComposites)
                {
                    AddEdge(TraceGraphEdgeRelations.Verify, compId, ac.Id);
                }
            }
        }

        // 6. Verification layer: Journey & TestSummary nodes and Test edges
        if (opts.IncludeVerification)
        {
            var orderedJourneys = document.Journeys
                .Where(j => !string.IsNullOrWhiteSpace(j.Id))
                .OrderBy(j => j.Id, StringComparer.Ordinal)
                .ToList();

            foreach (var journey in orderedJourneys)
            {
                AddNode(new TraceGraphNode
                {
                    Id = journey.Id,
                    Kind = TraceGraphNodeKinds.Journey,
                    Label = FormatIdTitleLabel(journey.Id, journey.Title),
                    FullTitle = string.IsNullOrWhiteSpace(journey.Title) ? journey.Id : journey.Title,
                    Description = journey.Description ?? string.Empty,
                    SubKind = journey.Steps.Count > 0
                        ? $"{journey.Steps.Count} {(journey.Steps.Count == 1 ? "step" : "steps")}"
                        : null,
                    TargetRoute = "/journey"
                });
            }

            TestSpecificationDocument? testSpec = null;
            if (document.Requirements.Count > 0)
            {
                testSpec = TestSpecificationGenerator.Generate(document);
            }

            if (hasAcs)
            {
                foreach (var ac in orderedAcs)
                {
                    // AC -> Journey
                    var linkedJourneys = ac.LinkedJourneyIds
                        .Where(id => !string.IsNullOrWhiteSpace(id))
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(id => id, StringComparer.Ordinal);

                    foreach (var journeyId in linkedJourneys)
                    {
                        AddEdge(TraceGraphEdgeRelations.Test, ac.Id, journeyId);
                    }

                    // AC -> TestSummary
                    var unitCaseCount = 0;
                    if (testSpec is not null
                        && acAnalysis is not null
                        && acAnalysis.TryGetValue(ac.Id, out var traceResult)
                        && traceResult.ResolvedAtomicIds.Count > 0)
                    {
                        var atomicSet = traceResult.ResolvedAtomicIds.ToHashSet(StringComparer.Ordinal);
                        unitCaseCount = testSpec.AllTestCases.Count(tc =>
                            tc.TestLevel == TestLevel.Unit && atomicSet.Contains(tc.SourceRef));
                    }

                    var hasManualNote = !string.IsNullOrWhiteSpace(ac.ManualVerificationNote);
                    if (unitCaseCount > 0 || hasManualNote)
                    {
                        var testNodeId = $"TEST-{ac.Id}";
                        var testCountLabel = unitCaseCount == 1 ? "1 Test" : $"{unitCaseCount} Tests";
                        var testLabel = (unitCaseCount > 0, hasManualNote) switch
                        {
                            (true, true) => $"{testCountLabel} + Manual",
                            (true, false) => testCountLabel,
                            (false, true) => "Manual Check",
                            _ => "0 Tests"
                        };

                        var fullTitle = unitCaseCount > 0
                            ? $"{ac.Id} Derived Test Summary ({unitCaseCount})"
                            : $"{ac.Id} Manual Verification";

                        var descParts = new List<string>();
                        if (unitCaseCount > 0)
                        {
                            descParts.Add($"Auto-derived {unitCaseCount} unit test {(unitCaseCount == 1 ? "case" : "cases")}");
                        }
                        if (hasManualNote)
                        {
                            descParts.Add($"Manual verification: {ac.ManualVerificationNote!.Trim()}");
                        }

                        AddNode(new TraceGraphNode
                        {
                            Id = testNodeId,
                            Kind = TraceGraphNodeKinds.TestSummary,
                            Label = testLabel,
                            FullTitle = fullTitle,
                            Description = string.Join(" / ", descParts),
                            SubKind = (unitCaseCount > 0, hasManualNote) switch
                            {
                                (true, true) => "Auto+Manual",
                                (true, false) => "Unit",
                                _ => "Manual"
                            },
                            TargetRoute = "/tests"
                        });

                        AddEdge(TraceGraphEdgeRelations.Test, ac.Id, testNodeId);
                    }
                }
            }
            else
            {
                // V2.0 compatibility fallback (0 ACs): connect Composite -> TestSummary / Journey directly
                foreach (var comp in orderedComposites)
                {
                    if (testSpec is null)
                    {
                        continue;
                    }

                    var descendantAtomicIds = ResolveDescendantRequirements(comp.Id, childrenByParentId)
                        .Where(r => r.NodeKind == RequirementNodeKind.Atomic)
                        .Select(r => r.Id)
                        .ToHashSet(StringComparer.Ordinal);

                    var unitCaseCount = testSpec.AllTestCases.Count(tc =>
                        tc.TestLevel == TestLevel.Unit && descendantAtomicIds.Contains(tc.SourceRef));

                    if (unitCaseCount > 0)
                    {
                        var testNodeId = $"TEST-{comp.Id}";
                        var testCountLabel = unitCaseCount == 1 ? "1 Test" : $"{unitCaseCount} Tests";
                        AddNode(new TraceGraphNode
                        {
                            Id = testNodeId,
                            Kind = TraceGraphNodeKinds.TestSummary,
                            Label = testCountLabel,
                            FullTitle = $"{comp.Id} Derived Test Summary ({unitCaseCount})",
                            Description = $"Auto-derived {unitCaseCount} unit test {(unitCaseCount == 1 ? "case" : "cases")} from {comp.Title}",
                            SubKind = "Unit",
                            TargetRoute = "/tests"
                        });

                        AddEdge(TraceGraphEdgeRelations.Test, comp.Id, testNodeId);
                    }
                }

                foreach (var journey in orderedJourneys)
                {
                    var linkedCompositeIds = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var step in journey.Steps)
                    {
                        if (string.IsNullOrWhiteSpace(step.RequirementRef))
                        {
                            continue;
                        }

                        var ancestorCompositeId = FindNearestCompositeAncestor(step.RequirementRef, requirementsById);
                        if (ancestorCompositeId is not null)
                        {
                            linkedCompositeIds.Add(ancestorCompositeId);
                        }
                    }

                    foreach (var compId in linkedCompositeIds.OrderBy(id => id, StringComparer.Ordinal))
                    {
                        AddEdge(TraceGraphEdgeRelations.Test, compId, journey.Id);
                    }
                }
            }
        }

        // 7. LateralImpact edges: AC <-> AC (deduplicated, ascending ID order)
        if (opts.IncludeLateralImpact && hasAcs && acAnalysis is not null)
        {
            foreach (var ac in orderedAcs)
            {
                if (!acAnalysis.TryGetValue(ac.Id, out var result))
                {
                    continue;
                }

                foreach (var link in result.LateralImpactAcLinks)
                {
                    // Emit once per unordered AC pair in ascending ID order
                    if (string.Compare(ac.Id, link.TargetAcId, StringComparison.Ordinal) >= 0)
                    {
                        continue;
                    }

                    var sharedNames = link.SharedTerms
                        .Where(t => IsGraphEligibleConceptType(t.ConceptType))
                        .Select(t => t.DisplayName)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.Ordinal)
                        .ToList();

                    if (sharedNames.Count == 0)
                    {
                        continue;
                    }

                    AddEdge(
                        TraceGraphEdgeRelations.LateralImpact,
                        ac.Id,
                        link.TargetAcId,
                        label: string.Join(", ", sharedNames),
                        sharedTermNames: sharedNames,
                        explicitId: $"edge:{TraceGraphEdgeRelations.LateralImpact}:{ac.Id}<->{link.TargetAcId}");
                }
            }
        }

        return viewModel;
    }

    private static bool IsProhibitRequirement(
        CanonicalRequirementNode req,
        Dictionary<string, BehaviorDefinition> behaviorById)
    {
        if (req.Behavior is null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(req.Behavior.BehaviorDefRef)
            && behaviorById.TryGetValue(req.Behavior.BehaviorDefRef, out var def))
        {
            return def.Effect == SemanticEffect.Prohibit;
        }

        return !string.IsNullOrWhiteSpace(req.Behavior.ProhibitedBehaviorDefRef);
    }

    private static void CollectEligibleTerms(
        CanonicalRequirementNode req,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById,
        HashSet<string> result)
    {
        AddIfEligibleTerm(req.TriggerEventRef, glossaryById, result);

        foreach (var pre in req.Preconditions)
        {
            AddIfEligibleTerm(pre.StateTermRef, glossaryById, result);
        }

        if (req.Behavior is not null)
        {
            AddIfEligibleTerm(req.Behavior.TargetTermRef, glossaryById, result);
        }
    }

    private static void AddIfEligibleTerm(
        string? termId,
        Dictionary<string, ApprovedGlossaryTerm> glossaryById,
        HashSet<string> result)
    {
        if (!string.IsNullOrWhiteSpace(termId)
            && glossaryById.TryGetValue(termId, out var term)
            && IsGraphEligibleConceptType(term.ConceptType))
        {
            result.Add(termId);
        }
    }

    private static List<CanonicalRequirementNode> ResolveDescendantRequirements(
        string parentId,
        Dictionary<string, List<CanonicalRequirementNode>> childrenByParentId)
    {
        var result = new List<CanonicalRequirementNode>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { parentId };
        var queue = new Queue<string>();
        queue.Enqueue(parentId);

        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            if (!childrenByParentId.TryGetValue(currentId, out var children))
            {
                continue;
            }

            foreach (var child in children)
            {
                if (string.IsNullOrWhiteSpace(child.Id) || !visited.Add(child.Id))
                {
                    continue;
                }

                result.Add(child);
                queue.Enqueue(child.Id);
            }
        }

        return result;
    }

    private static string? FindNearestCompositeAncestor(
        string requirementId,
        Dictionary<string, CanonicalRequirementNode> requirementsById)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var currentId = requirementId;

        while (!string.IsNullOrWhiteSpace(currentId)
               && visited.Add(currentId)
               && requirementsById.TryGetValue(currentId, out var node))
        {
            if (node.NodeKind == RequirementNodeKind.Composite)
            {
                return node.Id;
            }

            currentId = node.ParentRequirementId ?? string.Empty;
        }

        return null;
    }

    private static string FormatIdTitleLabel(string id, string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return id;
        }

        return $"{id}\n{Truncate(title.Trim(), DefaultLabelMaxLength)}";
    }

    private static string Truncate(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
        {
            return text;
        }

        return string.Concat(text.AsSpan(0, maxLength - 1), "…");
    }
}
