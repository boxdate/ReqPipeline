using ReqPipeline.Core.Diff;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Export;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

public class CoreAdversarialTests
{
    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    [Trait("Category", "Adversarial")]
    public void AllEngines_EmptyDocument_CompletesWithoutUnhandledException()
    {
        var empty = KnowledgeGraphDocument.CreateEmpty("Empty Adversarial Doc");

        var diagnostics = GraphLinter.Lint(empty);
        var diff = SpecDiffEngine.Diff(empty, DocumentGenerators.DeepClone(empty));
        var roles = StateRoleClassifier.Classify(empty);
        var expansions = StateSpaceExpander.ExpandAll(empty);
        var createPacket = SpecPacketExporter.ExportCreate(empty);
        var deltaPacket = SpecPacketExporter.ExportDelta(empty, DocumentGenerators.DeepClone(empty));

        Assert.NotNull(diagnostics);
        Assert.Empty(diff.Entities);
        Assert.Empty(roles);
        Assert.Empty(expansions);
        Assert.NotEmpty(createPacket.Markdown);
        Assert.NotEmpty(deltaPacket.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    [Trait("Category", "Adversarial")]
    public void AllEngines_DuplicateIds_CompletesWithoutUnhandledException()
    {
        var doc = DocumentGenerators.CloneDoorLock();

        // Inject duplicate IDs across every collection
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-LC-001",
            CanonicalName = "DoorLockStateDuplicate",
            ConceptType = ConceptType.LifecycleState,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["Unlocked", "Locked"]
            }
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SV-001",
            CanonicalName = "DoorAjarStateDuplicate",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = ["Closed", "Ajar"]
            }
        });
        doc.BehaviorCatalog.Add(new BehaviorDefinition
        {
            BehaviorDefId = "BEH-LOCK",
            CanonicalLabel = "lock-dup",
            Effect = SemanticEffect.MutateState
        });
        doc.Rationales.Add(new RationaleNode
        {
            Id = "RAT-001",
            Title = "Dup Rationale"
        });
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-001-1",
            Title = "Dup Atomic Req",
            NodeKind = RequirementNodeKind.Atomic,
            SubjectSystemRef = "TERM-SYS-001"
        });
        doc.Journeys.Add(new UserJourney
        {
            Id = "JRN-001",
            Title = "Dup Journey"
        });
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-001",
            Title = "Dup AC"
        });

        var diagnostics = GraphLinter.Lint(doc);
        var diff = SpecDiffEngine.Diff(DocumentGenerators.CloneDoorLock(), doc);
        var roles = StateRoleClassifier.Classify(doc);
        var expansions = StateSpaceExpander.ExpandAll(doc);
        var createPacket = SpecPacketExporter.ExportCreate(doc);
        var deltaPacket = SpecPacketExporter.ExportDelta(DocumentGenerators.CloneDoorLock(), doc);

        Assert.NotNull(diagnostics);
        Assert.NotNull(diff);
        Assert.NotNull(roles);
        Assert.NotNull(expansions);
        Assert.NotEmpty(createPacket.Markdown);
        Assert.NotEmpty(deltaPacket.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    [Trait("Category", "Adversarial")]
    public void AllEngines_DanglingReferences_CompletesWithoutUnhandledException()
    {
        var doc = DocumentGenerators.CloneDoorLock();

        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-DANGLING",
            Title = "Dangling Req",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-NONEXISTENT-PARENT",
            RationaleRefs = ["RAT-NONEXISTENT"],
            SubjectSystemRef = "TERM-NONEXISTENT-SYS",
            ActorRef = "TERM-NONEXISTENT-ACT",
            TriggerEventRef = "TERM-NONEXISTENT-EVT",
            Preconditions =
            [
                new PreconditionClause
                {
                    StateTermRef = "TERM-NONEXISTENT-STATE",
                    Operator = ComparisonOperator.EQ,
                    ExpectedValues = ["PhantomValue"]
                }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-NONEXISTENT",
                TargetTermRef = "TERM-NONEXISTENT-TARGET",
                FromValue = "GhostFrom",
                ToValue = "GhostTo"
            }
        });

        doc.Journeys.Add(new UserJourney
        {
            Id = "JRN-DANGLING",
            Title = "Dangling Journey",
            InitialStates = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["TERM-NONEXISTENT-STATE"] = "Unknown"
            },
            Steps =
            [
                new JourneyStep
                {
                    StepId = "S1",
                    RequirementRef = "REQ-NONEXISTENT",
                    UserAction = "Trigger ghost"
                }
            ]
        });

        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-DANGLING",
            Title = "Dangling AC",
            RationaleId = "RAT-NONEXISTENT",
            LinkedCompositeIds = ["REQ-NONEXISTENT-COMP"],
            LinkedJourneyIds = ["JRN-NONEXISTENT"]
        });

        var diagnostics = GraphLinter.Lint(doc);
        var diff = SpecDiffEngine.Diff(DocumentGenerators.CloneDoorLock(), doc);
        var expansions = StateSpaceExpander.ExpandAll(doc);
        var createPacket = SpecPacketExporter.ExportCreate(doc);
        var deltaPacket = SpecPacketExporter.ExportDelta(DocumentGenerators.CloneDoorLock(), doc);

        Assert.Contains(diagnostics, d => d.Severity == LintSeverity.Error);
        Assert.NotNull(diff);
        Assert.NotNull(expansions);
        Assert.NotEmpty(createPacket.Markdown);
        Assert.NotEmpty(deltaPacket.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    [Trait("Category", "Adversarial")]
    public void AllEngines_CyclicParentRequirementId_CompletesWithoutStackOverflowOrInfiniteLoop()
    {
        var doc = DocumentGenerators.CloneDoorLock();

        // 2-node cycle: REQ-CYC-A <-> REQ-CYC-B
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-CYC-A",
            Title = "Cycle A",
            NodeKind = RequirementNodeKind.Composite,
            ParentRequirementId = "REQ-CYC-B",
            SubjectSystemRef = "TERM-SYS-001"
        });
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-CYC-B",
            Title = "Cycle B",
            NodeKind = RequirementNodeKind.Composite,
            ParentRequirementId = "REQ-CYC-A",
            SubjectSystemRef = "TERM-SYS-001"
        });
        // Self-cycle: REQ-CYC-SELF -> REQ-CYC-SELF
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-CYC-SELF",
            Title = "Self Cycle",
            NodeKind = RequirementNodeKind.Composite,
            ParentRequirementId = "REQ-CYC-SELF",
            SubjectSystemRef = "TERM-SYS-001"
        });
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-CYC",
            Title = "Cyclic AC",
            LinkedCompositeIds = ["REQ-CYC-A", "REQ-CYC-SELF"]
        });

        var diagnostics = GraphLinter.Lint(doc);
        var diff = SpecDiffEngine.Diff(DocumentGenerators.CloneDoorLock(), doc);
        var expansions = StateSpaceExpander.ExpandAll(doc);
        var createPacket = SpecPacketExporter.ExportCreate(doc);
        var deltaPacket = SpecPacketExporter.ExportDelta(DocumentGenerators.CloneDoorLock(), doc);

        Assert.NotNull(diagnostics);
        Assert.NotNull(diff);
        Assert.NotNull(expansions);
        Assert.NotEmpty(createPacket.Markdown);
        Assert.NotEmpty(deltaPacket.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-042")]
    [Trait("Category", "Adversarial")]
    public void StateSpaceExpander_Exact64And65CellBoundary_ExpandsAt64AndFallsBackAt65()
    {
        // 64 cells: 4 controlled values x 8 observed values x 2 events = 64
        var doc64 = BuildStateSpaceDoc(controlledValues: 4, observedValueCounts: [8], eventCount: 2);
        var res64 = Assert.Single(StateSpaceExpander.ExpandAll(doc64));
        Assert.Equal(64, res64.TotalStateSpaceSize);
        Assert.True(res64.IsExhaustive);
        Assert.Equal(64, res64.Rows.Count);

        // 65 cells: 5 controlled values x 13 observed values x 1 event = 65
        var doc65 = BuildStateSpaceDoc(controlledValues: 5, observedValueCounts: [13], eventCount: 1);
        var res65 = Assert.Single(StateSpaceExpander.ExpandAll(doc65));
        Assert.Equal(65, res65.TotalStateSpaceSize);
        Assert.False(res65.IsExhaustive);
        Assert.Empty(res65.Rows);
        Assert.NotEmpty(res65.CompactSlice);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-042")]
    [Trait("Category", "Adversarial")]
    public void StateSpaceExpander_ExceedingLongMaxValue_FallsBackSafelyWithoutOverflowException()
    {
        // 2 controlled * 10^20 observed * 1 event > long.MaxValue (~9.22e18)
        var observedCounts = Enumerable.Repeat(10, 20).ToArray();
        var hugeDoc = BuildStateSpaceDoc(controlledValues: 2, observedValueCounts: observedCounts, eventCount: 1);

        var res = Assert.Single(StateSpaceExpander.ExpandAll(hugeDoc));
        Assert.False(res.IsExhaustive);
        Assert.Empty(res.Rows);
        Assert.NotEmpty(res.CompactSlice);
        Assert.True(res.TotalStateSpaceSize > StateSpaceExpander.DefaultMaxCells);

        // SpecPacketExporter must also handle this gracefully without throwing
        var packet = SpecPacketExporter.ExportCreate(hugeDoc);
        Assert.Contains("State Transition Slice (FSM) fallback", packet.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-054")]
    [Trait("Category", "Adversarial")]
    public void SpecPacketExporter_MarkdownSpecialCharsAndJapanese_PreservesTableColumnStructure()
    {
        // Test both exhaustive truth table and compact FSM slice fallback with adversarial strings
        var docExhaustive = BuildSpecialCharsDoc(forceFallback: false);
        var artifactExhaustive = SpecPacketExporter.ExportCreate(docExhaustive);
        AssertAllMarkdownTablesWellFormed(artifactExhaustive.Markdown);

        var docFallback = BuildSpecialCharsDoc(forceFallback: true);
        var artifactFallback = SpecPacketExporter.ExportCreate(docFallback);
        Assert.Contains("State Transition Slice (FSM) fallback", artifactFallback.Markdown);
        AssertAllMarkdownTablesWellFormed(artifactFallback.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-054")]
    [Trait("Category", "Adversarial")]
    public void SpecPacketExporter_DuplicateEventCanonicalNamesInShuffledOrder_ProducesIdenticalMarkdownAndJson()
    {
        // Regression for seed 46wroOfjUlb2: two event terms sharing the same CanonicalName
        // must deterministically flag the lexicographically larger TermId (TERM-EVT-P865) as LINT-009
        // regardless of Glossary array order.
        var docOrderA = DocumentGenerators.CloneDoorLock();
        docOrderA.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-P598",
            CanonicalName = "PerturbEvent42",
            DisplayName = "Perturb Event",
            ConceptType = ConceptType.Event
        });
        docOrderA.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-P865",
            CanonicalName = "PerturbEvent42",
            DisplayName = "Perturb Event",
            ConceptType = ConceptType.Event
        });

        var docOrderB = DocumentGenerators.CloneDoorLock();
        docOrderB.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-P865",
            CanonicalName = "PerturbEvent42",
            DisplayName = "Perturb Event",
            ConceptType = ConceptType.Event
        });
        docOrderB.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-P598",
            CanonicalName = "PerturbEvent42",
            DisplayName = "Perturb Event",
            ConceptType = ConceptType.Event
        });

        var shuffled = DocumentGenerators.ShuffleAllCollections(docOrderA, seed: 8);

        var artifactA = SpecPacketExporter.ExportCreate(docOrderA);
        var artifactB = SpecPacketExporter.ExportCreate(docOrderB);
        var artifactShuffled = SpecPacketExporter.ExportCreate(shuffled);

        Assert.Equal(artifactA.Markdown, artifactB.Markdown);
        Assert.Equal(artifactA.SubgraphJson, artifactB.SubgraphJson);
        Assert.Equal(artifactA.Markdown, artifactShuffled.Markdown);
        Assert.Equal(artifactA.SubgraphJson, artifactShuffled.SubgraphJson);

        Assert.Contains("`LINT-009` (`TERM-EVT-P865`)", artifactA.Markdown);
        Assert.DoesNotContain("`LINT-009` (`TERM-EVT-P598`)", artifactA.Markdown);
    }

    private static void AssertAllMarkdownTablesWellFormed(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var inTable = false;
        var expectedColumns = 0;
        var tableCount = 0;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith("|", StringComparison.Ordinal) && line.EndsWith("|", StringComparison.Ordinal))
            {
                var unescapedPipes = CountUnescapedPipes(line);
                if (!inTable)
                {
                    inTable = true;
                    expectedColumns = unescapedPipes;
                    tableCount++;
                    Assert.True(expectedColumns >= 3, $"Table header at line {i + 1} has too few pipes: {line}");
                }
                else
                {
                    Assert.Equal(expectedColumns, unescapedPipes);
                }
            }
            else
            {
                if (inTable && !string.IsNullOrWhiteSpace(line) && !line.StartsWith("#", StringComparison.Ordinal) && !line.StartsWith("*", StringComparison.Ordinal) && !line.StartsWith("-", StringComparison.Ordinal))
                {
                    Assert.Fail($"Table row appears broken across newline at line {i + 1}: '{line}'");
                }
                inTable = false;
                expectedColumns = 0;
            }
        }

        Assert.True(tableCount >= 1, "Expected at least one Markdown table in exported Spec Packet.");
    }

    private static int CountUnescapedPipes(string line)
    {
        var count = 0;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '|' && (i == 0 || line[i - 1] != '\\'))
            {
                count++;
            }
        }
        return count;
    }

    private static KnowledgeGraphDocument BuildStateSpaceDoc(
        int controlledValues,
        int[] observedValueCounts,
        int eventCount)
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("StateSpace Boundary Test", includeDefaultCrudBehaviors: true);
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SYS-1",
            CanonicalName = "TestSystem",
            ConceptType = ConceptType.System
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-CTRL-1",
            CanonicalName = "CtrlState",
            ConceptType = ConceptType.LifecycleState,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = Enumerable.Range(0, controlledValues).Select(i => $"C{i}").ToList()
            }
        });

        var preconditions = new List<PreconditionClause>();
        for (var o = 0; o < observedValueCounts.Length; o++)
        {
            var obsId = $"TERM-OBS-{o:D3}";
            doc.Glossary.Add(new ApprovedGlossaryTerm
            {
                Id = obsId,
                CanonicalName = $"ObsState{o}",
                ConceptType = ConceptType.StateVariable,
                LogicalType = new LogicalTypeDefinition
                {
                    Kind = LogicalTypeKind.Enum,
                    AllowedValues = Enumerable.Range(0, observedValueCounts[o]).Select(i => $"V{i}").ToList()
                }
            });
            preconditions.Add(new PreconditionClause
            {
                StateTermRef = obsId,
                Operator = ComparisonOperator.EQ,
                ExpectedValues = ["V0"]
            });
        }

        for (var e = 0; e < eventCount; e++)
        {
            var evtId = $"TERM-EVT-{e:D3}";
            doc.Glossary.Add(new ApprovedGlossaryTerm
            {
                Id = evtId,
                CanonicalName = $"Evt{e}",
                ConceptType = ConceptType.Event
            });
            doc.Requirements.Add(new CanonicalRequirementNode
            {
                Id = $"REQ-TR-{e:D3}",
                Title = $"Transition {e}",
                NodeKind = RequirementNodeKind.Atomic,
                EarsPattern = EarsEntryPattern.EventDriven,
                SubjectSystemRef = "TERM-SYS-1",
                TriggerEventRef = evtId,
                Preconditions = e == 0 ? preconditions : [],
                Behavior = new BehaviorNode
                {
                    BehaviorDefRef = "BEH-TRANSITION",
                    TargetTermRef = "TERM-CTRL-1",
                    FromValue = "C0",
                    ToValue = "C1",
                    Timing = TimingKind.IMMEDIATE
                }
            });
        }

        return doc;
    }

    private static KnowledgeGraphDocument BuildSpecialCharsDoc(bool forceFallback)
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("特殊文字|テスト\n`Doc`", includeDefaultCrudBehaviors: true);
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-SYS-1",
            CanonicalName = "制御システム|A\n`Sys`",
            ConceptType = ConceptType.System
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-CTRL-1",
            CanonicalName = "施錠状態|Lock\n`State`",
            ConceptType = ConceptType.LifecycleState,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = forceFallback
                    ? Enumerable.Range(0, 10).Select(i => $"状態|{i}\n`val`").ToList()
                    : ["解錠|Open\n`0`", "施錠|Lock\n`1`"]
            }
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-OBS-1",
            CanonicalName = "扉センサ|Sensor\n`Obs`",
            ConceptType = ConceptType.StateVariable,
            LogicalType = new LogicalTypeDefinition
            {
                Kind = LogicalTypeKind.Enum,
                AllowedValues = forceFallback
                    ? Enumerable.Range(0, 10).Select(i => $"検知|{i}\n`obs`").ToList()
                    : ["閉|Closed\n`C`", "開|Ajar\n`A`"]
            }
        });
        doc.Glossary.Add(new ApprovedGlossaryTerm
        {
            Id = "TERM-EVT-1",
            CanonicalName = "操作イベント|Press\n`Evt`",
            ConceptType = ConceptType.Event
        });

        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-SP-1",
            Title = "施錠要求|タイトル\n`REQ`",
            NodeKind = RequirementNodeKind.Atomic,
            EarsPattern = EarsEntryPattern.EventDriven,
            SubjectSystemRef = "TERM-SYS-1",
            TriggerEventRef = "TERM-EVT-1",
            Preconditions =
            [
                new PreconditionClause
                {
                    StateTermRef = "TERM-OBS-1",
                    Operator = ComparisonOperator.IN,
                    ExpectedValues = forceFallback ? ["検知|0\n`obs`", "検知|1\n`obs`"] : ["閉|Closed\n`C`"]
                }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-TRANSITION",
                TargetTermRef = "TERM-CTRL-1",
                FromValue = forceFallback ? "状態|0\n`val`" : "解錠|Open\n`0`",
                ToValue = forceFallback ? "状態|1\n`val`" : "施錠|Lock\n`1`",
                Timing = TimingKind.IMMEDIATE
            }
        });

        return doc;
    }
}
