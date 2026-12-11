namespace ReqPipeline.Core.Analysis;

public static class TraceGraphNodeKinds
{
    public const string Rationale = "Rationale";
    public const string Composite = "Composite";
    public const string Atomic = "Atomic";
    public const string Prohibit = "Prohibit";
    public const string Ac = "AC";
    public const string Glossary = "Glossary";
    public const string Journey = "Journey";
    public const string TestSummary = "TestSummary";
}

public static class TraceGraphEdgeRelations
{
    public const string Contains = "Contains";
    public const string Derive = "Derive";
    public const string Verify = "Verify";
    public const string Test = "Test";
    public const string UsesTerm = "UsesTerm";
    public const string LateralImpact = "LateralImpact";
}

public sealed class TraceGraphBuildOptions
{
    public bool IncludeAtomic { get; set; } = true;
    public bool IncludeGlossary { get; set; } = true;
    public bool IncludeUnreferencedGlossary { get; set; } = false;
    public bool IncludeLateralImpact { get; set; } = true;
    public bool IncludeVerification { get; set; } = true;
}

public sealed class TraceGraphViewModel
{
    public List<TraceGraphNode> Nodes { get; set; } = new();
    public List<TraceGraphEdge> Edges { get; set; } = new();
}

public sealed class TraceGraphNode
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string FullTitle { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? SubKind { get; set; }
    public string TargetRoute { get; set; } = "/";
}

public sealed class TraceGraphEdge
{
    public string Id { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Relation { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public List<string> SharedTermNames { get; set; } = new();
}
