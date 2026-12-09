using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Rendering;

/// <summary>
/// Language-aware dispatcher that renders an Atomic requirement node using
/// English (Mavin EARS) or Japanese EARS templates based on <see cref="KnowledgeGraphDocument.Language"/>.
/// </summary>
public static class RequirementRenderer
{
    public static string Render(KnowledgeGraphDocument document, CanonicalRequirementNode node)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(node);

        return Render(node, document.Glossary, document.Language, document.EscapeRecords, document.BehaviorCatalog);
    }

    public static string Render(
        CanonicalRequirementNode node,
        IReadOnlyList<ApprovedGlossaryTerm> glossary,
        string? language = KnowledgeGraphDocument.DefaultLanguage,
        IReadOnlyList<FreeTextEscapeRecord>? escapeRecords = null,
        IReadOnlyList<BehaviorDefinition>? behaviorCatalog = null)
    {
        return string.Equals(language?.Trim(), KnowledgeGraphDocument.JapaneseLanguage, StringComparison.OrdinalIgnoreCase)
            ? JapaneseRequirementRenderer.Render(node, glossary, escapeRecords, behaviorCatalog)
            : EnglishRequirementRenderer.Render(node, glossary, escapeRecords, behaviorCatalog);
    }

    public static string Render(
        CanonicalRequirementNode node,
        IReadOnlyDictionary<string, ApprovedGlossaryTerm> glossaryById,
        string? language = KnowledgeGraphDocument.DefaultLanguage,
        IReadOnlyList<FreeTextEscapeRecord>? escapeRecords = null,
        IReadOnlyDictionary<string, BehaviorDefinition>? behaviorCatalogById = null)
    {
        return string.Equals(language?.Trim(), KnowledgeGraphDocument.JapaneseLanguage, StringComparison.OrdinalIgnoreCase)
            ? JapaneseRequirementRenderer.Render(node, glossaryById, escapeRecords, behaviorCatalogById)
            : EnglishRequirementRenderer.Render(node, glossaryById, escapeRecords, behaviorCatalogById);
    }
}
