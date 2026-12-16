using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Rendering;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
[Trait("REQ", "REQ-CORE-064")]
public class SysmlGenerationTests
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
    [Trait("REQ", "REQ-CORE-002")]
    public void RequirementDiagramRenderer_DoorLock_RendersSolidDashedProhibitAndManyToManyVerify()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        var mermaid = SysmlRequirementDiagramRenderer.Render(doc);
        var mermaidSecond = SysmlRequirementDiagramRenderer.Render(doc);

        Assert.Equal(mermaid, mermaidSecond);
        Assert.StartsWith("flowchart TB", mermaid);

        // Stereotypes & nodes
        Assert.Contains("«rationale»<br/>RAT-001", mermaid);
        Assert.Contains("«requirement»<br/>REQ-001", mermaid);
        Assert.Contains("«requirement»<br/>REQ-001-1", mermaid);
        Assert.Contains("«prohibit»<br/>REQ-002-1", mermaid);
        Assert.Contains("«prohibit»<br/>REQ-002-2", mermaid);
        Assert.Contains("«verification»<br/>AC-001", mermaid);
        Assert.Contains("«verification»<br/>AC-002", mermaid);

        // Solid USDM containment edges
        Assert.Contains("rat_RAT_001 --> req_REQ_001", mermaid);
        Assert.Contains("req_REQ_001 --> req_REQ_001_1", mermaid);
        Assert.Contains("req_REQ_002 --> req_REQ_002_1", mermaid);

        // Many-to-many «verify» dashed edges from AC-002 to both REQ-002 and REQ-001
        Assert.Contains("ac_AC_002 -. \"«verify»\" .-> req_REQ_002", mermaid);
        Assert.Contains("ac_AC_002 -. \"«verify»\" .-> req_REQ_001", mermaid);

        // Journeys are OFF by default
        Assert.DoesNotContain("jrn_JRN_001", mermaid);
        Assert.DoesNotContain("«test»", mermaid);

        // Warm CUD classDefs & linkStyle for verify edges (#0D9488)
        Assert.Contains("classDef prohibit fill:#FEF2F2,stroke:#DC2626", mermaid);
        Assert.Contains("class req_REQ_002_1,req_REQ_002_2 prohibit;", mermaid);
        Assert.Contains("stroke:#0D9488,stroke-width:1.6px;", mermaid);
    }

    [Fact]
    public void RequirementDiagramRenderer_FilterAndLayerToggles_WorkAsExpected()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        // 1. Collapse atomics
        var highLevel = SysmlRequirementDiagramRenderer.Render(doc, new SysmlRequirementDiagramOptions
        {
            IncludeAtomics = false,
            IncludeVerificationLinks = true,
            IncludeJourneys = false
        });
        Assert.Contains("req_REQ_001", highLevel);
        Assert.DoesNotContain("req_REQ_001_1", highLevel);
        Assert.Contains("ac_AC_001 -. \"«verify»\" .-> req_REQ_001", highLevel);

        // 2. Disable verification links
        var noVerify = SysmlRequirementDiagramRenderer.Render(doc, new SysmlRequirementDiagramOptions
        {
            IncludeAtomics = true,
            IncludeVerificationLinks = false,
            IncludeJourneys = true
        });
        Assert.DoesNotContain("ac_AC_001", noVerify);
        Assert.DoesNotContain("«verify»", noVerify);
        Assert.DoesNotContain("jrn_JRN_001", noVerify);

        // 3. Enable E2E journeys
        var withJourneys = SysmlRequirementDiagramRenderer.Render(doc, new SysmlRequirementDiagramOptions
        {
            IncludeAtomics = true,
            IncludeVerificationLinks = true,
            IncludeJourneys = true
        });
        Assert.Contains("«testCase / E2E»<br/>JRN-001", withJourneys);
        Assert.Contains("ac_AC_001 -. \"«test»\" .-> jrn_JRN_001", withJourneys);
        Assert.Contains("ac_AC_002 -. \"«test»\" .-> jrn_JRN_002", withJourneys);
        Assert.Contains("stroke:#2563EB,stroke-width:1.6px;", withJourneys);

        // 4. Filter to RAT-001
        var filtered = SysmlRequirementDiagramRenderer.Render(doc, new SysmlRequirementDiagramOptions
        {
            RationaleIdFilter = "RAT-001",
            IncludeAtomics = true,
            IncludeVerificationLinks = true,
            IncludeJourneys = false
        });
        Assert.Contains("rat_RAT_001", filtered);
        Assert.Contains("req_REQ_001", filtered);
        Assert.Contains("req_REQ_001_1", filtered);
        Assert.Contains("ac_AC_001 -. \"«verify»\" .-> req_REQ_001", filtered);
        Assert.Contains("ac_AC_002 -. \"«verify»\" .-> req_REQ_001", filtered);
        Assert.DoesNotContain("rat_RAT_002", filtered);
        Assert.DoesNotContain("req_REQ_002", filtered);
        Assert.DoesNotContain("rat_RAT_003", filtered);
    }

    [Fact]
    public void RequirementDiagramRenderer_CrudSample_RendersProhibitAndJourneys()
    {
        var doc = LoadSample("crud-sample.v2.json");

        var mermaid = SysmlRequirementDiagramRenderer.Render(doc, new SysmlRequirementDiagramOptions
        {
            IncludeAtomics = true,
            IncludeVerificationLinks = true,
            IncludeJourneys = true
        });

        Assert.StartsWith("flowchart TB", mermaid);
        Assert.Contains("«prohibit»<br/>REQ-002-1", mermaid);
        Assert.Contains("ac_AC_001 -. \"«verify»\" .-> req_REQ_001", mermaid);
        Assert.Contains("ac_AC_002 -. \"«verify»\" .-> req_REQ_002", mermaid);
        Assert.Contains("ac_AC_001 -. \"«test»\" .-> jrn_JRN_001", mermaid);
        Assert.Contains("ac_AC_002 -. \"«test»\" .-> jrn_JRN_002", mermaid);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    public void RequirementDiagramRenderer_EmptyOrUnmatchedFilter_ReturnsEmptyStringSafely()
    {
        var empty = KnowledgeGraphDocument.CreateEmpty("空プロジェクト");
        Assert.Equal(string.Empty, SysmlRequirementDiagramRenderer.Render(empty));

        var doorLock = LoadSample("doorlock-sample.v2.json");
        var unmatched = SysmlRequirementDiagramRenderer.Render(doorLock, new SysmlRequirementDiagramOptions
        {
            RationaleIdFilter = "RAT-DOES-NOT-EXIST"
        });
        Assert.Equal(string.Empty, unmatched);
    }

    [Fact]
    public void RequirementDiagramRenderer_UnlinkedAc_ConnectsToRationaleWithDeriveEdge()
    {
        var doc = new KnowledgeGraphDocument
        {
            DocumentId = "DOC-DERIVE",
            Title = "未紐づけACテスト",
            Rationales =
            [
                new RationaleNode { Id = "RAT-1", Title = "基本根拠", Description = "説明" }
            ],
            AchievementCriteria =
            [
                new AchievementCriterion
                {
                    Id = "AC-ORPHAN",
                    RationaleId = "RAT-1",
                    Title = "親要求未紐づけのAC",
                    LinkedCompositeIds = []
                }
            ]
        };

        var mermaid = SysmlRequirementDiagramRenderer.Render(doc);

        Assert.Contains("rat_RAT_1 -. \"«derive»\" .-> ac_AC_ORPHAN", mermaid);
        Assert.Contains("linkStyle 0 stroke:#A8A29E,stroke-width:1.6px;", mermaid);
    }

    [Fact]
    public void RequirementDiagramRenderer_EscapesSpecialCharactersAndTruncatesLongTitles()
    {
        var doc = new KnowledgeGraphDocument
        {
            DocumentId = "DOC-ESC",
            Title = "エスケープ検証",
            Rationales =
            [
                new RationaleNode
                {
                    Id = "RAT-1",
                    Title = "括弧(abc)[def]と\"引用\"と<tag>&記号を含む非常に長いタイトル文字列で切り詰め確認"
                }
            ]
        };

        var mermaid = SysmlRequirementDiagramRenderer.Render(doc, new SysmlRequirementDiagramOptions
        {
            MaxTitleLength = 28
        });

        Assert.DoesNotContain("<tag>", mermaid);
        Assert.Contains("&lt;tag&gt;", mermaid);
        Assert.Contains("&quot;引用&quot;", mermaid);
        Assert.Contains("&amp;", mermaid);
        Assert.Contains("…", mermaid);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-002")]
    public void SysmlV2Exporter_DoorLock_FullScope_ExportsAllSectionsDeterministically()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        var sysml = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);
        var sysmlSecond = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);

        Assert.Equal(sysml, sysmlSecond);

        // Package header
        Assert.Contains("package DOC_DOORLOCK_001 {", sysml);
        Assert.Contains("DOC-DOORLOCK-001, Schema 2.2", sysml);

        // Glossary types
        Assert.Contains("part def TERM_SYS_001 {", sysml);
        Assert.Contains("part def TERM_ACT_001 {", sysml);
        Assert.Contains("item def TERM_EVT_001;", sysml);
        Assert.Contains("attribute def TERM_SV_001;", sysml);

        // Rationales & Requirements (English EARS doc comments)
        Assert.Contains("concern def RAT_001 {", sysml);
        Assert.Contains("requirement <'REQ-001'> REQ_001 {", sysml);
        Assert.Contains("requirement <'REQ-001-1'> REQ_001_1 {", sysml);
        Assert.Contains("[Normal] While DoorAjarState is Closed, when Driver triggers LockSwitchPressed, the DoorLockECU shall immediately lock DoorLockState from Unlocked to Locked.", sysml);
        Assert.Contains("requirement <'REQ-002-1'> REQ_002_1 {", sysml);
        Assert.Contains("[Prohibit] While DoorAjarState is Ajar, the DoorLockECU shall immediately interlock lock on DoorLockState.", sysml);

        // Many-to-many Verification objective
        Assert.Contains("verification <'AC-002'> AC_002 {", sysml);
        Assert.Contains("verify REQ_002;", sysml);
        Assert.Contains("verify REQ_001;", sysml);

        // FSM state def, transitions, and explicit prohibit/interlock annotations
        Assert.Contains("state def TERM_LC_001 {", sysml);
        Assert.Contains("entry; then Unlocked;", sysml);
        Assert.Contains("state Unlocked;", sysml);
        Assert.Contains("state Locked;", sysml);
        Assert.Contains("transition t_001", sysml);
        Assert.Contains("first Unlocked", sysml);
        Assert.Contains("accept TERM_EVT_001", sysml);
        Assert.Contains("then Locked;", sysml);
        Assert.Contains("[PROHIBIT / INTERLOCK]", sysml);
        Assert.Contains("REQ-002-1", sysml);
        Assert.Contains("REQ-002-2", sysml);
    }

    [Fact]
    public void SysmlV2Exporter_Scopes_FilterSectionsProperly()
    {
        var doc = LoadSample("doorlock-sample.v2.json");

        var reqOnly = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.RequirementsOnly);
        Assert.Contains("requirement <'REQ-001'> REQ_001 {", reqOnly);
        Assert.Contains("verification <'AC-001'> AC_001 {", reqOnly);
        Assert.DoesNotContain("state def TERM_LC_001", reqOnly);
        Assert.DoesNotContain("transition t_001", reqOnly);

        var fsmOnly = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.StateMachinesOnly);
        Assert.Contains("item def TERM_EVT_001;", fsmOnly);
        Assert.Contains("attribute def TERM_SV_001;", fsmOnly);
        Assert.Contains("state def TERM_LC_001 {", fsmOnly);
        Assert.Contains("transition t_001", fsmOnly);
        Assert.DoesNotContain("requirement <'REQ-001'>", fsmOnly);
        Assert.DoesNotContain("verification <'AC-001'>", fsmOnly);
    }

    [Fact]
    public void SysmlV2Exporter_CrudSample_ExportsScreenStateMachineAndVerification()
    {
        var doc = LoadSample("crud-sample.v2.json");

        var sysml = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);

        Assert.Contains("package DOC_CRUD_001 {", sysml);
        Assert.Contains("state def TERM_LC_001 {", sysml);
        Assert.Contains("entry; then List;", sysml);
        Assert.Contains("state List;", sysml);
        Assert.Contains("state Create;", sysml);
        Assert.Contains("state Detail;", sysml);
        Assert.Contains("state Edit;", sysml);
        Assert.Contains("transition t_006", sysml);
        Assert.Contains("verification <'AC-001'> AC_001 {", sysml);
        Assert.Contains("verification <'AC-002'> AC_002 {", sysml);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-003")]
    public void SysmlV2Exporter_EmptyDocument_GeneratesValidPackageWithoutErrors()
    {
        var empty = KnowledgeGraphDocument.CreateEmpty("空プロジェクト");
        empty.DocumentId = string.Empty;

        foreach (var scope in Enum.GetValues<SysmlV2ExportScope>())
        {
            var sysml = SysmlV2Exporter.Export(empty, scope);
            Assert.Contains("package ReqPipelineProject {", sysml);
            Assert.Contains("No model elements defined in this scope.", sysml);
            Assert.EndsWith("}" + Environment.NewLine, sysml);
        }
    }

    [Fact]
    public void SysmlV2Exporter_SanitizesIdentifiersEscapesCommentsAndHandlesNullTriggerEvent()
    {
        var doc = new KnowledgeGraphDocument
        {
            SchemaVersion = "2.1",
            DocumentId = "123-特殊!ID",
            Title = "コメント終端 */ と /* を含むタイトル",
            Description = "説明文 /* nested */ テスト",
            Glossary =
            [
                new ApprovedGlossaryTerm
                {
                    Id = "LC-JP",
                    CanonicalName = "JapaneseState",
                    DisplayName = "日本語状態",
                    ConceptType = ConceptType.LifecycleState,
                    LogicalType = new LogicalTypeDefinition
                    {
                        Kind = LogicalTypeKind.Enum,
                        AllowedValues = ["全閉", "1段階目", "全開"]
                    }
                }
            ],
            BehaviorCatalog = KnowledgeGraphDocument.CreateDefaultCrudBehaviors(),
            Requirements =
            [
                new CanonicalRequirementNode
                {
                    Id = "REQ-'1'",
                    Title = "親要求 */ テスト",
                    NodeKind = RequirementNodeKind.Composite
                },
                new CanonicalRequirementNode
                {
                    Id = "REQ-'1'-1",
                    Title = "イベント無し自動遷移",
                    NodeKind = RequirementNodeKind.Atomic,
                    ParentRequirementId = "REQ-'1'",
                    EarsPattern = EarsEntryPattern.StateDriven,
                    TriggerEventRef = null, // State-driven transition without event!
                    Behavior = new BehaviorNode
                    {
                        BehaviorDefRef = "BEH-TRANSITION",
                        TargetTermRef = "LC-JP",
                        FromValue = "全閉",
                        ToValue = "1段階目"
                    }
                }
            ]
        };

        var sysml = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);

        // Digit-leading package identifier gets N_ prefix
        Assert.Contains("package N_123_ID {", sysml);

        // Comments never contain unescaped */ inside doc text
        Assert.DoesNotContain("コメント終端 */", sysml);
        Assert.Contains("コメント終端 * /", sysml);

        // Short name escapes single quotes
        Assert.Contains("requirement <'REQ-\\'1\\''>", sysml);

        // Japanese-only and digit-leading state values are safely sanitized
        Assert.Contains("entry; then State_1;", sysml);
        Assert.Contains("state State_1; /* 全閉 */", sysml);
        Assert.Contains("state S_1; /* 1段階目 */", sysml);
        Assert.Contains("state State_3; /* 全開 */", sysml);

        // TriggerEventRef == null omits 'accept' completely
        Assert.Contains("transition t_001", sysml);
        Assert.Contains("first State_1", sysml);
        Assert.Contains("then S_1;", sysml);
        Assert.DoesNotContain("accept ;", sysml);
        Assert.DoesNotContain("accept ", sysml);
    }
}
