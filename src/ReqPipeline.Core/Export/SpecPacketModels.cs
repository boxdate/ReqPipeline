using System.Text.Json.Serialization;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.Core.Export;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SpecPacketMode
{
    Create,
    Delta
}

public sealed class SpecPacketOptions
{
    public SpecPacketMode Mode { get; init; } = SpecPacketMode.Create;

    /// <summary>
    /// Target AC IDs for Create Mode. If null or empty, exports all ACs in the document.
    /// In Delta Mode, target ACs are automatically derived from the diff impact result unless overridden.
    /// </summary>
    public IReadOnlyList<string>? TargetAcIds { get; init; }

    /// <summary>
    /// Maximum Cartesian product cells before falling back to the compact FSM slice table.
    /// </summary>
    public int MaxTruthTableCells { get; init; } = StateSpaceExpander.DefaultMaxCells;
}

public sealed record SpecPacketArtifact(
    SpecPacketMode Mode,
    string Markdown,
    string SubgraphJson,
    int LintErrorCount,
    int LintWarningCount,
    IReadOnlyList<LintDiagnostic> LintDiagnostics,
    IReadOnlyList<string> TargetAcIds,
    IReadOnlyList<string> LateralAcIds);
