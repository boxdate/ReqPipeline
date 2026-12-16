using ReqPipeline.Core.Diff;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
public class ChangeImpactAnalyzerTests
{
    internal static KnowledgeGraphDocument LoadDoorLockSample()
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

    internal static KnowledgeGraphDocument CreateDoorLockV11WithAutoLock(KnowledgeGraphDocument baseline)
    {
        var current = KnowledgeGraphDocument.FromJson(baseline.ToJson());
        current.DocumentVersion = "1.1.0";

        current.Rationales.Add(new RationaleNode
        {
            Id = "RAT-004",
            Title = "Speed-Sensitive Auto-Lock",
            Description = "Automatically lock vehicle doors once the vehicle begins moving with all doors closed.",
            Stakeholder = "Vehicle Safety & Security"
        });

        current.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-005",
            CanonicalName = "VehicleStartedMoving",
            DisplayName = "Vehicle Started Moving",
            ConceptType = ConceptType.Event,
            Description = "Event emitted when vehicle speed transitions from parked to driving."
        });

        current.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-004",
            Title = "Automatic Door Locking on Driving",
            Summary = "Automatically transition DoorLockState to Locked when the vehicle starts moving with all doors closed.",
            NodeKind = RequirementNodeKind.Composite,
            RationaleRefs = ["RAT-004"],
            EarsPattern = EarsEntryPattern.EventDriven,
            SubjectSystemRef = "TERM-SYS-001"
        });

        current.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-004-1",
            Title = "Auto-Lock Doors When Vehicle Starts Moving",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-004",
            RationaleRefs = ["RAT-004"],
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
                },
                new PreconditionClause
                {
                    StateTermRef = "TERM-SV-002",
                    Operator = ComparisonOperator.EQ,
                    ExpectedValues = ["Driving"]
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

        current.Journeys.Add(new UserJourney
        {
            Id = "JRN-003",
            Title = "Auto-Lock on Departure Flow",
            Description = "Verify doors automatically lock when the vehicle starts moving with all doors closed.",
            InitialStates = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["TERM-LC-001"] = "Unlocked",
                ["TERM-SV-001"] = "Closed",
                ["TERM-SV-002"] = "Driving"
            },
            Steps =
            [
                new JourneyStep
                {
                    StepId = "STEP-001",
                    UserAction = "Vehicle starts moving while all doors are closed",
                    RequirementRef = "REQ-004-1"
                }
            ]
        });

        current.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-004",
            RationaleId = "RAT-004",
            Title = "Automatic Door Locking on Departure",
            Description = "Doors automatically lock when the vehicle begins moving with all doors closed, respecting ajar-door interlocks.",
            LinkedCompositeIds = ["REQ-004"],
            LinkedJourneyIds = ["JRN-003"],
            ViewpointTags = ["Normal", "AutoLock"]
        });

        return current;
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-030")]
    [Trait("REQ", "REQ-CORE-031")]
    [Trait("REQ", "REQ-CORE-033")]
    public void Analyze_DoorLockV10ToV11AutoLock_ComputesDirectAndLateralImpactAccurately()
    {
        var baseline = LoadDoorLockSample();
        baseline.DocumentVersion = "1.0.0";
        var current = CreateDoorLockV11WithAutoLock(baseline);

        var diff = SpecDiffEngine.Diff(baseline, current);

        // Direct Impact: only AC-004 was added
        Assert.Equal(["AC-004"], diff.Impact.DirectlyImpactedAcIds);
        Assert.Equal(["JRN-003"], diff.Impact.ImpactedJourneyIds);

        // Lateral Impact: AC-001 and AC-002 share DoorLockState (TERM-LC-001), DoorAjarState (TERM-SV-001), DrivingState (TERM-SV-002)
        // AC-003 (DTC Fault Logging) does NOT share any state variables, so it must NOT be impacted!
        var lateralAcIds = diff.Impact.LaterallyImpactedAcs.Select(l => l.AcId).ToList();
        Assert.Equal(["AC-001", "AC-002"], lateralAcIds);

        var ac001Lateral = diff.Impact.LaterallyImpactedAcs.Single(l => l.AcId == "AC-001");
        Assert.Contains("TERM-LC-001", ac001Lateral.SharedStateVariables);
        Assert.Contains("TERM-SV-001", ac001Lateral.SharedStateVariables);
        Assert.Contains("TERM-SV-002", ac001Lateral.SharedStateVariables);
        Assert.Contains("REQ-004-1", ac001Lateral.TriggeringEntityIds);

        // Selective test filter covers Direct U Lateral in deterministic sorted order
        Assert.Equal("dotnet test --filter \"AC=AC-001|AC=AC-002|AC=AC-004\"", diff.Impact.DotNetTestFilterCommand);
        Assert.Equal("AC-001, AC-002, AC-004", diff.Impact.TagList);
        Assert.Empty(diff.Impact.OrphanReferences);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-032")]
    public void Analyze_DeletedRequirementAndGlossaryTerm_FlagsOrphanReferences()
    {
        var baseline = LoadDoorLockSample();
        var current = KnowledgeGraphDocument.FromJson(baseline.ToJson());

        // Delete composite REQ-003 while AC-003 still references it, and delete REQ-001-1 while JRN-001 still references it,
        // and delete TERM-SV-002 while JRN-002 still references it in InitialStates.
        current.Requirements.RemoveAll(r => r.Id is "REQ-003" or "REQ-001-1");
        current.Glossary.RemoveAll(t => t.Id == "TERM-SV-002");

        var diff = SpecDiffEngine.Diff(baseline, current);

        Assert.Contains(diff.Impact.OrphanReferences, o =>
            o.ReferencingEntityType == "AC"
            && o.ReferencingEntityId == "AC-003"
            && o.DeletedEntityId == "REQ-003");

        Assert.Contains(diff.Impact.OrphanReferences, o =>
            o.ReferencingEntityType == "Journey"
            && o.ReferencingEntityId == "JRN-001"
            && o.DeletedEntityId == "REQ-001-1");

        Assert.Contains(diff.Impact.OrphanReferences, o =>
            o.ReferencingEntityType == "Journey"
            && o.ReferencingEntityId == "JRN-002"
            && o.DeletedEntityId == "TERM-SV-002");
    }
}
