using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Export;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
[Trait("REQ", "REQ-CORE-040")]
public class StateRoleClassifierTests
{
    [Fact]
    public void Classify_DoorLockSample_SplitsControlledAndObservedWithoutSchemaChanges()
    {
        var doc = ChangeImpactAnalyzerTests.LoadDoorLockSample();

        var roles = StateRoleClassifier.Classify(doc);

        Assert.Equal(3, roles.Count);

        var lockState = roles.Single(r => r.CanonicalName == "DoorLockState");
        Assert.Equal(StateRole.Controlled, lockState.Role);
        Assert.Equal("Unlocked", lockState.DefaultValue);
        Assert.Equal(["Unlocked", "Locked"], lockState.AllowedValues);
        Assert.Contains("REQ-001-1", lockState.MutatingRequirementIds);
        Assert.Contains("REQ-001-2", lockState.MutatingRequirementIds);

        var ajarState = roles.Single(r => r.CanonicalName == "DoorAjarState");
        Assert.Equal(StateRole.Observed, ajarState.Role);
        Assert.Equal("Closed", ajarState.DefaultValue);
        Assert.Empty(ajarState.MutatingRequirementIds);

        var drivingState = roles.Single(r => r.CanonicalName == "DrivingState");
        Assert.Equal(StateRole.Observed, drivingState.Role);
        Assert.Equal("Parked", drivingState.DefaultValue);
        Assert.Empty(drivingState.MutatingRequirementIds);
    }

    [Fact]
    public void Classify_BooleanStateVariable_ResolvesDefaultFalseAndObservedRole()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("Bool State Test");
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SV-BOOL",
            CanonicalName = "IgnitionOn",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition { Kind = LogicalTypeKind.Boolean }
        });

        var roles = StateRoleClassifier.Classify(doc);

        var role = Assert.Single(roles);
        Assert.Equal(StateRole.Observed, role.Role);
        Assert.Equal("false", role.DefaultValue);
        Assert.Equal(["false", "true"], role.AllowedValues);
    }
}
