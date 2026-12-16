using System.Text.Json;
using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Diff;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Export;
using ReqPipeline.Core.Graph;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
public class CoreRequirementSupplementTests
{
    [Fact]
    [Trait("REQ", "REQ-CORE-012")]
    public void GraphLintOverlay_SameNodeWithErrorAndWarning_AggregatesWithErrorPriority()
    {
        var doc = ChangeImpactAnalyzerTests.LoadDoorLockSample();

        // Trigger an Error on REQ-001-1 (missing BehaviorDefRef -> LINT-001 Error)
        var req = doc.Requirements.Single(r => r.Id == "REQ-001-1");
        req.Behavior!.BehaviorDefRef = "BEH-MISSING";

        // Also attach a PENDING escape record to the SAME node REQ-001-1 (LINT-007 Warning)
        doc.EscapeRecords.Add(new FreeTextEscapeRecord
        {
            Id = "ESC-SAME-NODE",
            RequirementId = "REQ-001-1",
            Reason = EscapeReason.ComplexTemporalConstraint,
            FreeText = "Must respond within 50ms.",
            Status = EscapeRecordStatus.PENDING
        });

        var vm = KnowledgeGraphViewModelBuilder.Build(doc);
        var overlay = GraphLintOverlay.Build(doc, vm);

        Assert.True(overlay.NodeAnnotations.TryGetValue("REQ-001-1", out var ann));
        Assert.Equal(LintSeverity.Error, ann.HighestSeverity);
        Assert.True(ann.ErrorCount >= 1);
        Assert.True(ann.WarningCount >= 1);
        Assert.Contains(ann.Diagnostics, d => d.RuleId == GraphLinter.RuleMissingReference && d.Severity == LintSeverity.Error);
        Assert.Contains(ann.Diagnostics, d => d.RuleId == GraphLinter.RulePendingEscapeRecord && d.Severity == LintSeverity.Warning);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-020")]
    [Trait("REQ", "REQ-CORE-021")]
    public void SpecDiffEngine_CompositeReqBehaviorDefAndRationale_DetectsAddedModifiedDeletedAndFieldOrder()
    {
        var baseline = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        var current = DocumentGenerators.DeepClone(baseline);

        // CompositeReq: Add + Modify + Delete
        current.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-900",
            Title = "Added Composite",
            NodeKind = RequirementNodeKind.Composite,
            RationaleRefs = ["RAT-001"],
            SubjectSystemRef = "TERM-SYS-001"
        });
        var compMod = current.Requirements.Single(r => r.Id == "REQ-001");
        compMod.Title = "Updated Composite Title";
        compMod.Summary = "Updated Composite Summary";
        current.Requirements.RemoveAll(r => r.Id == "REQ-003");

        // BehaviorDef: Add + Modify + Delete
        current.BehaviorCatalog.Add(new BehaviorDefinition
        {
            BehaviorDefId = "BEH-NEW",
            CanonicalLabel = "flash",
            Effect = SemanticEffect.EmitAction
        });
        current.BehaviorCatalog.Single(b => b.BehaviorDefId == "BEH-CHIME").CanonicalLabel = "chime_v2";
        current.BehaviorCatalog.RemoveAll(b => b.BehaviorDefId == "BEH-RECORD-DTC");

        // Rationale: Add + Modify + Delete
        current.Rationales.Add(new RationaleNode
        {
            Id = "RAT-900",
            Title = "Added Rationale",
            Description = "New business driver"
        });
        current.Rationales.Single(r => r.Id == "RAT-001").Stakeholder = "Updated Stakeholder";
        current.Rationales.RemoveAll(r => r.Id == "RAT-003");

        var diff1 = SpecDiffEngine.Diff(baseline, current, includeUnchanged: false);
        var diff2 = SpecDiffEngine.Diff(baseline, current, includeUnchanged: false);

