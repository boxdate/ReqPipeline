using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Onboarding;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

public class V24StarterSampleTests
{
    private static string GetStarterSamplePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", "garbage-guide-starter.v2.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate samples/garbage-guide-starter.v2.json from test output directory.");
    }

    private static KnowledgeGraphDocument LoadStarterDocument()
    {
        var json = File.ReadAllText(GetStarterSamplePath());
        return KnowledgeGraphDocument.FromJson(json);
    }

    [Fact]
    public void StarterJson_DeserializesWithExpectedSchemaAndCoreEntities()
    {
        var doc = LoadStarterDocument();

        Assert.Equal("2.2", doc.SchemaVersion);
        Assert.Equal("ja", doc.Language);
        Assert.True(doc.IsJapanese);
        Assert.Empty(doc.BehaviorCatalog);
        Assert.Empty(doc.Requirements);

        Assert.Contains(doc.Rationales, r => r.Id == "RAT-001");
        Assert.Contains(doc.Glossary, t => t.ConceptType == ConceptType.System && t.CanonicalName == "GarbageGuideApp");
        Assert.Contains(doc.Glossary, t => t.ConceptType == ConceptType.Event && t.CanonicalName == "AppOpened");

        var displayState = Assert.Single(doc.Glossary, t => t.CanonicalName == "CollectionDisplayState");
        Assert.Equal(ConceptType.LifecycleState, displayState.ConceptType);
        Assert.Equal(LogicalTypeKind.Enum, displayState.LogicalType.Kind);
        Assert.Equal("Unknown", displayState.LogicalType.AllowedValues[0]);

        var municipalityState = Assert.Single(doc.Glossary, t => t.CanonicalName == "MunicipalitySelectionState");
        Assert.Equal(ConceptType.LifecycleState, municipalityState.ConceptType);
        Assert.Equal(LogicalTypeKind.Enum, municipalityState.LogicalType.Kind);
        Assert.Equal("Unconfirmed", municipalityState.LogicalType.AllowedValues[0]);

        var ruleState = Assert.Single(doc.Glossary, t => t.CanonicalName == "ScheduleRuleState");
        Assert.Equal(ConceptType.StateVariable, ruleState.ConceptType);
        Assert.Equal(LogicalTypeKind.Enum, ruleState.LogicalType.Kind);

        Assert.Contains(doc.AchievementCriteria, ac => ac.Id == "AC-001" && ac.RationaleId == "RAT-001");
        Assert.Contains(doc.AchievementCriteria, ac => ac.Id == "AC-002" && ac.RationaleId == "RAT-001");
        Assert.Contains(doc.Journeys, j => j.Id == "JRN-001" && j.InitialStates.ContainsKey(municipalityState.Id));
        Assert.Contains(doc.Journeys, j => j.Id == "JRN-002" && j.InitialStates.ContainsKey(municipalityState.Id));
    }

    [Fact]
    public void StarterJson_LintsWithZeroErrorsAndClassifiesWarningsAsSpecToDo()
    {
        var doc = LoadStarterDocument();

        var diagnostics = GraphLinter.Lint(doc);
        var classified = DiagnosticDisplayClassifier.Classify(diagnostics);

        Assert.Empty(classified.Errors);
        Assert.NotEmpty(classified.SpecToDo);
        Assert.Empty(classified.OtherWarnings);
    }

    [Fact]
    public void StarterJson_OnboardingProgress_Step1DoneAndNextStepIs2()
    {
        var doc = LoadStarterDocument();

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.True(progress.Steps[0].IsCompleted);
        Assert.False(progress.Steps[1].IsCompleted);
        Assert.False(progress.Steps[2].IsCompleted);
        Assert.False(progress.Steps[3].IsCompleted);
        Assert.Equal(2, progress.NextStep);
        Assert.False(progress.IsAllCompleted);
        Assert.True(progress.ShouldAutoExpand);
    }

    [Fact]
    public void StarterJson_FirstVerticalSliceEndToEnd_CompletesOnboardingFsmAndLateralImpact()
    {
        var doc = LoadStarterDocument();

        // Step 2: Load standard verbs
        var addedVerbs = StandardBehaviorCatalog.MergeInto(doc);
        Assert.Equal(4, addedVerbs);

        // Step 3: Author REQ-001 (Composite) + REQ-001-1 (Atomic) and link AC-001
        var systemId = doc.Glossary.First(t => t.CanonicalName == "GarbageGuideApp").Id;
        var eventId = doc.Glossary.First(t => t.CanonicalName == "AppOpened").Id;
        var displayStateId = doc.Glossary.First(t => t.CanonicalName == "CollectionDisplayState").Id;
        var municipalityStateId = doc.Glossary.First(t => t.CanonicalName == "MunicipalitySelectionState").Id;

        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-001",
            Title = "翌日ゴミ種別を表示する",
            NodeKind = RequirementNodeKind.Composite,
            RationaleRefs = ["RAT-001"],
            EarsPattern = EarsEntryPattern.EventDriven,
            SubjectSystemRef = systemId,
            TriggerEventRef = eventId
        });

        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-001-1",
            Title = "アプリ起動時に収集表示状態を種別確定表示へ遷移させる",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-001",
            RationaleRefs = ["RAT-001"],
            EarsPattern = EarsEntryPattern.EventDriven,
            SubjectSystemRef = systemId,
            TriggerEventRef = eventId,
            Preconditions =
            [
                new PreconditionClause
                {
                    StateTermRef = municipalityStateId,
                    Operator = ComparisonOperator.EQ,
                    ExpectedValues = ["Confirmed"]
                }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = StandardBehaviorCatalog.TransitionId,
                TargetTermRef = displayStateId,
                FromValue = "Unknown",
                ToValue = "Resolved",
                Timing = TimingKind.IMMEDIATE
            }
        });

        var ac1 = doc.AchievementCriteria.First(ac => ac.Id == "AC-001");
        ac1.LinkedCompositeIds.Add("REQ-001");

        // Verify GraphLinter has 0 errors
        var diagnostics = GraphLinter.Lint(doc);
        Assert.DoesNotContain(diagnostics, d => d.Severity == LintSeverity.Error);

        // Verify OnboardingProgressEvaluator reports all 4 steps complete
        var progress = OnboardingProgressEvaluator.Evaluate(doc);
        Assert.True(progress.IsAllCompleted);
        Assert.Equal(4, progress.NextStep);
        Assert.False(progress.ShouldAutoExpand);

        // Verify FsmReadinessEvaluator reports Ready with >= 1 transition
        var fsmReadiness = FsmReadinessEvaluator.Evaluate(doc);
        Assert.True(fsmReadiness.IsReady);
        Assert.True(fsmReadiness.TotalTransitionCount >= 1);

        // Verify KnowledgeGraphViewModelBuilder + AcTraceabilityAnalyzer detect Lateral Pairs >= 1
        var graph = KnowledgeGraphViewModelBuilder.Build(doc);
        var lateralPairCount = graph.Edges.Count(e => e.Relation == TraceGraphEdgeRelations.LateralImpact);
        Assert.True(lateralPairCount >= 1);

        var ac1Trace = AcTraceabilityAnalyzer.Analyze(doc, "AC-001");
        Assert.Contains(ac1Trace.LateralImpactAcLinks, link => link.TargetAcId == "AC-002");
    }
}
