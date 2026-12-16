using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Rendering;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
public class V2CrudSampleAndRenderingTests
{
    private static string GetSamplePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", "crud-sample.v2.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate samples/crud-sample.v2.json from test output directory.");
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-001")]
    public void CrudSampleJson_DeserializesAndRoundTripsWithStringEnums()
    {
        var rawJson = File.ReadAllText(GetSamplePath());
        var doc = KnowledgeGraphDocument.FromJson(rawJson);

        Assert.Equal("2.2", doc.SchemaVersion);
        Assert.Equal("en", doc.Language);
        Assert.Equal("DOC-CRUD-001", doc.DocumentId);
        Assert.Equal(2, doc.Rationales.Count);
        Assert.Equal(15, doc.Glossary.Count);
        Assert.Equal(6, doc.BehaviorCatalog.Count);
        Assert.Equal(11, doc.Requirements.Count);
        Assert.Equal(2, doc.Journeys.Count);
        Assert.Equal(2, doc.AchievementCriteria.Count);

        var serialized = doc.ToJson();
        Assert.Contains("\"conceptType\": \"LifecycleState\"", serialized);
        Assert.Contains("\"earsPattern\": \"EventDriven\"", serialized);
        Assert.Contains("\"earsPattern\": \"UnwantedBehavior\"", serialized);
        Assert.Contains("\"effect\": \"MutateState\"", serialized);
        Assert.Contains("\"behaviorDefRef\": \"BEH-TRANSITION\"", serialized);
        Assert.Contains("\"behaviorDefRef\": \"BEH-PROHIBIT\"", serialized);
        Assert.Contains("\"prohibitedBehaviorDefRef\": \"BEH-DELETE\"", serialized);
        Assert.Contains("\"timing\": \"IMMEDIATE\"", serialized);

        var roundTripped = KnowledgeGraphDocument.FromJson(serialized);
        Assert.Equal(doc.BehaviorCatalog.Count, roundTripped.BehaviorCatalog.Count);
        Assert.Equal(doc.Requirements.Count, roundTripped.Requirements.Count);
        Assert.Equal(doc.Journeys.Count, roundTripped.Journeys.Count);
        Assert.Equal(doc.AchievementCriteria.Count, roundTripped.AchievementCriteria.Count);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-011")]
    public void CrudSampleJson_PassesGraphLinterWithZeroErrors()
    {
        var doc = KnowledgeGraphDocument.FromJson(File.ReadAllText(GetSamplePath()));

        var diagnostics = GraphLinter.Lint(doc);

        Assert.DoesNotContain(diagnostics, d => d.Severity == LintSeverity.Error);
        Assert.Empty(diagnostics);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-060")]
    public void CrudSampleJson_RendersExpectedEnglishUsdmMarkdownHierarchy()
    {
        var doc = KnowledgeGraphDocument.FromJson(File.ReadAllText(GetSamplePath()));

        var markdown = UsdmMarkdownRenderer.Render(doc);

        Assert.Contains("# Customer Management CRUD Service", markdown);
        Assert.Contains("## [RAT-001] Centralized Customer Management and Workflow Efficiency", markdown);
        Assert.Contains("> **Rationale:**", markdown);
        Assert.Contains("> **Stakeholder:** Sales Operations", markdown);
        Assert.Contains("### [REQ-001] Customer Registration, Listing, Detail, and Edit Workflow", markdown);
        Assert.Contains("1. **[REQ-001-1] Create Customer Record** (`EventDriven`): When User triggers CustomerCreateRequested, the CustomerManagementSystem shall immediately create Customer.", markdown);
        Assert.Contains("2. **[REQ-001-2] Display Customer List** (`EventDriven`): When User triggers CustomerListViewRequested, the CustomerManagementSystem shall display CustomerList.", markdown);
        Assert.Contains("3. **[REQ-001-3] Navigate to Customer Detail Screen** (`EventDriven`): While ScreenState is List, when User triggers CustomerSelected, the CustomerManagementSystem shall transition ScreenState from List to Detail.", markdown);
        Assert.Contains("## [RAT-002] Deletion Protection and Role-Based Access Control", markdown);
        Assert.Contains("### [REQ-002] Prevent Customer Deletion by Non-Admin Users", markdown);
        Assert.Contains("1. **[REQ-002-1] Prohibit Non-Admin Customer Deletion** (`UnwantedBehavior`): If UserRole is not Admin and User triggers CustomerDeleteRequested, then the CustomerManagementSystem shall prohibit delete on Customer.", markdown);
        Assert.DoesNotContain("*Canonical EARS:*", markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-060")]
    public void JapaneseDocument_RendersJapaneseEarsAndUsdmMarkdownRegression()
    {
        var doc = new KnowledgeGraphDocument
        {
            SchemaVersion = "2.2",
            DocumentId = "DOC-JA-REGRESSION",
            Title = "顧客管理CRUDアプリケーション要件仕様",
            Language = "ja",
            Rationales =
            [
                new RationaleNode
                {
                    Id = "RAT-001",
                    Title = "顧客情報の一元管理と業務効率化",
                    Description = "営業およびサポート担当者が最新の顧客情報を迅速に登録・閲覧・詳細確認できるようにする。",
                    Stakeholder = "営業部門"
                }
            ],
            Glossary =
            [
                new ApprovedGlossaryTerm { Id = "TERM-SYS-001", CanonicalName = "CustomerManagementSystem", DisplayName = "顧客管理システム", ConceptType = ConceptType.System },
                new ApprovedGlossaryTerm { Id = "TERM-ACT-001", CanonicalName = "User", DisplayName = "利用者", ConceptType = ConceptType.Actor },
                new ApprovedGlossaryTerm { Id = "TERM-OBJ-001", CanonicalName = "Customer", DisplayName = "顧客", ConceptType = ConceptType.DomainObject },
                new ApprovedGlossaryTerm { Id = "TERM-EVT-001", CanonicalName = "CustomerCreateRequested", DisplayName = "顧客登録要求", ConceptType = ConceptType.Event },
                new ApprovedGlossaryTerm { Id = "TERM-EVT-004", CanonicalName = "CustomerDeleteRequested", DisplayName = "顧客削除要求", ConceptType = ConceptType.Event },
                new ApprovedGlossaryTerm
                {
                    Id = "TERM-SV-001",
                    CanonicalName = "UserRole",
                    DisplayName = "ユーザーロール",
                    ConceptType = ConceptType.StateVariable,
                    LogicalType = new LogicalTypeDefinition
                    {
                        Kind = LogicalTypeKind.Enum,
                        AllowedValues = ["Admin", "Member"],
                        ValueLabels = new Dictionary<string, string> { ["Admin"] = "管理者", ["Member"] = "一般メンバー" }
                    }
                }
            ],
            BehaviorCatalog = KnowledgeGraphDocument.CreateDefaultCrudBehaviors(),
            Requirements =
            [
                new CanonicalRequirementNode
                {
                    Id = "REQ-001",
                    Title = "顧客操作",
                    NodeKind = RequirementNodeKind.Composite,
                    RationaleRefs = ["RAT-001"],
                    SubjectSystemRef = "TERM-SYS-001"
                },
                new CanonicalRequirementNode
                {
                    Id = "REQ-001-1",
                    Title = "顧客の新規作成",
                    NodeKind = RequirementNodeKind.Atomic,
                    ParentRequirementId = "REQ-001",
                    RationaleRefs = ["RAT-001"],
                    EarsPattern = EarsEntryPattern.EventDriven,
                    SubjectSystemRef = "TERM-SYS-001",
                    ActorRef = "TERM-ACT-001",
                    TriggerEventRef = "TERM-EVT-001",
                    Behavior = new BehaviorNode
                    {
                        BehaviorDefRef = "BEH-CREATE",
                        TargetTermRef = "TERM-OBJ-001",
                        Timing = TimingKind.IMMEDIATE
                    }
                },
                new CanonicalRequirementNode
                {
                    Id = "REQ-002-1",
                    Title = "管理者以外の顧客削除禁止",
                    NodeKind = RequirementNodeKind.Atomic,
                    ParentRequirementId = "REQ-001",
                    RationaleRefs = ["RAT-001"],
                    EarsPattern = EarsEntryPattern.UnwantedBehavior,
                    SubjectSystemRef = "TERM-SYS-001",
                    ActorRef = "TERM-ACT-001",
                    TriggerEventRef = "TERM-EVT-004",
                    Preconditions =
                    [
                        new PreconditionClause { StateTermRef = "TERM-SV-001", Operator = ComparisonOperator.NEQ, ExpectedValues = ["Admin"] }
                    ],
                    Behavior = new BehaviorNode
                    {
                        BehaviorDefRef = "BEH-PROHIBIT",
                        TargetTermRef = "TERM-OBJ-001",
                        ProhibitedBehaviorDefRef = "BEH-DELETE"
                    }
                }
            ]
        };

        var reqById = doc.Requirements.ToDictionary(r => r.Id);
        Assert.Equal(
            "利用者による顧客登録要求が発生したとき、顧客管理システムは、即座に顧客を作成すること。",
            RequirementRenderer.Render(doc, reqById["REQ-001-1"]));
        Assert.Equal(
            "もしユーザーロールが管理者以外であり、利用者による顧客削除要求が発生したならば、顧客管理システムは、顧客の削除を禁止すること。",
            RequirementRenderer.Render(doc, reqById["REQ-002-1"]));

        var markdown = UsdmMarkdownRenderer.Render(doc);
        Assert.Contains("> **理由 (Rationale):**", markdown);
        Assert.Contains("1. **[REQ-001-1] 顧客の新規作成** (`EventDriven`): 利用者による顧客登録要求が発生したとき、顧客管理システムは、即座に顧客を作成すること。", markdown);
        Assert.Contains("*Canonical EARS:* `When User triggers CustomerCreateRequested, the CustomerManagementSystem shall immediately create Customer.`", markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-060")]
    public void CrudSampleJson_RendersExpectedEnglishEarsSentences()
    {
        var doc = KnowledgeGraphDocument.FromJson(File.ReadAllText(GetSamplePath()));
        var reqById = doc.Requirements.ToDictionary(r => r.Id);

        Assert.Equal(
            "When User triggers CustomerCreateRequested, the CustomerManagementSystem shall immediately create Customer.",
            EnglishRequirementRenderer.Render(reqById["REQ-001-1"], doc.Glossary, doc.EscapeRecords, doc.BehaviorCatalog));

        Assert.Equal(
            "When User triggers CustomerListViewRequested, the CustomerManagementSystem shall display CustomerList.",
            EnglishRequirementRenderer.Render(reqById["REQ-001-2"], doc.Glossary, doc.EscapeRecords, doc.BehaviorCatalog));

        Assert.Equal(
            "While ScreenState is List, when User triggers CustomerSelected, the CustomerManagementSystem shall transition ScreenState from List to Detail.",
            EnglishRequirementRenderer.Render(reqById["REQ-001-3"], doc.Glossary, doc.EscapeRecords, doc.BehaviorCatalog));

        Assert.Equal(
            "If UserRole is not Admin and User triggers CustomerDeleteRequested, then the CustomerManagementSystem shall prohibit delete on Customer.",
            EnglishRequirementRenderer.Render(reqById["REQ-002-1"], doc.Glossary, doc.EscapeRecords, doc.BehaviorCatalog));
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-060")]
    public void JapaneseRequirementRenderer_SupportsAllFiveEarsPatternsAndBehaviors()
    {
        var glossary = new List<ApprovedGlossaryTerm>
        {
            new() { Id = "SYS", CanonicalName = "注文システム", ConceptType = ConceptType.System },
            new() { Id = "OBJ", CanonicalName = "注文", ConceptType = ConceptType.DomainObject },
            new()
            {
                Id = "SV-MAINT",
                CanonicalName = "メンテナンスモード",
                ConceptType = ConceptType.StateVariable,
                LogicalType = new LogicalTypeDefinition { Kind = LogicalTypeKind.Boolean }
            },
            new()
            {
                Id = "SV-AUDIT",
                CanonicalName = "監査ログ機能",
                ConceptType = ConceptType.StateVariable,
                LogicalType = new LogicalTypeDefinition { Kind = LogicalTypeKind.Boolean }
            },
            new()
            {
                Id = "SV-STATUS",
                CanonicalName = "処理状態",
                ConceptType = ConceptType.StateVariable,
                LogicalType = new LogicalTypeDefinition { Kind = LogicalTypeKind.Enum, AllowedValues = ["待機", "完了"] }
            }
        };

        var catalog = new List<BehaviorDefinition>
        {
            new()
            {
                BehaviorDefId = "BEH-DISPLAY",
                CanonicalLabel = "display",
                JapaneseLabel = "表示",
                Effect = SemanticEffect.EmitAction,
                AllowedTargetTypes = [ConceptType.DomainObject],
                JapaneseTemplate = "{target}を表示すること",
                EnglishTemplate = "display {target}"
            },
            new()
            {
                BehaviorDefId = "BEH-SET",
                CanonicalLabel = "set",
                JapaneseLabel = "設定",
                Effect = SemanticEffect.MutateState,
                AllowedTargetTypes = [ConceptType.StateVariable, ConceptType.LifecycleState],
                RequiresToValue = true,
                JapaneseTemplate = "{target}を{to}に設定すること",
                EnglishTemplate = "set {target} to {to}"
            },
            new()
            {
                BehaviorDefId = "BEH-DELETE",
                CanonicalLabel = "delete",
                JapaneseLabel = "削除",
                Effect = SemanticEffect.ManageEntity,
                AllowedTargetTypes = [ConceptType.DomainObject],
                JapaneseTemplate = "{target}を削除すること",
                EnglishTemplate = "delete {target}"
            }
        };

        var ubiquitous = new CanonicalRequirementNode
        {
            Id = "R1",
            NodeKind = RequirementNodeKind.Atomic,
            EarsPattern = EarsEntryPattern.Ubiquitous,
            SubjectSystemRef = "SYS",
            Behavior = new BehaviorNode { BehaviorDefRef = "BEH-DISPLAY", TargetTermRef = "OBJ" }
        };
        Assert.Equal("注文システムは、注文を表示すること。", JapaneseRequirementRenderer.Render(ubiquitous, glossary, behaviorCatalog: catalog));

        var stateDriven = new CanonicalRequirementNode
        {
            Id = "R2",
            NodeKind = RequirementNodeKind.Atomic,
            EarsPattern = EarsEntryPattern.StateDriven,
            SubjectSystemRef = "SYS",
            Preconditions =
            [
                new PreconditionClause { StateTermRef = "SV-MAINT", Operator = ComparisonOperator.EQ, ExpectedValues = ["true"] }
            ],
            Behavior = new BehaviorNode { BehaviorDefRef = "BEH-SET", TargetTermRef = "SV-STATUS", ToValue = "待機", Timing = TimingKind.EVENTUAL }
        };
        Assert.Equal("メンテナンスモードがtrueの間、注文システムは、最終的に処理状態を待機に設定すること。", JapaneseRequirementRenderer.Render(stateDriven, glossary, behaviorCatalog: catalog));

        var optionalFeature = new CanonicalRequirementNode
        {
            Id = "R3",
            NodeKind = RequirementNodeKind.Atomic,
            EarsPattern = EarsEntryPattern.OptionalFeature,
            SubjectSystemRef = "SYS",
            Preconditions =
            [
                new PreconditionClause { StateTermRef = "SV-AUDIT", Operator = ComparisonOperator.EQ, ExpectedValues = ["true"] }
            ],
            Behavior = new BehaviorNode { BehaviorDefRef = "BEH-DELETE", TargetTermRef = "OBJ" }
        };
        Assert.Equal("監査ログ機能がtrueの場合、注文システムは、注文を削除すること。", JapaneseRequirementRenderer.Render(optionalFeature, glossary, behaviorCatalog: catalog));
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-060")]
    public void Renderers_HandleProhibitFallbackAndProhibitedToValue()
    {
        var glossary = new List<ApprovedGlossaryTerm>
        {
            new() { Id = "SYS", CanonicalName = "DocSystem", DisplayName = "文書システム", ConceptType = ConceptType.System },
            new() { Id = "OBJ", CanonicalName = "Document", DisplayName = "文書", ConceptType = ConceptType.DomainObject },
            new()
            {
                Id = "LC",
                CanonicalName = "DocState",
                DisplayName = "文書状態",
                ConceptType = ConceptType.LifecycleState,
                LogicalType = new LogicalTypeDefinition
                {
                    Kind = LogicalTypeKind.Enum,
                    AllowedValues = ["Draft", "Archived"],
                    ValueLabels = new Dictionary<string, string>
                    {
                        ["Draft"] = "下書き",
                        ["Archived"] = "アーカイブ"
                    }
                }
            }
        };

        var catalog = new List<BehaviorDefinition>
        {
            new()
            {
                BehaviorDefId = "BEH-TRANSITION",
                CanonicalLabel = "transition",
                JapaneseLabel = "遷移",
                Effect = SemanticEffect.MutateState,
                AllowedTargetTypes = [ConceptType.LifecycleState],
                RequiresFromValue = true,
                RequiresToValue = true,
                JapaneseTemplate = "{target}を{from}から{to}へ遷移すること",
                EnglishTemplate = "transition {target} from {from} to {to}"
            },
            new()
            {
                BehaviorDefId = "BEH-PROHIBIT",
                CanonicalLabel = "prohibit",
                JapaneseLabel = "禁止",
                Effect = SemanticEffect.Prohibit,
                AllowedTargetTypes = [ConceptType.DomainObject, ConceptType.LifecycleState],
                JapaneseTemplate = "{target}の{prohibitedAction}を禁止すること",
                EnglishTemplate = "prohibit {prohibitedAction} on {target}"
            },
            new()
            {
                BehaviorDefId = "BEH-PROHIBIT-TO",
                CanonicalLabel = "prohibit transition",
                JapaneseLabel = "遷移禁止",
                Effect = SemanticEffect.Prohibit,
                AllowedTargetTypes = [ConceptType.LifecycleState],
                JapaneseTemplate = "{target}の{to}への{prohibitedAction}を禁止すること",
                EnglishTemplate = "prohibit {prohibitedAction} on {target} to {to}"
            }
        };

        // 1. ProhibitedBehaviorDefRef == null -> fallback to "操作" / "any action"
        var prohibitAll = new CanonicalRequirementNode
        {
            Id = "R-ALL",
            NodeKind = RequirementNodeKind.Atomic,
            SubjectSystemRef = "SYS",
            Behavior = new BehaviorNode { BehaviorDefRef = "BEH-PROHIBIT", TargetTermRef = "OBJ", ProhibitedBehaviorDefRef = null }
        };
        Assert.Equal("文書システムは、文書の操作を禁止すること。", JapaneseRequirementRenderer.Render(prohibitAll, glossary, behaviorCatalog: catalog));
        Assert.Equal("The DocSystem shall prohibit any action on Document.", EnglishRequirementRenderer.Render(prohibitAll, glossary, behaviorCatalog: catalog));

        // 2. ProhibitedToValue != null without {to} in template -> auto-append suffix
        var prohibitArchive = new CanonicalRequirementNode
        {
            Id = "R-ARCH",
            NodeKind = RequirementNodeKind.Atomic,
            SubjectSystemRef = "SYS",
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-PROHIBIT",
                TargetTermRef = "LC",
                ProhibitedBehaviorDefRef = "BEH-TRANSITION",
                ProhibitedToValue = "Archived"
            }
        };
        Assert.Equal("文書システムは、文書状態の遷移を禁止すること（遷移先: アーカイブ）。", JapaneseRequirementRenderer.Render(prohibitArchive, glossary, behaviorCatalog: catalog));
        Assert.Equal("The DocSystem shall prohibit transition on DocState (to Archived).", EnglishRequirementRenderer.Render(prohibitArchive, glossary, behaviorCatalog: catalog));

        // 3. ProhibitedToValue != null with {to} in template -> inline substitution without extra suffix
        var prohibitInlineTo = new CanonicalRequirementNode
        {
            Id = "R-INLINE",
            NodeKind = RequirementNodeKind.Atomic,
            SubjectSystemRef = "SYS",
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-PROHIBIT-TO",
                TargetTermRef = "LC",
                ProhibitedBehaviorDefRef = "BEH-TRANSITION",
                ProhibitedToValue = "Archived"
            }
        };
        Assert.Equal("文書システムは、文書状態のアーカイブへの遷移を禁止すること。", JapaneseRequirementRenderer.Render(prohibitInlineTo, glossary, behaviorCatalog: catalog));
        Assert.Equal("The DocSystem shall prohibit transition on DocState to Archived.", EnglishRequirementRenderer.Render(prohibitInlineTo, glossary, behaviorCatalog: catalog));
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-001")]
    [Trait("REQ", "REQ-CORE-060")]
    public void GlossaryMetadata_BooleanAndEnumValueLabels_RenderAndRoundTrip()
    {
        var doc = new KnowledgeGraphDocument
        {
            DocumentId = "DOC-ADAS-001",
            Title = "車速制御仕様",
            Rationales = [new RationaleNode { Id = "RAT-1", Title = "安全走行", Description = "高速走行時の安全確保" }],
            Glossary =
            [
                new ApprovedGlossaryTerm
                {
                    Id = "SYS-ADAS",
                    CanonicalName = "AdasController",
                    DisplayName = "ADASコントローラ",
                    ConceptType = ConceptType.System
                },
                new ApprovedGlossaryTerm
                {
                    Id = "SV-SPEED",
                    CanonicalName = "VehicleSpeed",
                    DisplayName = "車速",
                    ConceptType = ConceptType.StateVariable,
                    Unit = "km/h",
                    AbstractionNote = "車速 >= 30 km/h を HighSpeed として抽象化",
                    DeprecatedLabels = ["スピード"],
                    LogicalType = new LogicalTypeDefinition
                    {
                        Kind = LogicalTypeKind.Enum,
                        AllowedValues = ["LowSpeed", "HighSpeed"],
                        ValueLabels = new Dictionary<string, string>
                        {
                            ["LowSpeed"] = "低速",
                            ["HighSpeed"] = "高速"
                        }
                    }
                },
                new ApprovedGlossaryTerm
                {
                    Id = "SV-LOCK",
                    CanonicalName = "DoorLocked",
                    DisplayName = "ドアロック状態",
                    ConceptType = ConceptType.StateVariable,
                    LogicalType = new LogicalTypeDefinition
                    {
                        Kind = LogicalTypeKind.Boolean,
                        ValueLabels = new Dictionary<string, string>
                        {
                            ["true"] = "施錠",
                            ["false"] = "解錠"
                        }
                    }
                }
            ],
            BehaviorCatalog =
            [
                new BehaviorDefinition
                {
                    BehaviorDefId = "BEH-SET",
                    CanonicalLabel = "set",
                    JapaneseLabel = "設定",
                    Effect = SemanticEffect.MutateState,
                    AllowedTargetTypes = [ConceptType.StateVariable, ConceptType.LifecycleState],
                    RequiresToValue = true,
                    JapaneseTemplate = "{target}を{to}に設定すること",
                    EnglishTemplate = "set {target} to {to}"
                }
            ],
            Requirements =
            [
                new CanonicalRequirementNode
                {
                    Id = "REQ-1",
                    Title = "高速走行時の自動ドアロック",
                    NodeKind = RequirementNodeKind.Atomic,
                    RationaleRefs = ["RAT-1"],
                    EarsPattern = EarsEntryPattern.StateDriven,
                    SubjectSystemRef = "SYS-ADAS",
                    Preconditions =
                    [
                        new PreconditionClause { StateTermRef = "SV-SPEED", Operator = ComparisonOperator.EQ, ExpectedValues = ["HighSpeed"] }
                    ],
                    Behavior = new BehaviorNode
                    {
                        BehaviorDefRef = "BEH-SET",
                        TargetTermRef = "SV-LOCK",
                        ToValue = "true",
                        Timing = TimingKind.IMMEDIATE
                    }
                }
            ]
        };

        var json = doc.ToJson();
        var restored = KnowledgeGraphDocument.FromJson(json);

        Assert.Empty(GraphLinter.Lint(restored));

        var speedTerm = restored.Glossary.Single(t => t.Id == "SV-SPEED");
        Assert.Equal("km/h", speedTerm.Unit);
        Assert.Equal("車速 >= 30 km/h を HighSpeed として抽象化", speedTerm.AbstractionNote);
        Assert.Equal(["スピード"], speedTerm.DeprecatedLabels);

        var sentence = JapaneseRequirementRenderer.Render(restored.Requirements[0], restored.Glossary, restored.EscapeRecords, restored.BehaviorCatalog);
        Assert.Equal("車速が高速の間、ADASコントローラは、即座にドアロック状態を施錠に設定すること。", sentence);
    }
}
