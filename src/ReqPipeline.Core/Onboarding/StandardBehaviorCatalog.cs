using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Onboarding;

public static class StandardBehaviorCatalog
{
    public const string TransitionId = "BEH-STD-TRANSITION";
    public const string EmitId = "BEH-STD-EMIT";
    public const string ManageId = "BEH-STD-MANAGE";
    public const string ProhibitId = "BEH-STD-PROHIBIT";

    public static List<BehaviorDefinition> CreateStandardBehaviors() =>
    [
        new BehaviorDefinition
        {
            BehaviorDefId = TransitionId,
            CanonicalLabel = "transitionState",
            JapaneseLabel = "状態を遷移させる",
            Description = "Transition a lifecycle state from one value to another.",
            Effect = SemanticEffect.MutateState,
            AllowedTargetTypes = [ConceptType.LifecycleState],
            RequiresFromValue = true,
            RequiresToValue = true,
            EnglishTemplate = "transition {target} from {from} to {to}",
            JapaneseTemplate = "{target}を{from}から{to}へ遷移させること"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = EmitId,
            CanonicalLabel = "display",
            JapaneseLabel = "表示・通知する",
            Description = "Display or emit a domain object or notification.",
            Effect = SemanticEffect.EmitAction,
            AllowedTargetTypes = [ConceptType.DomainObject],
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "display {target}",
            JapaneseTemplate = "{target}を表示すること"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = ManageId,
            CanonicalLabel = "update",
            JapaneseLabel = "情報を更新する",
            Description = "Create, update, or manage a domain object.",
            Effect = SemanticEffect.ManageEntity,
            AllowedTargetTypes = [ConceptType.DomainObject],
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "update {target}",
            JapaneseTemplate = "{target}を更新すること"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = ProhibitId,
            CanonicalLabel = "prohibit",
            JapaneseLabel = "操作を禁止する",
            Description = "Prohibit a specified action on a target state or domain object.",
            Effect = SemanticEffect.Prohibit,
            AllowedTargetTypes = [ConceptType.LifecycleState, ConceptType.StateVariable, ConceptType.DomainObject],
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "prohibit {prohibitedAction} on {target}",
            JapaneseTemplate = "{target}に対する{prohibitedAction}を禁止すること"
        }
    ];

    public static int MergeInto(KnowledgeGraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.BehaviorCatalog ??= [];
        return MergeInto(document.BehaviorCatalog);
    }

    public static int MergeInto(IList<BehaviorDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var existingIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in catalog)
        {
            if (!string.IsNullOrWhiteSpace(entry.BehaviorDefId))
            {
                existingIds.Add(entry.BehaviorDefId);
            }
        }

        var addedCount = 0;
        foreach (var preset in CreateStandardBehaviors())
        {
            if (existingIds.Add(preset.BehaviorDefId))
            {
                catalog.Add(preset);
                addedCount++;
            }
        }

        return addedCount;
    }
}
