using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Onboarding;

namespace ReqPipeline.UnitTests;

public class FsmReadinessEvaluatorTests
{
    private static ApprovedGlossaryTerm CreateLifecycleStateTerm() => new()
    {
        Id = "TERM-LC-001",
        CanonicalName = "DoorState",
        DisplayName = "Door State",
        ConceptType = ConceptType.LifecycleState,
        LogicalType = new LogicalTypeDefinition
        {
            Kind = LogicalTypeKind.Enum,
            AllowedValues = ["Locked", "Unlocked"]
        }
    };

    [Fact]
    public void Evaluate_OnlyStateVariableDefined_Condition1NotSatisfiedAndNotReady()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("StateVariable Only");
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SV-001",
            CanonicalName = "ScheduleRuleState",
            DisplayName = "Schedule Rule State",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["Regular", "HolidayShift"]
            }
        });
        StandardBehaviorCatalog.MergeInto(doc);

        var report = FsmReadinessEvaluator.Evaluate(doc);

        Assert.False(report.IsReady);
        Assert.Equal(0, report.LifecycleStateCount);
        Assert.Equal(0, report.TotalTransitionCount);
        Assert.Equal(3, report.Checks.Count);
        Assert.False(report.Checks[0].IsSatisfied);
        Assert.Contains("StateVariable is not used for FSM diagrams.", report.Checks[0].Detail);
        Assert.True(report.Checks[1].IsSatisfied);
        Assert.False(report.Checks[2].IsSatisfied);
    }

    [Fact]
    public void Evaluate_LifecycleStateWithoutMutateStateBehavior_Condition2NotSatisfied()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("No MutateState");
        doc.Glossary.Add(CreateLifecycleStateTerm());
        doc.BehaviorCatalog.Add(new BehaviorDefinition
        {
            BehaviorDefId = "BEH-EMIT",
            CanonicalLabel = "display",
            Effect = SemanticEffect.EmitAction,
            AllowedTargetTypes = [ConceptType.DomainObject],
            EnglishTemplate = "display {target}"
        });

        var report = FsmReadinessEvaluator.Evaluate(doc);

        Assert.False(report.IsReady);
        Assert.Equal(1, report.LifecycleStateCount);
        Assert.Equal(0, report.MutateStateBehaviorCount);
        Assert.True(report.Checks[0].IsSatisfied);
        Assert.False(report.Checks[1].IsSatisfied);
        Assert.False(report.Checks[2].IsSatisfied);
    }

    [Fact]
    public void Evaluate_LifecycleStateAndMutateStateWithoutTransitionReq_Condition3NotSatisfied()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("No Transitions");
        doc.Glossary.Add(CreateLifecycleStateTerm());
        StandardBehaviorCatalog.MergeInto(doc);

        var report = FsmReadinessEvaluator.Evaluate(doc);

        Assert.False(report.IsReady);
        Assert.Equal(1, report.LifecycleStateCount);
        Assert.Equal(1, report.MutateStateBehaviorCount);
        Assert.Equal(0, report.TotalTransitionCount);
        Assert.True(report.Checks[0].IsSatisfied);
        Assert.True(report.Checks[1].IsSatisfied);
        Assert.False(report.Checks[2].IsSatisfied);
    }

    [Fact]
    public void Evaluate_AllThreeConditionsSatisfied_IsReadyWithTransitionCount()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("FSM Ready");
        doc.Glossary.Add(CreateLifecycleStateTerm());
        StandardBehaviorCatalog.MergeInto(doc);
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-001-1",
            Title = "Unlock door",
            NodeKind = RequirementNodeKind.Atomic,
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = StandardBehaviorCatalog.TransitionId,
                TargetTermRef = "TERM-LC-001",
                FromValue = "Locked",
                ToValue = "Unlocked"
            }
        });

        var report = FsmReadinessEvaluator.Evaluate(doc);

        Assert.True(report.IsReady);
        Assert.Equal(1, report.LifecycleStateCount);
        Assert.Equal(1, report.MutateStateBehaviorCount);
        Assert.Equal(1, report.TotalTransitionCount);
        Assert.All(report.Checks, check => Assert.True(check.IsSatisfied));
    }
}