        // CompositeReq
        Assert.Contains(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.CompositeReq && e.EntityId == "REQ-900" && e.Kind == DiffChangeKind.Added);
        var compDiff = Assert.Single(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.CompositeReq && e.EntityId == "REQ-001");
        Assert.Equal(DiffChangeKind.Modified, compDiff.Kind);
        Assert.Contains(compDiff.Changes, c => c.FieldName == "Title");
        Assert.Contains(compDiff.Changes, c => c.FieldName == "Summary");
        Assert.Contains(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.CompositeReq && e.EntityId == "REQ-003" && e.Kind == DiffChangeKind.Deleted);

        // BehaviorDef
        Assert.Contains(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.BehaviorDef && e.EntityId == "BEH-NEW" && e.Kind == DiffChangeKind.Added);
        var behDiff = Assert.Single(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.BehaviorDef && e.EntityId == "BEH-CHIME");
        Assert.Equal(DiffChangeKind.Modified, behDiff.Kind);
        Assert.Contains(behDiff.Changes, c => c.FieldName == "CanonicalLabel" && c.After == "chime_v2");
        Assert.Contains(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.BehaviorDef && e.EntityId == "BEH-RECORD-DTC" && e.Kind == DiffChangeKind.Deleted);

        // Rationale
        Assert.Contains(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.Rationale && e.EntityId == "RAT-900" && e.Kind == DiffChangeKind.Added);
        var ratDiff = Assert.Single(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.Rationale && e.EntityId == "RAT-001");
        Assert.Equal(DiffChangeKind.Modified, ratDiff.Kind);
        Assert.Contains(ratDiff.Changes, c => c.FieldName == "Stakeholder" && c.After == "Updated Stakeholder");
        Assert.Contains(diff1.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.Rationale && e.EntityId == "RAT-003" && e.Kind == DiffChangeKind.Deleted);

