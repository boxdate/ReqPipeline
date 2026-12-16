using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Export;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
public class StateSpaceExpanderTests
{
    [Fact]
    [Trait("REQ", "REQ-CORE-041")]
    public void ExpandAll_DoorLockPlusAutoLock_ExpandsFull24CellTruthTableWithPriorityOrder()
    {
        var baseline = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        var v11 = ChangeImpactAnalyzerTests.CreateDoorLockV11WithAutoLock(baseline);

        // Adjust REQ-004-1 so Auto-Lock triggers on VehicleStartedMoving when DoorAjarState == Closed
        // (matching all 24/24 cells deterministically: 2 DoorLockState x 2 DoorAjarState x 2 DrivingState x 3 Events = 24)
        var autoLockReq = v11.Requirements.Single(r => r.Id == "REQ-004-1");
        autoLockReq.Preconditions =
        [
            new PreconditionClause
            {
                StateTermRef = "TERM-SV-001",
                Operator = ComparisonOperator.EQ,
                ExpectedValues = ["Closed"]
            }
        ];

        var tables = StateSpaceExpander.ExpandAll(v11);

        var table = Assert.Single(tables);
        Assert.Equal("DoorLockState", table.ControlledStateCanonicalName);
        Assert.True(table.IsExhaustive);
        Assert.Equal(24, table.TotalStateSpaceSize);
        Assert.Equal(24, table.Rows.Count);
        Assert.DoesNotContain(table.Rows, r => r.Outcome == TruthTableOutcome.Unspecified);

        // Priority rule: Already in target state (NoOp) takes precedence over PROHIBIT (Blocked)
        // Locked + Ajar + Parked + LockSwitchPressed => NoOp (NOT Blocked)
        var alreadyLockedAjar = table.Rows.Single(r =>
            r.EventCanonicalName == "LockSwitchPressed"
            && r.ControlledStateValue == "Locked"
            && r.ObservedStateValues["TERM-SV-001"] == "Ajar"
            && r.ObservedStateValues["TERM-SV-002"] == "Parked");
        Assert.Equal(TruthTableOutcome.NoOp, alreadyLockedAjar.Outcome);
        Assert.Equal("Locked", alreadyLockedAjar.ResultingControlledState);

        // PROHIBIT (Blocked): Unlocked + Ajar + Driving + VehicleStartedMoving => Blocked by REQ-002-1
        var blockedAutoLock = table.Rows.Single(r =>
            r.EventCanonicalName == "VehicleStartedMoving"
            && r.ControlledStateValue == "Unlocked"
            && r.ObservedStateValues["TERM-SV-001"] == "Ajar"
            && r.ObservedStateValues["TERM-SV-002"] == "Driving");
        Assert.Equal(TruthTableOutcome.Blocked, blockedAutoLock.Outcome);
        Assert.Equal("Unlocked", blockedAutoLock.ResultingControlledState);
        Assert.Contains("REQ-002-1", blockedAutoLock.MatchedRequirementIds);

        // Transitioned: Unlocked + Closed + Driving + VehicleStartedMoving => Transitioned to Locked
        var transitionedAutoLock = table.Rows.Single(r =>
            r.EventCanonicalName == "VehicleStartedMoving"
            && r.ControlledStateValue == "Unlocked"
            && r.ObservedStateValues["TERM-SV-001"] == "Closed"
            && r.ObservedStateValues["TERM-SV-002"] == "Driving");
        Assert.Equal(TruthTableOutcome.Transitioned, transitionedAutoLock.Outcome);
        Assert.Equal("Locked", transitionedAutoLock.ResultingControlledState);
        Assert.Contains("REQ-004-1", transitionedAutoLock.MatchedRequirementIds);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-041")]
    public void ExpandAll_MissingGuardCombination_MarksUnspecifiedGap()
    {
        var baseline = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        var v11 = ChangeImpactAnalyzerTests.CreateDoorLockV11WithAutoLock(baseline);
        // In v11 as-is, REQ-004-1 requires DoorAjarState==Closed AND DrivingState==Driving.
        // Therefore Unlocked + Closed + Parked + VehicleStartedMoving is not covered by any transition or prohibit.

        var tables = StateSpaceExpander.ExpandAll(v11);
        var table = Assert.Single(tables);

        Assert.True(table.IsExhaustive);
        Assert.Equal(24, table.Rows.Count);

        var gap = table.Rows.Single(r =>
            r.EventCanonicalName == "VehicleStartedMoving"
            && r.ControlledStateValue == "Unlocked"
            && r.ObservedStateValues["TERM-SV-001"] == "Closed"
            && r.ObservedStateValues["TERM-SV-002"] == "Parked");

        Assert.Equal(TruthTableOutcome.Unspecified, gap.Outcome);
        Assert.Equal(StateSpaceExpander.UnspecifiedMarker, gap.Note);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-042")]
    public void ExpandAll_Exceeding64Cells_FallsBackToCompactFsmSlice()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Large State Space", includeDefaultCrudBehaviors: true);
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SYS",
            CanonicalName = "BigController",
            ConceptType = ConceptType.System
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-LC",
            CanonicalName = "ModeState",
            ConceptType = ConceptType.LifecycleState,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["S1", "S2", "S3", "S4"]
            }
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SV-A",
            CanonicalName = "SensorA",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["A1", "A2", "A3", "A4", "A5"]
            }
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SV-B",
            CanonicalName = "SensorB",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["B1", "B2", "B3", "B4"]
            }
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT",
            CanonicalName = "StepEvent",
            ConceptType = ConceptType.Event
        });

        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-1",
            Title = "Transition S1 to S2",
            NodeKind = RequirementNodeKind.Atomic,
            SubjectSystemRef = "TERM-SYS",
            TriggerEventRef = "TERM-EVT",
            Preconditions =
            [
                new PreconditionClause { StateTermRef = "TERM-SV-A", Operator = ComparisonOperator.EQ, ExpectedValues = ["A1"] },
                new PreconditionClause { StateTermRef = "TERM-SV-B", Operator = ComparisonOperator.EQ, ExpectedValues = ["B1"] }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-TRANSITION",
                TargetTermRef = "TERM-LC",
                FromValue = "S1",
                ToValue = "S2"
            }
        });

        // 4 * 5 * 4 * 1 = 80 > 64
        var tables = StateSpaceExpander.ExpandAll(doc);
        var table = Assert.Single(tables);

        Assert.False(table.IsExhaustive);
        Assert.Equal(80, table.TotalStateSpaceSize);
        Assert.Empty(table.Rows);
        Assert.Single(table.CompactSlice);
        Assert.Equal("REQ-1", table.CompactSlice[0].RequirementId);
    }
}
