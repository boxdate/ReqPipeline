using ReqPipeline.Core.Diff;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
[Trait("REQ", "REQ-CORE-020")]
public class SpecDiffEngineTests
{
    private static KnowledgeGraphDocument LoadDoorLockSample()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", "doorlock-sample.v2.json");
            if (File.Exists(candidate))
            {
                return KnowledgeGraphDocument.FromJson(File.ReadAllText(candidate));
            }
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate samples/doorlock-sample.v2.json.");
    }

    private static KnowledgeGraphDocument Clone(KnowledgeGraphDocument doc) =>
        KnowledgeGraphDocument.FromJson(doc.ToJson());

    [Fact]
    [Trait("REQ", "REQ-CORE-022")]
    [Trait("REQ", "REQ-CORE-033")]
    public void Diff_IdenticalDocuments_YieldsZeroChanges()
    {
        var baseline = LoadDoorLockSample();
        var current = Clone(baseline);

        var result = SpecDiffEngine.Diff(baseline, current);

        Assert.False(result.HasChanges);
        Assert.Empty(result.Entities);
        Assert.Empty(result.Impact.DirectlyImpactedAcIds);
        Assert.Empty(result.Impact.LaterallyImpactedAcs);
        Assert.Empty(result.Impact.ImpactedJourneyIds);
        Assert.Equal(string.Empty, result.Impact.DotNetTestFilterCommand);
        Assert.Equal("Baseline", result.BaselineLabel);
        Assert.Equal("Current", result.CurrentLabel);
    }

    [Fact]
    public void Diff_UsesDocumentVersionLabelsWhenPresent()
    {
        var baseline = LoadDoorLockSample();
        baseline.DocumentVersion = "1.0.0";
        var current = Clone(baseline);
        current.DocumentVersion = "1.1.0";

        var result = SpecDiffEngine.Diff(baseline, current);

        Assert.Equal("1.0.0", result.BaselineLabel);
        Assert.Equal("1.1.0", result.CurrentLabel);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-021")]
    public void Diff_DetectsAddedModifiedDeletedAcrossAllEntityTypes()
    {
        var baseline = LoadDoorLockSample();
        var current = Clone(baseline);

        // 1. Glossary: Add + Modify + Delete
        current.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-005",
            CanonicalName = "VehicleStartedMoving",
            DisplayName = "Vehicle Started Moving",
            ConceptType = ConceptType.Event
        });
        current.Glossary.Single(t => t.Id == "TERM-SV-002").Description = "Updated driving state description.";
        current.Glossary.RemoveAll(t => t.Id == "TERM-OBJ-002");

        // 2. AtomicReq & Transition: Modify REQ-001-1 title + trigger, Delete REQ-003-1, Add REQ-001-4
        var req11 = current.Requirements.Single(r => r.Id == "REQ-001-1");
        req11.Title = "Lock Doors Immediately When Closed";
        req11.Behavior!.Timing = TimingKind.EVENTUAL;
        current.Requirements.RemoveAll(r => r.Id == "REQ-003-1");
        current.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-001-4",
            Title = "Auto-Lock When Moving",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-001",
            RationaleRefs = ["RAT-001"],
            EarsPattern = EarsEntryPattern.EventDriven,
            SubjectSystemRef = "TERM-SYS-001",
            TriggerEventRef = "TERM-EVT-005",
            Preconditions =
            [
                new PreconditionClause
                {
                    StateTermRef = "TERM-SV-001",
                    Operator = ComparisonOperator.EQ,
                    ExpectedValues = ["Closed"]
                }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-LOCK",
                TargetTermRef = "TERM-LC-001",
                FromValue = "Unlocked",
                ToValue = "Locked",
                Timing = TimingKind.IMMEDIATE
            }
        });

        // 3. Journey: Modify JRN-001
        current.Journeys.Single(j => j.Id == "JRN-001").Title = "Updated Normal Lock Flow";

        // 4. AC: Modify AC-001 + Delete AC-003
        current.AchievementCriteria.Single(a => a.Id == "AC-001").ManualVerificationNote = "Added bench note.";
        current.AchievementCriteria.RemoveAll(a => a.Id == "AC-003");

        var result = SpecDiffEngine.Diff(baseline, current);

        Assert.True(result.HasChanges);

        // Glossary checks
        Assert.Contains(result.Entities, e => e.EntityType == "Glossary" && e.EntityId == "TERM-EVT-005" && e.Kind == DiffChangeKind.Added);
        Assert.Contains(result.Entities, e => e.EntityType == "Glossary" && e.EntityId == "TERM-SV-002" && e.Kind == DiffChangeKind.Modified
            && e.Changes.Any(c => c.FieldName == "Description"));
        Assert.Contains(result.Entities, e => e.EntityType == "Glossary" && e.EntityId == "TERM-OBJ-002" && e.Kind == DiffChangeKind.Deleted);

        // AtomicReq checks
        var req11Diff = result.Entities.Single(e => e.EntityType == "AtomicReq" && e.EntityId == "REQ-001-1");
        Assert.Equal(DiffChangeKind.Modified, req11Diff.Kind);
        // Deterministic field order: Title comes before Behavior.Timing
        Assert.Equal(["Title", "Behavior.Timing"], req11Diff.Changes.Select(c => c.FieldName).ToArray());

        Assert.Contains(result.Entities, e => e.EntityType == "AtomicReq" && e.EntityId == "REQ-001-4" && e.Kind == DiffChangeKind.Added);
        Assert.Contains(result.Entities, e => e.EntityType == "AtomicReq" && e.EntityId == "REQ-003-1" && e.Kind == DiffChangeKind.Deleted);

        // Transition checks
        Assert.Contains(result.Entities, e => e.EntityType == "Transition" && e.EntityId == "TERM-LC-001:REQ-001-4" && e.Kind == DiffChangeKind.Added);
        Assert.Contains(result.Entities, e => e.EntityType == "Transition" && e.EntityId == "TERM-LC-001:REQ-001-1" && e.Kind == DiffChangeKind.Modified);

        // Journey checks
        Assert.Contains(result.Entities, e => e.EntityType == "Journey" && e.EntityId == "JRN-001" && e.Kind == DiffChangeKind.Modified);

        // AC checks
        Assert.Contains(result.Entities, e => e.EntityType == "AC" && e.EntityId == "AC-001" && e.Kind == DiffChangeKind.Modified
            && e.Changes.Any(c => c.FieldName == "ManualVerificationNote"));
        Assert.Contains(result.Entities, e => e.EntityType == "AC" && e.EntityId == "AC-003" && e.Kind == DiffChangeKind.Deleted);
    }

    [Fact]
    public void Diff_IncludeUnchangedTrue_IncludesUnchangedEntities()
    {
        var baseline = LoadDoorLockSample();
        var current = Clone(baseline);

        var result = SpecDiffEngine.Diff(baseline, current, includeUnchanged: true);

        Assert.False(result.HasChanges);
        Assert.NotEmpty(result.Entities);
        Assert.All(result.Entities, e => Assert.Equal(DiffChangeKind.Unchanged, e.Kind));
    }
}
