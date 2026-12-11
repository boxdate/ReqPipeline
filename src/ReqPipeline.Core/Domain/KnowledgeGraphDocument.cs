using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReqPipeline.Core.Domain;

public sealed class KnowledgeGraphDocument
{
    public const string CurrentSchemaVersion = "2.2";
    public static readonly IReadOnlyList<string> SupportedSchemaVersions = ["2.0", "2.1", "2.2", "2.3"];

    public const string DefaultLanguage = "en";
    public const string JapaneseLanguage = "ja";

    public string SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string DocumentId { get; set; } = string.Empty;
    public string? DocumentVersion { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Template rendering language for EARS statements and generated test case text ("en" or "ja").
    /// </summary>
    public string Language { get; set; } = DefaultLanguage;

    [JsonIgnore]
    public bool IsJapanese => string.Equals(Language, JapaneseLanguage, StringComparison.OrdinalIgnoreCase);

    public List<RationaleNode> Rationales { get; set; } = [];
    public List<ApprovedGlossaryTerm> Glossary { get; set; } = [];
    public List<BehaviorDefinition> BehaviorCatalog { get; set; } = [];
    public List<CanonicalRequirementNode> Requirements { get; set; } = [];
    public List<FreeTextEscapeRecord> EscapeRecords { get; set; } = [];
    public List<UserJourney> Journeys { get; set; } = [];
    public List<AchievementCriterion> AchievementCriteria { get; set; } = [];

    public static bool IsSupportedSchemaVersion(string? schemaVersion) =>
        !string.IsNullOrWhiteSpace(schemaVersion)
        && SupportedSchemaVersions.Contains(schemaVersion, StringComparer.Ordinal);

    public static string NormalizeLanguage(string? language) =>
        string.Equals(language?.Trim(), JapaneseLanguage, StringComparison.OrdinalIgnoreCase)
            ? JapaneseLanguage
            : DefaultLanguage;

    public static KnowledgeGraphDocument CreateEmpty(
        string title,
        string description = "",
        bool includeDefaultCrudBehaviors = false,
        string language = DefaultLanguage) => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        DocumentId = $"DOC-NEW-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
        Title = title ?? string.Empty,
        Description = description ?? string.Empty,
        Language = NormalizeLanguage(language),
        Rationales = [],
        Glossary = [],
        BehaviorCatalog = includeDefaultCrudBehaviors ? CreateDefaultCrudBehaviors() : [],
        Requirements = [],
        EscapeRecords = [],
        Journeys = [],
        AchievementCriteria = []
    };

    public static List<BehaviorDefinition> CreateDefaultCrudBehaviors() =>
    [
        new BehaviorDefinition
        {
            BehaviorDefId = "BEH-CREATE",
            CanonicalLabel = "create",
            JapaneseLabel = "作成",
            Description = "Create a new instance of the specified domain object.",
            Effect = SemanticEffect.ManageEntity,
            AllowedTargetTypes = [ConceptType.DomainObject],
            RequiresFromValue = false,
            RequiresToValue = false,
            JapaneseTemplate = "{target}を作成すること",
            EnglishTemplate = "create {target}"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = "BEH-DELETE",
            CanonicalLabel = "delete",
            JapaneseLabel = "削除",
            Description = "Delete the specified domain object.",
            Effect = SemanticEffect.ManageEntity,
            AllowedTargetTypes = [ConceptType.DomainObject],
            RequiresFromValue = false,
            RequiresToValue = false,
            JapaneseTemplate = "{target}を削除すること",
            EnglishTemplate = "delete {target}"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = "BEH-SET",
            CanonicalLabel = "set",
            JapaneseLabel = "設定",
            Description = "Set the value of a state variable or lifecycle state.",
            Effect = SemanticEffect.MutateState,
            AllowedTargetTypes = [ConceptType.StateVariable, ConceptType.LifecycleState],
            RequiresFromValue = false,
            RequiresToValue = true,
            JapaneseTemplate = "{target}を{to}に設定すること",
            EnglishTemplate = "set {target} to {to}"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = "BEH-TRANSITION",
            CanonicalLabel = "transition",
            JapaneseLabel = "遷移",
            Description = "Transition a lifecycle state from a source value to a target value.",
            Effect = SemanticEffect.MutateState,
            AllowedTargetTypes = [ConceptType.LifecycleState],
            RequiresFromValue = true,
            RequiresToValue = true,
            JapaneseTemplate = "{target}を{from}から{to}へ遷移すること",
            EnglishTemplate = "transition {target} from {from} to {to}"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = "BEH-DISPLAY",
            CanonicalLabel = "display",
            JapaneseLabel = "表示",
            Description = "Display or output the specified domain object.",
            Effect = SemanticEffect.EmitAction,
            AllowedTargetTypes = [ConceptType.DomainObject],
            RequiresFromValue = false,
            RequiresToValue = false,
            JapaneseTemplate = "{target}を表示すること",
            EnglishTemplate = "display {target}"
        },
        new BehaviorDefinition
        {
            BehaviorDefId = "BEH-PROHIBIT",
            CanonicalLabel = "prohibit",
            JapaneseLabel = "禁止",
            Description = "Prohibit a specific behavior or any operation on the target.",
            Effect = SemanticEffect.Prohibit,
            AllowedTargetTypes = [ConceptType.DomainObject, ConceptType.LifecycleState, ConceptType.StateVariable],
            RequiresFromValue = false,
            RequiresToValue = false,
            JapaneseTemplate = "{target}の{prohibitedAction}を禁止すること",
            EnglishTemplate = "prohibit {prohibitedAction} on {target}"
        }
    ];

    public static JsonSerializerOptions CreateJsonSerializerOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ToJson() => JsonSerializer.Serialize(this, CreateJsonSerializerOptions());

    public static KnowledgeGraphDocument FromJson(string json)
    {
        string? rawLanguage = null;
        using (var parsed = JsonDocument.Parse(json))
        {
            if (parsed.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in parsed.RootElement.EnumerateObject())
                {
                    if (string.Equals(prop.Name, "language", StringComparison.OrdinalIgnoreCase)
                        && prop.Value.ValueKind == JsonValueKind.String)
                    {
                        rawLanguage = prop.Value.GetString();
                        break;
                    }
                }
            }
        }

        var doc = JsonSerializer.Deserialize<KnowledgeGraphDocument>(json, CreateJsonSerializerOptions())
            ?? throw new JsonException("Failed to deserialize KnowledgeGraphDocument.");

        if (!string.IsNullOrWhiteSpace(doc.SchemaVersion) && !IsSupportedSchemaVersion(doc.SchemaVersion))
        {
            throw new JsonException(
                $"Unsupported schemaVersion '{doc.SchemaVersion}'. Supported versions: {string.Join(", ", SupportedSchemaVersions)}.");
        }

        if (string.IsNullOrWhiteSpace(rawLanguage))
        {
            doc.Language = doc.SchemaVersion is "2.0" or "2.1"
                ? JapaneseLanguage
                : DefaultLanguage;
        }
        else
        {
            doc.Language = NormalizeLanguage(rawLanguage);
        }

        doc.Rationales ??= [];
        doc.Glossary ??= [];
        doc.BehaviorCatalog ??= [];
        doc.Requirements ??= [];
        doc.EscapeRecords ??= [];
        doc.Journeys ??= [];
        doc.AchievementCriteria ??= [];

        foreach (var ac in doc.AchievementCriteria)
        {
            ac.LinkedCompositeIds ??= [];
            ac.LinkedJourneyIds ??= [];
            ac.ViewpointTags ??= [];
        }

        return doc;
    }
}
