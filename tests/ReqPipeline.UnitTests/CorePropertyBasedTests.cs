using CsCheck;
using ReqPipeline.Core.Diff;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Export;

namespace ReqPipeline.UnitTests;

public class CorePropertyBasedTests
{
    private const int DefaultIterations = 150;

    [Fact]
    [Trait("REQ", "REQ-CORE-022")]
    [Trait("Category", "PBT")]
    public void SpecDiffEngine_Reflexivity_DiffWithSelfAlwaysHasZeroChanges()
    {
        DocumentGenerators.PerturbedDocumentGen().Sample(doc =>
        {
            var clone = DocumentGenerators.DeepClone(doc);
            var diff = SpecDiffEngine.Diff(doc, clone, includeUnchanged: false);

            Assert.Empty(diff.Entities);
            Assert.Empty(diff.Impact.DirectlyImpactedAcIds);
            Assert.Empty(diff.Impact.LaterallyImpactedAcs);
            Assert.Equal(string.Empty, diff.Impact.DotNetTestFilterCommand);
        }, iter: DefaultIterations);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-022")]
    [Trait("Category", "PBT")]
    public void SpecDiffEngine_Symmetry_AddedDeletedAndModifiedFieldsInvert()
    {
        DocumentGenerators.DocumentPairGen().Sample(pair =>
        {
            var (a, b) = pair;
            var diffAB = SpecDiffEngine.Diff(a, b, includeUnchanged: false);
            var diffBA = SpecDiffEngine.Diff(b, a, includeUnchanged: false);

            var addedAB = diffAB.Entities
                .Where(e => e.Kind == DiffChangeKind.Added)
                .Select(e => (e.EntityType, e.EntityId))
                .OrderBy(x => x)
                .ToList();
            var deletedBA = diffBA.Entities
                .Where(e => e.Kind == DiffChangeKind.Deleted)
                .Select(e => (e.EntityType, e.EntityId))
                .OrderBy(x => x)
                .ToList();
            Assert.Equal(addedAB, deletedBA);

            var deletedAB = diffAB.Entities
                .Where(e => e.Kind == DiffChangeKind.Deleted)
                .Select(e => (e.EntityType, e.EntityId))
                .OrderBy(x => x)
                .ToList();
            var addedBA = diffBA.Entities
                .Where(e => e.Kind == DiffChangeKind.Added)
                .Select(e => (e.EntityType, e.EntityId))
                .OrderBy(x => x)
                .ToList();
            Assert.Equal(deletedAB, addedBA);

            var modifiedAB = diffAB.Entities
                .Where(e => e.Kind == DiffChangeKind.Modified)
                .OrderBy(e => (e.EntityType, e.EntityId))
                .ToList();
            var modifiedBA = diffBA.Entities
                .Where(e => e.Kind == DiffChangeKind.Modified)
                .OrderBy(e => (e.EntityType, e.EntityId))
                .ToList();

            Assert.Equal(modifiedAB.Count, modifiedBA.Count);
            for (var i = 0; i < modifiedAB.Count; i++)
            {
                Assert.Equal(modifiedAB[i].EntityType, modifiedBA[i].EntityType);
                Assert.Equal(modifiedAB[i].EntityId, modifiedBA[i].EntityId);

                var fieldsAB = modifiedAB[i].Changes;
                var fieldsBA = modifiedBA[i].Changes;
                Assert.Equal(fieldsAB.Count, fieldsBA.Count);
                for (var f = 0; f < fieldsAB.Count; f++)
                {
                    Assert.Equal(fieldsAB[f].FieldName, fieldsBA[f].FieldName);
                    Assert.Equal(fieldsAB[f].Before, fieldsBA[f].After);
                    Assert.Equal(fieldsAB[f].After, fieldsBA[f].Before);
                }
            }
        }, iter: DefaultIterations);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-023")]
    [Trait("Category", "PBT")]
    public void SpecDiffEngine_ArrayOrderInvariance_ShuffledCollectionsProduceZeroChanges()
    {
        Gen.Select(DocumentGenerators.PerturbedDocumentGen(), Gen.Int).Sample(pair =>
        {
            var (doc, shuffleSeed) = pair;
            var shuffled = DocumentGenerators.ShuffleAllCollections(doc, shuffleSeed);
            var diff = SpecDiffEngine.Diff(doc, shuffled, includeUnchanged: false);

            Assert.Empty(diff.Entities);
        }, iter: DefaultIterations);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-032")]
    [Trait("REQ", "REQ-CORE-033")]
    [Trait("Category", "PBT")]
    public void ChangeImpactAnalyzer_DirectAndLateralAreDisjoint_AndFilterIsDeterministic()
    {
        DocumentGenerators.DocumentPairGen().Sample(pair =>
        {
            var (a, b) = pair;
            var diff = SpecDiffEngine.Diff(a, b, includeUnchanged: false);
            var impact = diff.Impact;

            // Direct and Lateral must be strictly disjoint
            var directSet = new HashSet<string>(impact.DirectlyImpactedAcIds, StringComparer.Ordinal);
            var lateralSet = new HashSet<string>(impact.LaterallyImpactedAcs.Select(l => l.AcId), StringComparer.Ordinal);
            Assert.Empty(directSet.Intersect(lateralSet, StringComparer.Ordinal));

            // No duplicate IDs within Direct or Lateral
            Assert.Equal(directSet.Count, impact.DirectlyImpactedAcIds.Count);
            Assert.Equal(lateralSet.Count, impact.LaterallyImpactedAcs.Count);

            // Selective test filter contract
            var unionSorted = directSet.Union(lateralSet, StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            if (unionSorted.Count == 0)
            {
                Assert.Equal(string.Empty, impact.DotNetTestFilterCommand);
                Assert.Equal(string.Empty, impact.TagList);
            }
            else
            {
                var expectedFilter = $"dotnet test --filter \"{string.Join("|", unionSorted.Select(id => $"AC={id}"))}\"";
                Assert.Equal(expectedFilter, impact.DotNetTestFilterCommand);
                Assert.Equal(string.Join(", ", unionSorted), impact.TagList);
            }
        }, iter: DefaultIterations);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-032")]
    [Trait("REQ", "REQ-CORE-033")]
    [Trait("Category", "PBT")]
    public void ChangeImpactAnalyzer_ChangedAcIsAlwaysInDirectImpact_AndZeroDiffHasEmptyFilter()
    {
        DocumentGenerators.ModifiedAcPairGen().Sample(triple =>
        {
            var (a, b, modifiedAcId) = triple;

            // Modified AC must always be in Direct Impact
            var diff = SpecDiffEngine.Diff(a, b, includeUnchanged: false);
            Assert.Contains(modifiedAcId, diff.Impact.DirectlyImpactedAcIds);
            Assert.DoesNotContain(diff.Impact.LaterallyImpactedAcs, l => l.AcId == modifiedAcId);

            // Zero diff must always produce empty filter
            var zeroDiff = SpecDiffEngine.Diff(a, DocumentGenerators.DeepClone(a), includeUnchanged: false);
            Assert.Equal(string.Empty, zeroDiff.Impact.DotNetTestFilterCommand);
            Assert.Empty(zeroDiff.Impact.DirectlyImpactedAcIds);
            Assert.Empty(zeroDiff.Impact.LaterallyImpactedAcs);
        }, iter: DefaultIterations);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-040")]
    [Trait("REQ", "REQ-CORE-041")]
    [Trait("Category", "PBT")]
    public void StateRoleClassifier_And_StateSpaceExpander_PartitionAllStatesAndExpandExhaustivelyWithoutDuplicates()
    {
        DocumentGenerators.PerturbedDocumentGen().Sample(doc =>
        {
            // REQ-CORE-040: Disjoint partition of all LifecycleState & StateVariable terms
            var expectedStateIds = doc.Glossary
                .Where(t => t.ConceptType is ConceptType.LifecycleState or ConceptType.StateVariable)
                .Select(t => t.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            var roles = StateRoleClassifier.Classify(doc);
            var controlledIds = roles.Where(r => r.Role == StateRole.Controlled).Select(r => r.TermId).ToList();
            var observedIds = roles.Where(r => r.Role == StateRole.Observed).Select(r => r.TermId).ToList();

            Assert.Empty(controlledIds.Intersect(observedIds, StringComparer.Ordinal));
            var classifiedAll = controlledIds.Concat(observedIds).OrderBy(id => id, StringComparer.Ordinal).ToList();
            Assert.Equal(expectedStateIds, classifiedAll);

            // REQ-CORE-041: Exhaustive expansion <= 64 cells has exact row count and zero duplicate input tuples
            var expansions = StateSpaceExpander.ExpandAll(doc);
            foreach (var exp in expansions)
            {
                if (!exp.IsExhaustive)
                {
                    continue;
                }

                Assert.True(exp.TotalStateSpaceSize <= StateSpaceExpander.DefaultMaxCells);
                Assert.Equal(exp.TotalStateSpaceSize, exp.Rows.Count);

                var tupleKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var row in exp.Rows)
                {
                    var obsPart = string.Join(",", exp.RelevantObservedStates.Select(o =>
                        $"{o.TermId}={(row.ObservedStateValues.TryGetValue(o.TermId, out var v) ? v : "")}"));
                    var key = $"{row.EventId}|{row.ControlledStateValue}|{obsPart}";
                    Assert.True(tupleKeys.Add(key), $"Duplicate input tuple detected: {key}");
                }
            }
        }, iter: DefaultIterations);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-054")]
    [Trait("Category", "PBT")]
    public void SpecPacketExporter_OrderInvariance_ShuffledCollectionsProduceIdenticalMarkdownAndJson()
    {
        Gen.Select(DocumentGenerators.PerturbedDocumentGen(), Gen.Int).Sample(pair =>
        {
            var (doc, shuffleSeed) = pair;
            var shuffled = DocumentGenerators.ShuffleAllCollections(doc, shuffleSeed);

            var origArtifact = SpecPacketExporter.ExportCreate(doc);
            var shufArtifact = SpecPacketExporter.ExportCreate(shuffled);

            Assert.Equal(origArtifact.Markdown, shufArtifact.Markdown);
            Assert.Equal(origArtifact.SubgraphJson, shufArtifact.SubgraphJson);
        }, iter: DefaultIterations);
    }
}
