using System.Text.Json.Serialization;

namespace ReqPipeline.Core.Diff;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DiffChangeKind
{
    Unchanged,
    Added,
    Modified,
    Deleted
}

public sealed record FieldChange(
    string FieldName,
    string? Before,
    string? After);

public sealed record EntityDiff(
    string EntityType,          // "Glossary", "BehaviorDef", "Rationale", "CompositeReq", "AtomicReq", "AC", "Transition", "Journey"
    string EntityId,
    string DisplayLabel,
    DiffChangeKind Kind,
    IReadOnlyList<FieldChange> Changes);

public sealed record LateralImpactEntry(
    string AcId,
    IReadOnlyList<string> SharedStateVariables,
    IReadOnlyList<string> TriggeringEntityIds);

public sealed record OrphanReferenceWarning(
    string ReferencingEntityType,
    string ReferencingEntityId,
    string DeletedEntityType,
    string DeletedEntityId,
    string FieldName);

public sealed record ChangeImpactResult(
    IReadOnlyList<string> DirectlyImpactedAcIds,
    IReadOnlyList<LateralImpactEntry> LaterallyImpactedAcs,
    IReadOnlyList<string> ImpactedJourneyIds,
    string DotNetTestFilterCommand)
{
    public IReadOnlyList<OrphanReferenceWarning> OrphanReferences { get; init; } = [];
    public string TagList { get; init; } = string.Empty;
}

public sealed record SpecDiffResult(
    string BaselineLabel,
    string CurrentLabel,
    IReadOnlyList<EntityDiff> Entities,
    ChangeImpactResult Impact)
{
    [JsonIgnore]
    public bool HasChanges => Entities.Any(e => e.Kind != DiffChangeKind.Unchanged);
}
