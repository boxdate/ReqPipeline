using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Onboarding;

public sealed record OnboardingStepStatus(
    int StepNumber,
    string Title,
    bool IsCompleted,
    IReadOnlyList<string> MissingItems);

public sealed record OnboardingProgress(
    IReadOnlyList<OnboardingStepStatus> Steps,
    int NextStep,
    bool IsAllCompleted,
    bool ShouldAutoExpand);

public static class OnboardingProgressEvaluator
{
    public static OnboardingProgress Evaluate(KnowledgeGraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var glossary = document.Glossary ?? [];
        var behaviors = document.BehaviorCatalog ?? [];
        var requirements = document.Requirements ?? [];
        var achievementCriteria = document.AchievementCriteria ?? [];

        // Step 1: Prepare Glossary
        var systemCount = glossary.Count(t => t.ConceptType == ConceptType.System);
        var eventCount = glossary.Count(t => t.ConceptType == ConceptType.Event);
        var lifecycleStateCount = glossary.Count(t => t.ConceptType == ConceptType.LifecycleState);

        var step1Missing = new List<string>();
        if (systemCount == 0)
        {
            step1Missing.Add("System (0)");
        }
        if (eventCount == 0)
        {
            step1Missing.Add("Event (0)");
        }
        if (lifecycleStateCount == 0)
        {
            step1Missing.Add("LifecycleState (0)");
        }

        var step1 = new OnboardingStepStatus(
            StepNumber: 1,
            Title: "Prepare Glossary",
            IsCompleted: step1Missing.Count == 0,
            MissingItems: step1Missing);

        // Step 2: Set Up Behaviors
        var step2Missing = new List<string>();
        if (behaviors.Count == 0)
        {
            step2Missing.Add("Behaviors (0)");
        }

        var step2 = new OnboardingStepStatus(
            StepNumber: 2,
            Title: "Set Up Behaviors",
            IsCompleted: step2Missing.Count == 0,
            MissingItems: step2Missing);

        // Step 3: Write First Requirement
        var compositeReqs = requirements
            .Where(r => r.NodeKind == RequirementNodeKind.Composite)
            .ToList();
        var atomicCount = requirements.Count(r => r.NodeKind == RequirementNodeKind.Atomic);

        var step3Missing = new List<string>();
        if (compositeReqs.Count == 0)
        {
            step3Missing.Add("CompositeReq (0)");
        }
        if (atomicCount == 0)
        {
            step3Missing.Add("AtomicReq (0)");
        }

        if (achievementCriteria.Count >= 1)
        {
            var compositeIds = compositeReqs
                .Where(r => !string.IsNullOrWhiteSpace(r.Id))
                .Select(r => r.Id)
                .ToHashSet(StringComparer.Ordinal);

            var hasLinkedAc = achievementCriteria.Any(ac =>
                ac.LinkedCompositeIds is not null
                && ac.LinkedCompositeIds.Any(id =>
                    !string.IsNullOrWhiteSpace(id) && compositeIds.Contains(id)));

            if (!hasLinkedAc)
            {
                step3Missing.Add("Link AC");
            }
        }

        var step3 = new OnboardingStepStatus(
            StepNumber: 3,
            Title: "Write First Requirement",
            IsCompleted: step3Missing.Count == 0,
            MissingItems: step3Missing);

        // Step 4: Verify Graph & FSM
        var step4Completed = step1.IsCompleted && step2.IsCompleted && step3.IsCompleted;
        var step4Missing = step4Completed
            ? Array.Empty<string>()
            : new[] { "Complete Steps 1-3" };

        var step4 = new OnboardingStepStatus(
            StepNumber: 4,
            Title: "Verify Graph & FSM",
            IsCompleted: step4Completed,
            MissingItems: step4Missing);

        IReadOnlyList<OnboardingStepStatus> steps = [step1, step2, step3, step4];

        var nextStep = !step1.IsCompleted ? 1
            : !step2.IsCompleted ? 2
            : !step3.IsCompleted ? 3
            : 4;

        var isAllCompleted = step4Completed;
        var shouldAutoExpand = requirements.Count == 0;

        return new OnboardingProgress(steps, nextStep, isAllCompleted, shouldAutoExpand);
    }
}
