using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Analysis;

public sealed record FsmReadinessCheck(
    int Order,
    string Title,
    bool IsSatisfied,
    string Detail);

public sealed record FsmReadinessReport(
    bool IsReady,
    int LifecycleStateCount,
    int MutateStateBehaviorCount,
    int TotalTransitionCount,
    IReadOnlyList<FsmReadinessCheck> Checks);

public static class FsmReadinessEvaluator
{
    public static FsmReadinessReport Evaluate(KnowledgeGraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var fsmModels = FsmGraphBuilder.Build(document);
        var lifecycleStateCount = fsmModels.Count;
        var hasLifecycleState = lifecycleStateCount >= 1;

        var behaviors = document.BehaviorCatalog ?? [];
        var mutateStateBehaviorCount = behaviors.Count(b =>
            b.Effect == SemanticEffect.MutateState
            && b.AllowedTargetTypes is not null
            && b.AllowedTargetTypes.Contains(ConceptType.LifecycleState));
        var hasMutateStateBehavior = mutateStateBehaviorCount >= 1;

        var totalTransitionCount = fsmModels.Sum(m => m.Transitions.Count);
        var hasTransitions = totalTransitionCount >= 1;

        var check1 = new FsmReadinessCheck(
            Order: 1,
            Title: "Define at least one LifecycleState (Enum)",
            IsSatisfied: hasLifecycleState,
            Detail: hasLifecycleState
                ? $"{lifecycleStateCount} Enum LifecycleState term(s) defined."
                : "Add a LifecycleState term with LogicalType = Enum in Glossary. StateVariable is not used for FSM diagrams.");

        var check2 = new FsmReadinessCheck(
            Order: 2,
            Title: "Add a MutateState behavior targeting LifecycleState",
            IsSatisfied: hasMutateStateBehavior,
            Detail: hasMutateStateBehavior
                ? $"{mutateStateBehaviorCount} MutateState behavior(s) targeting LifecycleState defined."
                : "Add a MutateState behavior with LifecycleState in AllowedTargetTypes (or load standard verbs in Behaviors).");

        var check3 = new FsmReadinessCheck(
            Order: 3,
            Title: "Write at least one state-transition AtomicReq",
            IsSatisfied: hasTransitions,
            Detail: hasTransitions
                ? $"{totalTransitionCount} transition(s) ready to render."
                : "Create an Atomic requirement in Workbench that transitions a LifecycleState between Enum values.");

        var isReady = hasLifecycleState && hasMutateStateBehavior && hasTransitions;

        return new FsmReadinessReport(
            IsReady: isReady,
            LifecycleStateCount: lifecycleStateCount,
            MutateStateBehaviorCount: mutateStateBehaviorCount,
            TotalTransitionCount: totalTransitionCount,
            Checks: [check1, check2, check3]);
    }
}
