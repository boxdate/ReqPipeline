using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Onboarding;

namespace ReqPipeline.UnitTests;

public class BehaviorTemplateHintAnalyzerTests
{
    [Fact]
    public void Analyze_ConsistentTemplates_ReturnsNoHints()
    {
        var transition = new BehaviorDefinition
        {
            BehaviorDefId = "BEH-TEST-1",
            Effect = SemanticEffect.MutateState,
            RequiresFromValue = true,
            RequiresToValue = true,
            EnglishTemplate = "transition {target} from {from} to {to}",
            JapaneseTemplate = "{target}を{from}から{to}へ遷移させること"
        };

        var prohibit = new BehaviorDefinition
        {
            BehaviorDefId = "BEH-TEST-2",
            Effect = SemanticEffect.Prohibit,
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "prohibit {prohibitedAction} on {target}",
            JapaneseTemplate = "{target}に対する{prohibitedAction}を禁止すること"
        };

        Assert.Empty(BehaviorTemplateHintAnalyzer.Analyze(transition, isJapaneseEnabled: true));
        Assert.Empty(BehaviorTemplateHintAnalyzer.Analyze(prohibit, isJapaneseEnabled: true));
    }

    [Fact]
    public void Analyze_MissingTargetInBothLanguages_ReturnsHintsForEnAndJa()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.EmitAction,
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "display item",
            JapaneseTemplate = "項目を表示すること"
        };

        var hints = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);

        Assert.Equal(2, hints.Count);
        Assert.Contains(hints, h => h.Language == TemplateLanguage.English && h.Placeholder == "{target}");
        Assert.Contains(hints, h => h.Language == TemplateLanguage.Japanese && h.Placeholder == "{target}");
    }

    [Fact]
    public void Analyze_RequiresFromOn_MissingFromPlaceholder_ReturnsHintsForEnAndJa()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.MutateState,
            RequiresFromValue = true,
            RequiresToValue = true,
            EnglishTemplate = "transition {target} to {to}",
            JapaneseTemplate = "{target}を{to}へ遷移すること"
        };

        var hints = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);

        Assert.Equal(2, hints.Count);
        Assert.Contains(hints, h => h.Language == TemplateLanguage.English && h.Placeholder == "{from}");
        Assert.Contains(hints, h => h.Language == TemplateLanguage.Japanese && h.Placeholder == "{from}");
    }

    [Fact]
    public void Analyze_RequiresFromOff_ExtraFromPlaceholder_ReturnsHintsForEnAndJa()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.MutateState,
            RequiresFromValue = false,
            RequiresToValue = true,
            EnglishTemplate = "transition {target} from {from} to {to}",
            JapaneseTemplate = "{target}を{from}から{to}へ遷移すること"
        };

        var hints = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);

        Assert.Equal(2, hints.Count);
        Assert.Contains(hints, h => h.Language == TemplateLanguage.English && h.Placeholder == "{from}");
        Assert.Contains(hints, h => h.Language == TemplateLanguage.Japanese && h.Placeholder == "{from}");
    }

    [Fact]
    public void Analyze_RequiresToOn_MissingToPlaceholder_ReturnsHintsForEnAndJa()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.MutateState,
            RequiresFromValue = false,
            RequiresToValue = true,
            EnglishTemplate = "set {target}",
            JapaneseTemplate = "{target}を設定すること"
        };

        var hints = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);

        Assert.Equal(2, hints.Count);
        Assert.Contains(hints, h => h.Language == TemplateLanguage.English && h.Placeholder == "{to}");
        Assert.Contains(hints, h => h.Language == TemplateLanguage.Japanese && h.Placeholder == "{to}");
    }

    [Fact]
    public void Analyze_RequiresToOff_ExtraToPlaceholder_ReturnsHintsForEnAndJa()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.ManageEntity,
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "update {target} to {to}",
            JapaneseTemplate = "{target}を{to}へ更新すること"
        };

        var hints = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);

        Assert.Equal(2, hints.Count);
        Assert.Contains(hints, h => h.Language == TemplateLanguage.English && h.Placeholder == "{to}");
        Assert.Contains(hints, h => h.Language == TemplateLanguage.Japanese && h.Placeholder == "{to}");
    }

    [Fact]
    public void Analyze_ProhibitEffect_MissingProhibitedAction_ReturnsHintsForEnAndJa()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.Prohibit,
            RequiresFromValue = false,
            RequiresToValue = false,
            EnglishTemplate = "prohibit {target}",
            JapaneseTemplate = "{target}を禁止すること"
        };

        var hints = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);

        Assert.Equal(2, hints.Count);
        Assert.Contains(hints, h => h.Language == TemplateLanguage.English && h.Placeholder == "{prohibitedAction}");
        Assert.Contains(hints, h => h.Language == TemplateLanguage.Japanese && h.Placeholder == "{prohibitedAction}");
    }

    [Fact]
    public void Analyze_EnValidJaInvalid_DetectsOnlyJapaneseHintIndependently()
    {
        var behavior = new BehaviorDefinition
        {
            Effect = SemanticEffect.MutateState,
            RequiresFromValue = true,
            RequiresToValue = true,
            EnglishTemplate = "transition {target} from {from} to {to}",
            JapaneseTemplate = "{target}を{to}へ遷移すること"
        };

        var hintsWithJa = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: true);
        var singleHint = Assert.Single(hintsWithJa);
        Assert.Equal(TemplateLanguage.Japanese, singleHint.Language);
        Assert.Equal("{from}", singleHint.Placeholder);

        var hintsWithoutJa = BehaviorTemplateHintAnalyzer.Analyze(behavior, isJapaneseEnabled: false);
        Assert.Empty(hintsWithoutJa);
    }
}
