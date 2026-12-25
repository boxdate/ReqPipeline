using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Onboarding;

namespace ReqPipeline.UnitTests;

public class OnboardingProgressEvaluatorTests
{
    private static KnowledgeGraphDocument CreateDocumentWithGlossary()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Onboarding Test");
        doc.Glossary.AddRange([
            new ApprovedGlossaryTerm
            {
                Id = "TERM-SYS-001",
                CanonicalName = "SampleApp",
                DisplayName = "Sample App",
                ConceptType = ConceptType.System
            },
            new ApprovedGlossaryTerm
            {
                Id = "TERM-EVT-001",
                CanonicalName = "AppOpened",
                DisplayName = "App Opened",
                ConceptType = ConceptType.Event
            },
            new ApprovedGlossaryTerm
            {
                Id = "TERM-LC-001",
                CanonicalName = "DisplayState",
                DisplayName = "Display State",
                ConceptType = ConceptType.LifecycleState,
                LogicalType = new LogicalTypeDefinition
                {
                    Kind = LogicalTypeKind.Enum,
                    AllowedValues = ["Unknown", "Resolved"]
                }
            }
        ]);
        return doc;
    }

    private static void AddFirstVerticalSliceRequirements(KnowledgeGraphDocument doc)
    {
        doc.Requirements.AddRange([
            new CanonicalRequirementNode
            {
                Id = "REQ-001",
                Title = "Display schedule",
                NodeKind = RequirementNodeKind.Composite,
                SubjectSystemRef = "TERM-SYS-001",
                TriggerEventRef = "TERM-EVT-001"
            },
            new CanonicalRequirementNode
            {
                Id = "REQ-001-1",
                Title = "Transition display state",
                NodeKind = RequirementNodeKind.Atomic,
                ParentRequirementId = "REQ-001",
                SubjectSystemRef = "TERM-SYS-001",
                TriggerEventRef = "TERM-EVT-001",
                Behavior = new BehaviorNode
                {
                    BehaviorDefRef = StandardBehaviorCatalog.TransitionId,
                    TargetTermRef = "TERM-LC-001",
                    FromValue = "Unknown",
                    ToValue = "Resolved"
                }
            }
        ]);
    }

    [Fact]
    public void Evaluate_EmptyDocument_AllStepsIncompleteAndNextStepIs1()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Empty");

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.Equal(4, progress.Steps.Count);
        Assert.All(progress.Steps, step => Assert.False(step.IsCompleted));
        Assert.Equal(1, progress.NextStep);
        Assert.False(progress.IsAllCompleted);
        Assert.True(progress.ShouldAutoExpand);

        var step1 = progress.Steps[0];
        Assert.Equal(1, step1.StepNumber);
        Assert.Contains("System (0)", step1.MissingItems);
        Assert.Contains("Event (0)", step1.MissingItems);
        Assert.Contains("LifecycleState (0)", step1.MissingItems);
    }

    [Fact]
    public void Evaluate_GlossaryComplete_Step1DoneAndNextStepIs2()
    {
        var doc = CreateDocumentWithGlossary();

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.True(progress.Steps[0].IsCompleted);
        Assert.Empty(progress.Steps[0].MissingItems);
        Assert.False(progress.Steps[1].IsCompleted);
        Assert.Contains("Behaviors (0)", progress.Steps[1].MissingItems);
        Assert.Equal(2, progress.NextStep);
        Assert.False(progress.IsAllCompleted);
        Assert.True(progress.ShouldAutoExpand);
    }

    [Fact]
    public void Evaluate_BehaviorsReadyNoRequirements_Step2DoneAndNextStepIs3()
    {
        var doc = CreateDocumentWithGlossary();
        StandardBehaviorCatalog.MergeInto(doc);

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.True(progress.Steps[0].IsCompleted);
        Assert.True(progress.Steps[1].IsCompleted);
        Assert.False(progress.Steps[2].IsCompleted);
        Assert.Contains("CompositeReq (0)", progress.Steps[2].MissingItems);
        Assert.Contains("AtomicReq (0)", progress.Steps[2].MissingItems);
        Assert.DoesNotContain("Link AC", progress.Steps[2].MissingItems);
        Assert.Equal(3, progress.NextStep);
        Assert.True(progress.ShouldAutoExpand);
    }

    [Fact]
    public void Evaluate_NoAchievementCriteriaWithCompositeAndAtomic_Step3DoneAndNextStepIs4()
    {
        var doc = CreateDocumentWithGlossary();
        StandardBehaviorCatalog.MergeInto(doc);
        AddFirstVerticalSliceRequirements(doc);

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.All(progress.Steps, step => Assert.True(step.IsCompleted));
        Assert.Equal(4, progress.NextStep);
        Assert.True(progress.IsAllCompleted);
        Assert.False(progress.ShouldAutoExpand);
    }

    [Fact]
    public void Evaluate_WithAchievementCriteriaUnlinked_Step3IncompleteWithLinkAcMissing()
    {
        var doc = CreateDocumentWithGlossary();
        StandardBehaviorCatalog.MergeInto(doc);
        AddFirstVerticalSliceRequirements(doc);
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-001",
            RationaleId = "RAT-001",
            Title = "Verify schedule display",
            LinkedCompositeIds = []
        });

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.True(progress.Steps[0].IsCompleted);
        Assert.True(progress.Steps[1].IsCompleted);
        Assert.False(progress.Steps[2].IsCompleted);
        Assert.Contains("Link AC", progress.Steps[2].MissingItems);
        Assert.False(progress.Steps[3].IsCompleted);
        Assert.Equal(3, progress.NextStep);
        Assert.False(progress.IsAllCompleted);
        Assert.False(progress.ShouldAutoExpand);
    }

    [Fact]
    public void Evaluate_WithAchievementCriteriaLinkedToNonExistentComposite_Step3Incomplete()
    {
        var doc = CreateDocumentWithGlossary();
        StandardBehaviorCatalog.MergeInto(doc);
        AddFirstVerticalSliceRequirements(doc);
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-001",
            RationaleId = "RAT-001",
            Title = "Verify schedule display",
            LinkedCompositeIds = ["REQ-DOES-NOT-EXIST"]
        });

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.False(progress.Steps[2].IsCompleted);
        Assert.Contains("Link AC", progress.Steps[2].MissingItems);
        Assert.Equal(3, progress.NextStep);
    }

    [Fact]
    public void Evaluate_WithAchievementCriteriaLinkedToComposite_Step3DoneAndNextStepIs4()
    {
        var doc = CreateDocumentWithGlossary();
        StandardBehaviorCatalog.MergeInto(doc);
        AddFirstVerticalSliceRequirements(doc);
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-001",
            RationaleId = "RAT-001",
            Title = "Verify schedule display",
            LinkedCompositeIds = ["REQ-001"]
        });

        var progress = OnboardingProgressEvaluator.Evaluate(doc);

        Assert.All(progress.Steps, step => Assert.True(step.IsCompleted));
        Assert.Empty(progress.Steps[2].MissingItems);
        Assert.Equal(4, progress.NextStep);
        Assert.True(progress.IsAllCompleted);
        Assert.False(progress.ShouldAutoExpand);
    }
}
