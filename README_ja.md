# ReqPipeline V2.1.0

[![.NET](https://img.shields.io/badge/.NET-10.0-purple.svg)](https://dotnet.microsoft.com/)
[![Blazor](https://img.shields.io/badge/Blazor-Interactive_Server-512BD4.svg)](https://dotnet.microsoft.com/apps/aspnet/web-apps/blazor)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

[🇺🇸 Read this in English](README.md)
[🇯🇵 Read this in Japanese](README_ja.md)

**ReqPipeline V2.1.0** は、**WDD（達成基準 AC）**・**USDM**・**EARS**・**ユーザー定義 Behavior Catalog**・**FSM 解析**・**Journey シミュレーション**・**SysML 要求図 / SysML v2 出力**・**インタラクティブナレッジグラフ（`/graph`）**・**Test View（テストケース決定論的導出）**を組み合わせた、決定論的な要求仕様ワークベンチ＆静的検証エンジンです。

自然言語の仕様書で見落とされがちな論理矛盾・前提条件の抜け・到達不能状態や行き止まり状態・シナリオの断絶・共有状態変数を介した**横飛び火（Lateral Impact）**をコードを1行も書く前に **100%決定論的** に検知し、単一の正本から **Unit / Component (FSM) / E2E** のテスト仕様を **Gherkin (`.feature`) / CSV（UTF-8 BOM・RFC 4180） / Markdown** の 3 形式、および **SysML 要求図 / SysML v2 テキスト**へ自動出力できます。

![ReqPipeline V2.1 デモンストレーション](docs/images/demo_v2_1.gif)

## 背景と解決したい課題

ソフトウェアやシステム開発において、**「要求定義フェーズ」は最もバグが混入しやすく、同時に「除去コストが最も安い」フェーズ**です。従来の自然言語ベースの要求定義では、以下のような問題が起きがちでした。

* **コンテキストの不一致**: 書き手と開発者の間にある「暗黙の了解」による認識ズレ。
* **思考の曖昧さ・考慮漏れ**: 異常系・安全インターロック・エッジケースの未定義。
* **サイレントな論理矛盾と横飛び火**: システム全体で見たときの仕様同士の競合や、共通の状態変数・ドメインオブジェクトを介した意図しない影響波及。

**ReqPipeline V2.1** は、要求を自由記述ではなく厳格に型付けされた **知識グラフ（`KnowledgeGraphDocument`, `SchemaVersion = "2.1"`、`2.0` 後方互換対応）** として扱うことで、開発の超上流で仕様バグを取り除きます（Shift-Left）。

1. **Glossary (`ApprovedGlossaryTerm`)**: `System` / `Actor` / `DomainObject` / `Attribute` / `Event` / `StateVariable` / `LifecycleState` の7種と、`Boolean` / `Enum` の閉じた値ドメイン・日本語表示ラベル（`ValueLabels`）・禁止語（`DeprecatedLabels`）を管理します。
2. **2層振る舞いアーキテクチャ（`SemanticEffect` × `BehaviorCatalog`）**:
   * **Core 固定の4意味プリミティブ (`SemanticEffect`)**: `MutateState`, `ManageEntity`, `EmitAction`, `Prohibit`。
   * **ユーザー定義 `BehaviorCatalog` (`BehaviorDefinition`)**: CRUD 動詞に限らず、車載制御等のドメイン固有動詞（例: `BEH-LOCK`, `BEH-UNLOCK`, `BEH-INTERLOCK`）を、許可対象型・必須スロット（`FromValue` / `ToValue`）・日英 EARS テンプレート（`{target}`, `{from}`, `{to}`, `{prohibitedAction}`）付きで自由に定義できます。
3. **WDD 達成基準（`AchievementCriterion`）＆横飛び火トレーサビリティ**:
   * `Rationale`・親要求 `CompositeRequirement`（多対多）・`UserJourney`・手動検証メモを第一級の **達成基準（AC）** としてモデル化します。
   * **`AcTraceabilityAnalyzer`**: 各 AC の配下 Atomic 要求と参照語彙を決定論的に解決し、`LifecycleState` / `StateVariable` / `DomainObject` / `Attribute` / `Event` を共有する他 AC への **横飛び火（Lateral Impact）** を自動抽出します（`System` / `Actor` はグラフノイズ防止のため除外）。
4. **決定論的検証・MBSE 出力・グラフ可視化エンジン**:
   * **`GraphLinter` (`LINT-001` 〜 `LINT-013`, `AC-ERR-001` 〜 `AC-ERR-004`, `AC-WARN-001` 〜 `AC-WARN-003`)**: 参照整合性、概念型および `AllowedTargetTypes` 一致、値ドメイン閉包、必須スロット整合性・自己禁止防止、前提条件の同時成立性を考慮した要求衝突検知（`LINT-008`）、FSM 完全性警告（`LINT-012`）、語彙規約・禁止語・未使用語彙検知（`LINT-009`〜`LINT-011`, `LINT-013`）、および AC トレーサビリティ検証を実行します。
   * **`FsmGraphBuilder` & `FsmMermaidRenderer`**: `LifecycleState` ごとに状態遷移グラフを構築し、到達不能状態や行き止まり（Dead-end）を自動検出して Mermaid 描画します。
   * **`JourneySimulator`**: 初期状態（`InitialStates`）から複数ステップを順に評価し、前提条件不一致（`PreconditionFailed`）、遷移元不一致（`StateMismatch`）、禁止ルール発動（`Blocked`）を決定論的に検証します。
   * **`SysmlRequirementDiagramRenderer` & `SysmlV2Exporter`**: 単一の正本 JSON から Mermaid `requirementDiagram`（SysML 要求図）および **SysML v2 テキストモデル**（`requirement def`, `state def`, `derive`, `verify`）を決定論的に生成します。
   * **`KnowledgeGraphViewModelBuilder` & ナレッジグラフビュー（`/graph`）**: Rationale / Composite / Atomic・Prohibit / AC / Glossary / Journey / TestSummary を **Cytoscape.js + `dagre`** の階層グラフへ投影し、**上流・下流・横飛び火の 3 方向インパクトハイライト**を提供します。
   * **`TestSpecificationGenerator` & 3形式エクスポーター（`Gherkin` / `CSV` / `Markdown`）**: 全要求再評価ロジックを用いた Unit（正常発火・1条件反転・禁止ブロック＆解除対照）、Component（2次元状態遷移マトリクス）、E2E（Journey 通し検証）のテストケースを、ズレない自然キー ID で決定論的に導出します。
   * **日英 EARS / USDM レンダラ**: 単一の正本 JSON から日本語 EARS・英語 Canonical EARS・階層化 USDM Markdown を自動生成します。

### 全体ワークフロー（`WDD (AC) ➔ Glossary ➔ ReqPipeline V2.1 ➔ Graph / SysML / Test View`）

ReqPipeline V2.1.0 では、人間のテスト要求分析とツールの決定論的展開の責務を明確に分離しています。

1. **WDD / 上流発散（人間）**: **達成基準（AC）**や QA の *What if*、非機能・環境・時相観点を洗い出し、`Rationale → AC ↔ 親要求 (CompositeRequirement)` のコンテナとして整理します。
2. **Glossary & BehaviorCatalog**: 閉じた語彙ドメイン（`Boolean` / `Enum`）、日本語表示ラベル、およびドメイン固有動詞（`SemanticEffect`）を確定します。
3. **ReqPipeline V2.1 Workbench（`GraphLinter` / `FSM` / `Journey`）**: `AtomicRequirement` を構造化入力し、矛盾・遷移漏れ・シナリオ断絶を静的に解消します。
4. **ナレッジグラフ（`/graph`）・SysML（`/usdm`, `/fsm`）・Test View（`/tests`）**: 3 方向影響と横飛び火を視覚探索し、SysML 要求図／SysML v2 を出力したうえで、論理空間のテストケースを **Gherkin / CSV / Markdown** へ自動展開します。

---

## はじめに (Getting Started)

ReqPipeline V2.1 は Windows / macOS / Linux で動作します。**Web Workbench およびテストの実行に外部 DB や LLM（Ollama）は不要です。**

### 1. 前提条件 (Prerequisites)

* **[.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)**

### 2. クローン・テスト・起動

```bash
# リポジトリのクローン
git clone https://github.com/boxdate/ReqPipeline.git
cd ReqPipeline

# ユニットテストの実行（全 104 件: Core AST / AC解析 / GraphLinter / FSM / Journey / SysML / Graph / テスト仕様導出）
dotnet test

# Blazor Web Workbench の起動
dotnet run --project src/ReqPipeline.Web
```

### 3. ブラウザでアクセス

起動後、ターミナルに表示される URL（デフォルト: `http://localhost:5087`）にブラウザでアクセスしてください。

---

## 基本的な使い方 (Blazor Workbench)

画面上部ヘッダーには **8 つのビュー切り替えタブ**（`Workbench`, `Glossary`, `Behaviors`, `USDM`, `FSM`, `Journey`, `Tests`, `Graph`）、リアルタイムの `Errors` / `Warnings` バッジ、**プロジェクトスイッチャー**（新規空プロジェクト作成・**`CRUD` / `DoorLock`** サンプル切替・ローカル下書き自動保存/復元・未保存変更の `IsDirty` 保護）、および **JSON Import / Export** があります。

1. **Workbench (`/`)**:
   * 左ペイン: **`USDM`（`Rationale → 親要求 → 子要求`）** と **`Rationale & AC`** ツリーの切替表示。
   * 中央ペイン: EARS 5パターン＆`BehaviorCatalog` 動的スロットエディタ、Escape Hatch、および **AC エディタ**（親要求・Journey との多対多リンク、観点タグ、手動検証メモ、横飛び火プレビュー）。
   * 右ペイン: 日英 EARS のリアルタイムプレビューと `GraphLinter` 診断結果。
2. **Glossary (`/glossary`)**:
   * 承認済み語彙（`ApprovedGlossaryTerm`）、`Boolean` / `Enum` の値ドメイン・`ValueLabels`・`DeprecatedLabels` の編集、Glossary 単体の JSON インポート／エクスポート。
3. **Behaviors (`/behaviors`)**:
   * `BehaviorCatalog`（`BehaviorDefinition`）の一覧・追加・編集・削除。`SemanticEffect` 選択時に推奨設定と日英テンプレート雛形を自動補完し、ダミー語彙でのリアルタイムプレビューを確認できます。
4. **USDM View (`/usdm`)**:
   * **3 モード切替**：階層化 **USDM Markdown**（日英 EARS）、**SysML 要求図**（Mermaid `requirementDiagram`）、および **SysML v2 テキスト**のプレビュー・コピー・ダウンロード。
5. **FSM View (`/fsm`)**:
   * `LifecycleState` ごとの Mermaid `stateDiagram-v2` 図、各状態の到達性・Dead-end・入出力遷移数、および **SysML v2 `state def`** テキスト出力を確認できます。
6. **Journey (`/journey`)**:
   * 初期状態とステップ列を定義し、正常系（`Passed`）および安全インターロック・禁止ルール（`Blocked`）をステップごとにウォークスルー検証できます。
7. **Test View (`/tests`)**:
   * 左ペイン: テスト観点コンテナツリー（「すべて表示」、**AC 軸サマリー＆カバレッジ**、`EscapeRecord` 手動設計要バッジ付き `Rationale → CompositeRequirement`、`FSM 状態遷移マトリクス`［未定義セル数バッジ］、`E2E シナリオ`）。
   * 右ペイン: インタラクティブ 2 次元状態遷移マトリクス（4分類色分け＆`HasProhibit` 共存バッジ、「未定義セルのみハイライト」トグル、セルクリックでの詳細パネル展開）、共通フィルタバー、および元の `REQ-xxx` / `JRN-xxx` へ直行できる `Workbench で開く →` / `Journey で開く →` リンク。
   * 上部サマリー＆エクスポートバー: 観点コンテナ数・総ケース数・Atomic 要求カバレッジ率・未定義セル数・Escape 要手動確認数のバッジ、日英表示/出力切替、および 3 形式エクスポート（**Markdown** コピー/DL、**CSV**［UTF-8 BOM・実行列オプション付き］DL、**Gherkin `.feature`**［レベル選択付き］コピー/DL）。
8. **Graph (`/graph`)**:
   * **Cytoscape.js + `dagre`（左→右レイアウト）** による 3DEXPERIENCE 風ナレッジグラフビュー。非色手がかり（ノード種別ごとの `shape` × ウォーム CUD 配色）と 4 種のレイヤー切替トグル（`子要求 (Atomic)` / `語彙 (Glossary)` / `横飛び火 (Impact)` / `E2E / テスト`）を備えます。
   * 任意ノードをクリックすると **上流（スレートブルー）・下流（ディープティール）・横飛び火（ウォームアンバー破線）** を 3 方向ハイライト。`Glossary`（ひし形）クリック時は `Atomic → Composite → AC → Journey / テストサマリー` を一気通貫で連動表示します。
   * 右ペインインスペクタでは、グラフ統計・**AC クイックピボット**・`SharedTermInfo` 根拠付き飛び火カード（クリックで相手 AC へスムーズにピボット移動）・関連ノードピル・該当編集画面へのジャンプボタンを提供し、空プロジェクト時は `EmptyState` を安全に表示します。

---

## 多ドメインサンプルデータ

ヘッダーの **プロジェクトスイッチャー** から、空プロジェクトの新規作成や、同一の検証エンジン上で動く 2 つの Schema `2.1` サンプルをワンクリックで切り替えられます。

| サンプル | ファイル | ドメイン | `BehaviorCatalog` の動詞 | 検証の見どころ |
| --- | --- | --- | --- | --- |
| **CRUD** | `samples/crud-sample.v2.json` | 顧客管理 Web アプリ | `BEH-CREATE`, `BEH-DELETE`, `BEH-SET`, `BEH-TRANSITION`, `BEH-DISPLAY`, `BEH-PROHIBIT` | 4画面状態遷移（`List`, `Create`, `Detail`, `Edit`）、管理者以外の削除禁止（`JRN-002` で `Blocked`）、`顧客`・`画面状態` 経由の `AC-001 ↔ AC-002` 横飛び火 |
| **DoorLock** | `samples/doorlock-sample.v2.json` | 車両ドアロック＆警告制御 ECU | `BEH-LOCK`, `BEH-UNLOCK`, `BEH-CHIME`, `BEH-RECORD-DTC`, `BEH-INTERLOCK`（CRUD動詞不使用） | `Unlocked ⇄ Locked` 循環 FSM、半ドア施錠／走行中解錠インターロック（前提条件を外すと `LINT-008` が即時発火）、`REQ-001 → AC-001 / AC-002` 多対多リンク、`ドアロック状態`・`ドア開閉状態`・`走行状態` 経由の `AC-001 ↔ AC-002` 横飛び火（`AC-003` は独立） |

---

## プロジェクト構成

* `src/ReqPipeline.Core/`: V2.1 ドメイン AST（`KnowledgeGraphDocument`, `AchievementCriterion`, `BehaviorCatalogModels`）、`AcTraceabilityAnalyzer`、`KnowledgeGraphViewModelBuilder`、`GraphLinter`、`FsmGraphBuilder`、`JourneySimulator`、`Testing`（`TestSpecificationGenerator`, `GherkinTestExporter`, `CsvTestExporter`, `MarkdownTestExporter`）、各種レンダラ（EARS / USDM / Mermaid / `SysmlRequirementDiagramRenderer` / `SysmlV2Exporter`）。
* `src/ReqPipeline.Web/`: Blazor Interactive Server ワークベンチ（`Home`, `GlossaryEditor`, `BehaviorsEditor`, `UsdmView`, `FsmView`, `JourneyView`, `TestView`, `Graph`、共通 `EmptyState` / `UiIcon`）。
* `tests/ReqPipeline.UnitTests/`: 全 104 件の xUnit テスト（`AchievementCriteriaTests`・`GraphViewModelBuilderTests`・`SysmlGenerationTests`・`GraphLinter`・`FsmGraphBuilder`・`JourneySimulator`・`TestSpecificationGenerator` ＆ 3形式エクスポーター・両サンプルデータセット）。
* `samples/`: V2.1 サンプル正本 JSON（`crud-sample.v2.json`, `doorlock-sample.v2.json`）。
* `docs/requirements_dev/`: V2.0 / V2.1 設計メモおよび実装仕様書。
* `src/ReqPipeline.Linter/`: V1 の CLI プロトタイプ（任意で Ollama LLM 連携を行う旧 CLI）。

---

## コントリビューション (Contributing)

ReqPipeline は「誰もが曖昧さなく検証可能な仕様を書ける世界」を目指すオープンソースプロジェクトです。

### 歓迎する貢献の形

* **他ドメインのサンプルデータ提供**: 制御系・承認ワークフロー・在庫引当・医療/業務システムなど、現場の題材をモデル化した `*.v2.json` サンプル。
* **静的検証ルール・テストの拡充**: `GraphLinter`・FSM・Journey・AC 解析の新たな検証観点やエッジケーステスト（`tests/ReqPipeline.UnitTests/`）の追加。
* **UI/UX の改善 (Blazor)**: Workbench・ナレッジグラフビュー・Behaviors 管理・FSM View・Journey Simulator の操作性向上。
* **バグ報告・ドキュメント整備**: Issue での不具合報告、改善提案、ドキュメント拡充。

### 開発の始め方

1. このリポジトリを Fork します。
2. 新しいブランチを作成します（`git checkout -b feature/amazing-feature`）。
3. 変更を行い、`dotnet build` と `dotnet test` がすべてパスすることを確認します。
4. 変更をコミット・Push し、Pull Request を作成してください！

## 動作環境について (Tested Environments)

本システムは `.NET 10` を基盤としており、Windows / macOS / Linux のクロスプラットフォームで動作します（Ubuntu / Linux で動作確認済み）。
Windows や macOS（Apple Silicon 含む）での動作報告やフィードバックも Issue にて大歓迎です！
