using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Onboarding;

public enum TemplateLanguage
{
    English,
    Japanese
}

public sealed record BehaviorTemplateHint(
    TemplateLanguage Language,
    string Placeholder,
    string Message);

public static class BehaviorTemplateHintAnalyzer
{
    public const string TargetPlaceholder = "{target}";
    public const string FromPlaceholder = "{from}";
    public const string ToPlaceholder = "{to}";
    public const string ProhibitedActionPlaceholder = "{prohibitedAction}";

    public static IReadOnlyList<BehaviorTemplateHint> Analyze(
        BehaviorDefinition behavior,
        bool isJapaneseEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(behavior);

        var hints = new List<BehaviorTemplateHint>();

        AnalyzeTemplate(behavior, behavior.EnglishTemplate, TemplateLanguage.English, hints);

        if (isJapaneseEnabled)
        {
            AnalyzeTemplate(behavior, behavior.JapaneseTemplate, TemplateLanguage.Japanese, hints);
        }

        return hints;
    }

    private static void AnalyzeTemplate(
        BehaviorDefinition behavior,
        string? template,
        TemplateLanguage language,
        List<BehaviorTemplateHint> hints)
    {
        var text = template ?? string.Empty;
        var langLabel = language == TemplateLanguage.English ? "English" : "Japanese";

        if (!text.Contains(TargetPlaceholder, StringComparison.Ordinal))
        {
            hints.Add(new BehaviorTemplateHint(
                language,
                TargetPlaceholder,
                $"{langLabel} template is missing {TargetPlaceholder}."));
        }

        var hasFrom = text.Contains(FromPlaceholder, StringComparison.Ordinal);
        if (behavior.RequiresFromValue && !hasFrom)
        {
            hints.Add(new BehaviorTemplateHint(
                language,
                FromPlaceholder,
                $"{langLabel} template is missing {FromPlaceholder} while RequiresFromValue is enabled."));
        }
        else if (!behavior.RequiresFromValue && hasFrom)
        {
            hints.Add(new BehaviorTemplateHint(
                language,
                FromPlaceholder,
                $"{langLabel} template contains {FromPlaceholder} while RequiresFromValue is disabled."));
        }

        var hasTo = text.Contains(ToPlaceholder, StringComparison.Ordinal);
        if (behavior.RequiresToValue && !hasTo)
        {
            hints.Add(new BehaviorTemplateHint(
                language,
                ToPlaceholder,
                $"{langLabel} template is missing {ToPlaceholder} while RequiresToValue is enabled."));
        }
        else if (!behavior.RequiresToValue && hasTo)
        {
            hints.Add(new BehaviorTemplateHint(
                language,
                ToPlaceholder,
                $"{langLabel} template contains {ToPlaceholder} while RequiresToValue is disabled."));
        }

        if (behavior.Effect == SemanticEffect.Prohibit
            && !text.Contains(ProhibitedActionPlaceholder, StringComparison.Ordinal))
        {
            hints.Add(new BehaviorTemplateHint(
                language,
                ProhibitedActionPlaceholder,
                $"{langLabel} template is missing {ProhibitedActionPlaceholder} for a Prohibit behavior."));
        }
    }
}
