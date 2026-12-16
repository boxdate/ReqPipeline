using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Graph;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
[Trait("REQ", "REQ-CORE-012")]
public class GraphLintOverlayTests
{
    private static string GetSamplePath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Could not locate samples/{fileName} from test output directory.");
    }

    private static KnowledgeGraphDocument LoadSample(string fileName) =>
        KnowledgeGraphDocument.FromJson(File.ReadAllText(GetSamplePath(fileName)));

    [Fact]
    public void Build_CleanDoorLockSample_ProducesZeroErrorsAndNoConflictEdges()
    {
        var doc = LoadSample("doorlock-sample.v2.json");
        var vm = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeUnreferencedGlossary = true
        });

        var overlay = GraphLintOverlay.Build(doc, vm);

        Assert.Equal(0, overlay.TotalErrorCount);
        Assert.Empty(overlay.ConflictEdges);
        Assert.Equal(overlay.AllDiagnostics.Count(d => d.Severity == LintSeverity.Warning), overlay.TotalWarningCount);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-010")]
    public void Build_Lint008GuardConflict_MapsBothRequirementNodesAndSingleConflictEdge()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        // Add a conflicting atomic requirement that allows locking while door is ajar (conflicts with REQ-002-1)
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-001-9",
            Title = "Conflicting Lock Transition",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-001",
            EarsPattern = EarsEntryPattern.EventDriven,
            SubjectSystemRef = "TERM-SYS-001",
            ActorRef = "TERM-ACT-001",
            TriggerEventRef = "TERM-EVT-001",
            Preconditions =
            [
                new PreconditionClause
                {
                    StateTermRef = "TERM-SV-001",
                    Operator = ComparisonOperator.EQ,
                    ExpectedValues = ["Ajar"]
                }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-LOCK",
                TargetTermRef = "TERM-LC-001",
                FromValue = "Unlocked",
                ToValue = "Locked"
            }
        });

        var vm = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeUnreferencedGlossary = true
        });
        var overlay = GraphLintOverlay.Build(doc, vm);

        Assert.True(overlay.TotalErrorCount >= 2);

        // Both conflicting requirements receive Error annotations
        Assert.True(overlay.NodeAnnotations.TryGetValue("REQ-001-9", out var annA));
        Assert.Equal(LintSeverity.Error, annA.HighestSeverity);
        Assert.Contains(annA.Diagnostics, d => d.RuleId == GraphLinter.RuleRequirementConflict);
        Assert.Equal("/", annA.QuickFixRoute);

        Assert.True(overlay.NodeAnnotations.TryGetValue("REQ-002-1", out var annB));
        Assert.Equal(LintSeverity.Error, annB.HighestSeverity);
        Assert.Contains(annB.Diagnostics, d => d.RuleId == GraphLinter.RuleRequirementConflict);

        // Exactly one deduplicated conflict edge in ascending ID order
        var edge = Assert.Single(overlay.ConflictEdges, e => e.Source == "REQ-001-9" && e.Target == "REQ-002-1");
        Assert.Equal("edge:LintConflict:REQ-001-9<->REQ-002-1", edge.Id);
        Assert.Equal(GraphLinter.RuleRequirementConflict, edge.RuleId);
        Assert.Equal(LintSeverity.Error, edge.Severity);
        Assert.Contains("LINT-008", edge.Label);
    }

    [Fact]
    public void Build_IsolatedGlossaryTerm_MapsWarningToGlossaryNodeWhenIncluded()
    {
        var doc = LoadSample("doorlock-sample.v2.json");
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-ORPHAN-001",
            CanonicalName = "OrphanSensorState",
            DisplayName = "Orphan Sensor State",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["Idle", "Active"]
            }
        });

        // With IncludeUnreferencedGlossary = true, the isolated term appears in the graph and gets a Warning annotation
        var vmWithOrphans = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeGlossary = true,
            IncludeUnreferencedGlossary = true
        });
        Assert.Contains(vmWithOrphans.Nodes, n => n.Id == "TERM-ORPHAN-001");

        var overlayWithOrphans = GraphLintOverlay.Build(doc, vmWithOrphans);
        Assert.True(overlayWithOrphans.NodeAnnotations.TryGetValue("TERM-ORPHAN-001", out var ann));
        Assert.Equal(LintSeverity.Warning, ann.HighestSeverity);
        Assert.Equal(0, ann.ErrorCount);
        Assert.True(ann.WarningCount >= 1);
        Assert.Contains(ann.Diagnostics, d => d.RuleId == GraphLinter.RuleUnusedGlossaryTerm);
        Assert.Equal("/glossary", ann.QuickFixRoute);

        // With default IncludeUnreferencedGlossary = false, the diagnostic is safely preserved in UnmappedDiagnostics
        var vmDefault = KnowledgeGraphViewModelBuilder.Build(doc);
        Assert.DoesNotContain(vmDefault.Nodes, n => n.Id == "TERM-ORPHAN-001");

        var overlayDefault = GraphLintOverlay.Build(doc, vmDefault);
        Assert.False(overlayDefault.NodeAnnotations.ContainsKey("TERM-ORPHAN-001"));
        Assert.Contains(overlayDefault.UnmappedDiagnostics,
            d => d.RuleId == GraphLinter.RuleUnusedGlossaryTerm && d.TargetId == "TERM-ORPHAN-001");
    }

    [Fact]
    public void Build_UnassignedCompositeAndUnrealizedAc_MapWarningsToExactNodes()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        // Unassigned composite requirement (not linked to any AC)
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-099",
            Title = "Unassigned Feature",
            NodeKind = RequirementNodeKind.Composite,
            RationaleRefs = ["RAT-001"],
            SubjectSystemRef = "TERM-SYS-001"
        });
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-099-1",
            Title = "Unassigned Atomic",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-099",
            SubjectSystemRef = "TERM-SYS-001",
            TriggerEventRef = "TERM-EVT-001",
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-SET",
                TargetTermRef = "TERM-SV-001",
                ToValue = "Closed"
            }
        });

        // Unrealized AC (no linked composite)
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-099",
            RationaleId = "RAT-001",
            Title = "Unrealized Criterion",
            LinkedCompositeIds = [],
            ManualVerificationNote = "Manual check"
        });

        var vm = KnowledgeGraphViewModelBuilder.Build(doc);
        var overlay = GraphLintOverlay.Build(doc, vm);

        Assert.True(overlay.NodeAnnotations.TryGetValue("REQ-099", out var compAnn));
        Assert.Equal(LintSeverity.Warning, compAnn.HighestSeverity);
        Assert.Contains(compAnn.Diagnostics, d => d.RuleId == GraphLinter.RuleCompositeUnassignedToAc);
        Assert.Equal("/", compAnn.QuickFixRoute);

        Assert.True(overlay.NodeAnnotations.TryGetValue("AC-099", out var acAnn));
        Assert.Equal(LintSeverity.Warning, acAnn.HighestSeverity);
        Assert.Contains(acAnn.Diagnostics, d => d.RuleId == GraphLinter.RuleAcNoLinkedComposite);
        Assert.Equal("/", acAnn.QuickFixRoute);
    }

    [Fact]
    public void Build_BehaviorIntegrityErrorAndPendingEscape_MapToOwningRequirementNode()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        // Break BehaviorDefRef on REQ-001-1 -> LINT-001 referencing BehaviorCatalog -> quick fix /behaviors
        var req1 = doc.Requirements.Single(r => r.Id == "REQ-001-1");
        req1.Behavior!.BehaviorDefRef = "BEH-UNKNOWN";

        // Add pending escape on REQ-001-2 -> LINT-007 should attach to REQ-001-2 node
        doc.EscapeRecords.Add(new FreeTextEscapeRecord
        {
            Id = "ESC-001",
            RequirementId = "REQ-001-2",
            Reason = EscapeReason.ComplexTemporalConstraint,
            FreeText = "Response within 50ms.",
            Status = EscapeRecordStatus.PENDING
        });

        var vm = KnowledgeGraphViewModelBuilder.Build(doc);
        var overlay = GraphLintOverlay.Build(doc, vm);

        Assert.True(overlay.NodeAnnotations.TryGetValue("REQ-001-1", out var behAnn));
        Assert.Equal(LintSeverity.Error, behAnn.HighestSeverity);
        Assert.Equal("/behaviors", behAnn.QuickFixRoute);

        Assert.True(overlay.NodeAnnotations.TryGetValue("REQ-001-2", out var escAnn));
        Assert.Equal(LintSeverity.Warning, escAnn.HighestSeverity);
        Assert.Contains(escAnn.Diagnostics, d => d.RuleId == GraphLinter.RulePendingEscapeRecord && d.TargetId == "ESC-001");
    }
}
