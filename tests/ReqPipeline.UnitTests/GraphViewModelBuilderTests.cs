using ReqPipeline.Core.Analysis;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
[Trait("REQ", "REQ-CORE-065")]
public class GraphViewModelBuilderTests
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

    private static void AssertGraphIntegrity(TraceGraphViewModel vm)
    {
        var nodeIds = vm.Nodes.Select(n => n.Id).ToList();
        Assert.Equal(nodeIds.Count, nodeIds.Distinct(StringComparer.Ordinal).Count());

        var edgeIds = vm.Edges.Select(e => e.Id).ToList();
        Assert.Equal(edgeIds.Count, edgeIds.Distinct(StringComparer.Ordinal).Count());

        var nodeSet = nodeIds.ToHashSet(StringComparer.Ordinal);
        foreach (var edge in vm.Edges)
        {
            Assert.Contains(edge.Source, nodeSet);
            Assert.Contains(edge.Target, nodeSet);
            Assert.False(string.IsNullOrWhiteSpace(edge.Relation));
        }
    }

    [Fact]
    public void Build_DoorLockSample_BuildsManyToManyVerifyLateralImpactAndExcludesSystemAndActor()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        var vm = KnowledgeGraphViewModelBuilder.Build(doc);

        AssertGraphIntegrity(vm);

        // Node kinds and Prohibit classification
        Assert.Equal(3, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Rationale));
        Assert.Equal(3, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Composite));
        Assert.Equal(4, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Atomic));
        Assert.Equal(2, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Prohibit));
        Assert.Equal(3, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Ac));
        Assert.Equal(2, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Journey));
        Assert.Equal(3, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.TestSummary));

        Assert.Equal(TraceGraphNodeKinds.Prohibit, vm.Nodes.Single(n => n.Id == "REQ-002-1").Kind);
        Assert.Equal(TraceGraphNodeKinds.Prohibit, vm.Nodes.Single(n => n.Id == "REQ-002-2").Kind);
        Assert.Equal(TraceGraphNodeKinds.Atomic, vm.Nodes.Single(n => n.Id == "REQ-001-1").Kind);

        // System and Actor must be excluded from Glossary nodes and UsesTerm edges
        Assert.DoesNotContain(vm.Nodes, n => n.Id == "TERM-SYS-001");
        Assert.DoesNotContain(vm.Nodes, n => n.Id == "TERM-ACT-001");
        Assert.DoesNotContain(vm.Edges, e => e.Target is "TERM-SYS-001" or "TERM-ACT-001");

        // Eligible Glossary terms must be present with SubKind = ConceptType
        var lcNode = Assert.Single(vm.Nodes, n => n.Id == "TERM-LC-001");
        Assert.Equal(TraceGraphNodeKinds.Glossary, lcNode.Kind);
        Assert.Equal(nameof(ConceptType.LifecycleState), lcNode.SubKind);
        Assert.Equal("/glossary", lcNode.TargetRoute);

        var svNode = Assert.Single(vm.Nodes, n => n.Id == "TERM-SV-001");
        Assert.Equal(TraceGraphNodeKinds.Glossary, svNode.Kind);
        Assert.Equal(nameof(ConceptType.StateVariable), svNode.SubKind);

        // Many-to-many Verify edges: REQ-001 -> AC-001 and REQ-001 -> AC-002
        var verifyEdges = vm.Edges.Where(e => e.Relation == TraceGraphEdgeRelations.Verify).ToList();
        Assert.Contains(verifyEdges, e => e.Source == "REQ-001" && e.Target == "AC-001");
        Assert.Contains(verifyEdges, e => e.Source == "REQ-001" && e.Target == "AC-002");
        Assert.Contains(verifyEdges, e => e.Source == "REQ-002" && e.Target == "AC-002");
        Assert.Contains(verifyEdges, e => e.Source == "REQ-003" && e.Target == "AC-003");
        Assert.Equal(4, verifyEdges.Count);

        // LateralImpact: single deduplicated edge AC-001 <-> AC-002 (ascending ID order), no AC-003 link
        var lateralEdge = Assert.Single(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.LateralImpact);
        Assert.Equal("AC-001", lateralEdge.Source);
        Assert.Equal("AC-002", lateralEdge.Target);
        Assert.Contains("Door Lock State", lateralEdge.SharedTermNames);
        Assert.Contains("Door Ajar State", lateralEdge.SharedTermNames);
        Assert.Contains("Driving State", lateralEdge.SharedTermNames);
        Assert.DoesNotContain("Door Lock ECU", lateralEdge.SharedTermNames);
        Assert.DoesNotContain("Driver", lateralEdge.SharedTermNames);
        Assert.False(string.IsNullOrWhiteSpace(lateralEdge.Label));

        // Verification edges: AC -> Journey and AC -> TestSummary (English labels)
        var testNode = Assert.Single(vm.Nodes, n => n.Id == "TEST-AC-002");
        Assert.Contains("Tests + Manual", testNode.Label);
        Assert.Contains("Derived Test Summary", testNode.FullTitle);
        var jrnNode = Assert.Single(vm.Nodes, n => n.Id == "JRN-001");
        Assert.Equal("2 steps", jrnNode.SubKind);
        var testEdges = vm.Edges.Where(e => e.Relation == TraceGraphEdgeRelations.Test).ToList();
        Assert.Contains(testEdges, e => e.Source == "AC-001" && e.Target == "JRN-001");
        Assert.Contains(testEdges, e => e.Source == "AC-001" && e.Target == "TEST-AC-001");
        Assert.Contains(testEdges, e => e.Source == "AC-002" && e.Target == "JRN-002");
        Assert.Contains(testEdges, e => e.Source == "AC-002" && e.Target == "TEST-AC-002");
        Assert.Contains(testEdges, e => e.Source == "AC-003" && e.Target == "TEST-AC-003");
    }

    [Fact]
    public void Build_CrudSample_BuildsExpectedNodesAndLateralImpact()
    {
        var doc = LoadSample("crud-sample.v2.json");

        var vm = KnowledgeGraphViewModelBuilder.Build(doc);

        AssertGraphIntegrity(vm);

        Assert.Equal(2, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Rationale));
        Assert.Equal(2, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Composite));
        Assert.Equal(2, vm.Nodes.Count(n => n.Kind == TraceGraphNodeKinds.Ac));
        Assert.Equal(TraceGraphNodeKinds.Prohibit, vm.Nodes.Single(n => n.Id == "REQ-002-1").Kind);

        Assert.DoesNotContain(vm.Nodes, n => n.Id is "TERM-SYS-001" or "TERM-ACT-001");

        var lateralEdge = Assert.Single(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.LateralImpact);
        Assert.Equal("AC-001", lateralEdge.Source);
        Assert.Equal("AC-002", lateralEdge.Target);
        Assert.Contains("Customer", lateralEdge.SharedTermNames);
        Assert.Contains("Screen State", lateralEdge.SharedTermNames);
        Assert.DoesNotContain("Customer Management System", lateralEdge.SharedTermNames);
        Assert.DoesNotContain("User", lateralEdge.SharedTermNames);

        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "AC-001" && e.Target == "JRN-001");
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "AC-002" && e.Target == "JRN-002");
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "AC-001" && e.Target == "TEST-AC-001");
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "AC-002" && e.Target == "TEST-AC-002");
    }

    [Fact]
    public void Build_LayerFilterOptions_FilterNodesAndEdgesCleanly()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        // 1. Hide Atomic -> Atomic/Prohibit removed, Composite bridges UsesTerm -> Glossary
        var noAtomic = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeAtomic = false,
            IncludeGlossary = true,
            IncludeLateralImpact = true,
            IncludeVerification = true
        });
        AssertGraphIntegrity(noAtomic);
        Assert.DoesNotContain(noAtomic.Nodes, n => n.Kind is TraceGraphNodeKinds.Atomic or TraceGraphNodeKinds.Prohibit);
        Assert.DoesNotContain(noAtomic.Edges, e => e.Relation == TraceGraphEdgeRelations.Derive);
        Assert.Contains(noAtomic.Edges, e => e.Relation == TraceGraphEdgeRelations.UsesTerm && e.Source == "REQ-001" && e.Target == "TERM-LC-001");

        // 2. Hide Glossary -> Glossary nodes and UsesTerm edges removed, LateralImpact remains
        var noGlossary = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeAtomic = true,
            IncludeGlossary = false,
            IncludeLateralImpact = true,
            IncludeVerification = true
        });
        AssertGraphIntegrity(noGlossary);
        Assert.DoesNotContain(noGlossary.Nodes, n => n.Kind == TraceGraphNodeKinds.Glossary);
        Assert.DoesNotContain(noGlossary.Edges, e => e.Relation == TraceGraphEdgeRelations.UsesTerm);
        Assert.Single(noGlossary.Edges, e => e.Relation == TraceGraphEdgeRelations.LateralImpact);

        // 3. Hide LateralImpact -> LateralImpact edges removed
        var noLateral = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeAtomic = true,
            IncludeGlossary = true,
            IncludeLateralImpact = false,
            IncludeVerification = true
        });
        AssertGraphIntegrity(noLateral);
        Assert.DoesNotContain(noLateral.Edges, e => e.Relation == TraceGraphEdgeRelations.LateralImpact);

        // 4. Hide Verification -> Journey, TestSummary, and Test edges removed
        var noVerification = KnowledgeGraphViewModelBuilder.Build(doc, new TraceGraphBuildOptions
        {
            IncludeAtomic = true,
            IncludeGlossary = true,
            IncludeLateralImpact = true,
            IncludeVerification = false
        });
        AssertGraphIntegrity(noVerification);
        Assert.DoesNotContain(noVerification.Nodes, n => n.Kind is TraceGraphNodeKinds.Journey or TraceGraphNodeKinds.TestSummary);
        Assert.DoesNotContain(noVerification.Edges, e => e.Relation == TraceGraphEdgeRelations.Test);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-001")]
    public void Build_WithoutAchievementCriteria_FallsBackToCompositeToVerificationEdges()
    {
        var doc = LoadSample("doorlock-sample.v2.json");
        doc.SchemaVersion = "2.0";
        doc.AchievementCriteria.Clear();

        var vm = KnowledgeGraphViewModelBuilder.Build(doc);

        AssertGraphIntegrity(vm);

        Assert.DoesNotContain(vm.Nodes, n => n.Kind == TraceGraphNodeKinds.Ac);
        Assert.DoesNotContain(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Verify);
        Assert.DoesNotContain(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.LateralImpact);

        // Direct Composite -> TestSummary fallback
        Assert.Contains(vm.Nodes, n => n.Id == "TEST-REQ-001" && n.Kind == TraceGraphNodeKinds.TestSummary);
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "REQ-001" && e.Target == "TEST-REQ-001");
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "REQ-002" && e.Target == "TEST-REQ-002");
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "REQ-003" && e.Target == "TEST-REQ-003");

        // Direct Composite -> Journey fallback (derived from journey step RequirementRef)
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "REQ-001" && e.Target == "JRN-001");
        Assert.Contains(vm.Edges, e => e.Relation == TraceGraphEdgeRelations.Test && e.Source == "REQ-002" && e.Target == "JRN-002");
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    public void Build_EmptyProject_ReturnsZeroNodesAndZeroEdgesSafely()
    {
        var empty = KnowledgeGraphDocument.CreateEmpty("空プロジェクトテスト", "0件耐性確認", includeDefaultCrudBehaviors: true);

        var vm = KnowledgeGraphViewModelBuilder.Build(empty);

        Assert.Empty(vm.Nodes);
        Assert.Empty(vm.Edges);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-002")]
    public void Build_IsDeterministicAcrossRepeatedCalls()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        var first = KnowledgeGraphViewModelBuilder.Build(doc);
        var second = KnowledgeGraphViewModelBuilder.Build(doc);

        Assert.Equal(first.Nodes.Select(n => n.Id), second.Nodes.Select(n => n.Id));
        Assert.Equal(first.Edges.Select(e => e.Id), second.Edges.Select(e => e.Id));
    }
}
