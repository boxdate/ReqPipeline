using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Onboarding;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

public class StandardBehaviorCatalogTests
{
    [Fact]
    public void MergeInto_EmptyCatalog_AddsFourStandardBehaviorsWithZeroLintErrors()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Standard Verbs Test");

        var added = StandardBehaviorCatalog.MergeInto(doc);

        Assert.Equal(4, added);
        Assert.Equal(4, doc.BehaviorCatalog.Count);

        var transition = Assert.Single(doc.BehaviorCatalog, b => b.BehaviorDefId == StandardBehaviorCatalog.TransitionId);
        Assert.Equal(SemanticEffect.MutateState, transition.Effect);
        Assert.Equal("transitionState", transition.CanonicalLabel);
        Assert.Equal("状態を遷移させる", transition.JapaneseLabel);
        Assert.Equal([ConceptType.LifecycleState], transition.AllowedTargetTypes);
        Assert.True(transition.RequiresFromValue);
        Assert.True(transition.RequiresToValue);
        Assert.Equal("transition {target} from {from} to {to}", transition.EnglishTemplate);
        Assert.Equal("{target}を{from}から{to}へ遷移させること", transition.JapaneseTemplate);

        var emit = Assert.Single(doc.BehaviorCatalog, b => b.BehaviorDefId == StandardBehaviorCatalog.EmitId);
        Assert.Equal(SemanticEffect.EmitAction, emit.Effect);
        Assert.Equal("display", emit.CanonicalLabel);
        Assert.Equal("表示・通知する", emit.JapaneseLabel);
        Assert.Equal([ConceptType.DomainObject], emit.AllowedTargetTypes);
        Assert.False(emit.RequiresFromValue);
        Assert.False(emit.RequiresToValue);
        Assert.Equal("display {target}", emit.EnglishTemplate);
        Assert.Equal("{target}を表示すること", emit.JapaneseTemplate);

        var manage = Assert.Single(doc.BehaviorCatalog, b => b.BehaviorDefId == StandardBehaviorCatalog.ManageId);
        Assert.Equal(SemanticEffect.ManageEntity, manage.Effect);
        Assert.Equal("update", manage.CanonicalLabel);
        Assert.Equal("情報を更新する", manage.JapaneseLabel);
        Assert.Equal([ConceptType.DomainObject], manage.AllowedTargetTypes);
        Assert.False(manage.RequiresFromValue);
        Assert.False(manage.RequiresToValue);
        Assert.Equal("update {target}", manage.EnglishTemplate);
        Assert.Equal("{target}を更新すること", manage.JapaneseTemplate);

        var prohibit = Assert.Single(doc.BehaviorCatalog, b => b.BehaviorDefId == StandardBehaviorCatalog.ProhibitId);
        Assert.Equal(SemanticEffect.Prohibit, prohibit.Effect);
        Assert.Equal("prohibit", prohibit.CanonicalLabel);
        Assert.Equal("操作を禁止する", prohibit.JapaneseLabel);
        Assert.Equal(
            [ConceptType.LifecycleState, ConceptType.StateVariable, ConceptType.DomainObject],
            prohibit.AllowedTargetTypes);
        Assert.False(prohibit.RequiresFromValue);
        Assert.False(prohibit.RequiresToValue);
        Assert.Equal("prohibit {prohibitedAction} on {target}", prohibit.EnglishTemplate);
        Assert.Equal("{target}に対する{prohibitedAction}を禁止すること", prohibit.JapaneseTemplate);

        var diagnostics = GraphLinter.Lint(doc);
        Assert.DoesNotContain(diagnostics, d => d.Severity == LintSeverity.Error);

        // Every standard behavior should also have zero template hints
        foreach (var behavior in doc.BehaviorCatalog)
        {
            Assert.Empty(BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true));
        }
    }

    [Fact]
    public void MergeInto_CalledTwice_IsIdempotent()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Idempotent Test");

        var firstAdded = StandardBehaviorCatalog.MergeInto(doc);
        var secondAdded = StandardBehaviorCatalog.MergeInto(doc);

        Assert.Equal(4, firstAdded);
        Assert.Equal(0, secondAdded);
        Assert.Equal(4, doc.BehaviorCatalog.Count);
    }

    [Fact]
    public void MergeInto_ExistingUserEditedTransitionBehavior_DoesNotOverwriteUserEdits()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Preserve User Edits");
        var customTransition = new BehaviorDefinition
        {
            BehaviorDefId = StandardBehaviorCatalog.TransitionId,
            CanonicalLabel = "customMove",
            JapaneseLabel = "カスタム遷移",
            Description = "User customized transition behavior.",
            Effect = SemanticEffect.MutateState,
            AllowedTargetTypes = [ConceptType.LifecycleState],
            RequiresFromValue = true,
            RequiresToValue = true,
            EnglishTemplate = "move {target} from {from} into {to}",
            JapaneseTemplate = "{target}を{from}から{to}へ独自遷移すること"
        };
        doc.BehaviorCatalog.Add(customTransition);

        var added = StandardBehaviorCatalog.MergeInto(doc);

        Assert.Equal(3, added);
        Assert.Equal(4, doc.BehaviorCatalog.Count);

        var preserved = Assert.Single(doc.BehaviorCatalog, b => b.BehaviorDefId == StandardBehaviorCatalog.TransitionId);
        Assert.Same(customTransition, preserved);
        Assert.Equal("customMove", preserved.CanonicalLabel);
        Assert.Equal("カスタム遷移", preserved.JapaneseLabel);
        Assert.Equal("move {target} from {from} into {to}", preserved.EnglishTemplate);
        Assert.Equal("{target}を{from}から{to}へ独自遷移すること", preserved.JapaneseTemplate);
    }
}