        // Deterministic field change order across runs
        var compDiff2 = Assert.Single(diff2.Entities, e => e.EntityType == SpecDiffEngine.EntityTypes.CompositeReq && e.EntityId == "REQ-001");
        Assert.Equal(compDiff.Changes.Select(c => c.FieldName), compDiff2.Changes.Select(c => c.FieldName));
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-030")]
    [Trait("REQ", "REQ-CORE-031")]
    public void ChangeImpactAnalyzer_GuardOnlyChangeProhibitChangeAndStateValueAddition_PropagateImpact()
    {
        var baseline = ChangeImpactAnalyzerTests.LoadDoorLockSample();

        // Case 1: Guard-only change on REQ-001-1 (linked to AC-001 and AC-002 via REQ-001)
        var guardChanged = DocumentGenerators.DeepClone(baseline);
        guardChanged.Requirements.Single(r => r.Id == "REQ-001-1").Preconditions.Add(new PreconditionClause
        {
            StateTermRef = "TERM-SV-002",
            Operator = ComparisonOperator.EQ,
            ExpectedValues = ["Parked"]
        });
        var guardDiff = SpecDiffEngine.Diff(baseline, guardChanged);
        Assert.Contains("AC-001", guardDiff.Impact.DirectlyImpactedAcIds);
        Assert.Contains("AC-002", guardDiff.Impact.DirectlyImpactedAcIds);

        // Case 2: Prohibit requirement change on REQ-002-1 (linked directly to AC-002, laterally shares DoorLockState/DoorAjarState with AC-001)
        var prohibitChanged = DocumentGenerators.DeepClone(baseline);
        prohibitChanged.Requirements.Single(r => r.Id == "REQ-002-1").Behavior!.BehaviorDefRef = "BEH-LOCK";
        var prohibitDiff = SpecDiffEngine.Diff(baseline, prohibitChanged);
        Assert.Contains("AC-002", prohibitDiff.Impact.DirectlyImpactedAcIds);
        Assert.Contains(prohibitDiff.Impact.LaterallyImpactedAcs, l =>
            l.AcId == "AC-001" && l.SharedStateVariables.Contains("TERM-LC-001"));

        // Case 3: AllowedValue addition on StateVariable TERM-SV-001 (DoorAjarState)
        var stateValueAdded = DocumentGenerators.DeepClone(baseline);
        stateValueAdded.Glossary.Single(t => t.Id == "TERM-SV-001").LogicalType.AllowedValues.Add("PartiallyOpen");
        var stateDiff = SpecDiffEngine.Diff(baseline, stateValueAdded);
        var allImpacted = stateDiff.Impact.DirectlyImpactedAcIds
            .Concat(stateDiff.Impact.LaterallyImpactedAcs.Select(l => l.AcId))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("AC-001", allImpacted);
        Assert.Contains("AC-002", allImpacted);
        Assert.DoesNotContain("AC-003", allImpacted);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-050")]
    public void SpecPacketExporter_LightweightSubgraphJson_ContainsAllCatalogRootKeys()
    {
        var baseline = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        baseline.DocumentVersion = "1.0.0";
        var current = ChangeImpactAnalyzerTests.CreateDoorLockV11WithAutoLock(baseline);

        string[] commonKeys =
        [
            "mode", "sourceSchema", "documentId", "documentVersion", "projectTitle",
            "lintStatus", "targetAcIds", "lateralAcIds", "stateRoles",
            "glossary", "requirements", "achievementCriteria", "journeys", "truthTables"
        ];

        // Create mode: all 14 common keys present, "diff" omitted
        var createArtifact = SpecPacketExporter.ExportCreate(current);
        using (var createJson = JsonDocument.Parse(createArtifact.SubgraphJson))
        {
            foreach (var key in commonKeys)
            {
                Assert.True(createJson.RootElement.TryGetProperty(key, out _), $"Create subgraph JSON missing root key '{key}'.");
            }
            Assert.False(createJson.RootElement.TryGetProperty("diff", out _));
        }

        // Delta mode: all 14 common keys + "diff" present
        var deltaArtifact = SpecPacketExporter.ExportDelta(baseline, current);
        using (var deltaJson = JsonDocument.Parse(deltaArtifact.SubgraphJson))
        {
            foreach (var key in commonKeys)
            {
                Assert.True(deltaJson.RootElement.TryGetProperty(key, out _), $"Delta subgraph JSON missing root key '{key}'.");
            }
            Assert.True(deltaJson.RootElement.TryGetProperty("diff", out _));
        }
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-051")]
    public void SpecPacketExporter_WarningOnlyDiagnostics_EmitsWarningCountWithoutBlockingCallout()
    {
        var doc = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        // Add an unused glossary term -> LINT-013 Warning only (0 Errors)
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-UNUSED-WARN",
            CanonicalName = "UnusedSensorState",
            DisplayName = "Unused Sensor State",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["Off", "On"]
            }
        });

        var artifact = SpecPacketExporter.ExportCreate(doc);

        Assert.Equal(0, artifact.LintErrorCount);
        Assert.True(artifact.LintWarningCount >= 1);
        Assert.Contains($"**Lint Status:** 0 Errors, {artifact.LintWarningCount} Warnings", artifact.Markdown);
        Assert.DoesNotContain("> [!WARNING]", artifact.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-052")]
    public void SpecPacketExporter_ZeroProhibitRequirements_PreservesSectionStructureAndAgentRules()
    {
        var doc = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        // Remove all PROHIBIT requirements (REQ-002-1, REQ-002-2) and their parent/journey/AC references
        doc.Requirements.RemoveAll(r => r.Id is "REQ-002" or "REQ-002-1" or "REQ-002-2");
        doc.Journeys.RemoveAll(j => j.Id == "JRN-002");
        doc.AchievementCriteria.RemoveAll(a => a.Id == "AC-002");

        var artifact = SpecPacketExporter.ExportCreate(doc);

        Assert.Contains("# Implementation Spec Packet (Mode: Create)", artifact.Markdown);
        Assert.Contains("AC=DEFENSE", artifact.Markdown);
        Assert.Contains("Centralized Safety Invariants (DRY)", artifact.Markdown);
        Assert.Contains("## 7. Implementation Discretion", artifact.Markdown);
        Assert.DoesNotContain("REQ-002-1", artifact.Markdown);
    }
}
