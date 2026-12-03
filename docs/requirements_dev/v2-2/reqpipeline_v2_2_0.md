# ReqPipeline V2.2.0 実装仕様書

**English-First Edition（UI・Linter・サンプルの英語一本化 ＋ ドキュメント言語別 EARS テンプレート）**

* **対象バージョン:** `v2.2.0`
* **前提ベース:** `v2.1.0`（8 ビュー構成、WDD `AchievementCriterion`、SysML 要求図＆SysML v2 出力、3DEX 風 Cytoscape.js `/graph`、ウォーム・ドキュメント × CUD トークン、`UiIcon.razor`）
* **多言語方針:** 日本語 UI 版は `v2.1.0` タグで凍結する。`v2.2.0` 以降は i18n 辞書レイヤーを持たず、**UI・Linter・サンプル・README を英語一本**にする。例外として、ユーザー自身の日本語案件を扱うため **EARS / テスト文言テンプレートのみドキュメント単位で `en` / `ja` 切替** を残す。

---

## 1. スコープ

### V2.2.0 で実装するもの

1. **UI 全 8 ビュー・モーダル・バナー・JS メッセージの英語一本化**
   * `USDM` タブを **`Spec`** へ改称し、AC は **`Achievement Criteria (AC)`** として統一。
2. **`GraphLinter` メッセージ（`LINT-*` / `AC-*`）の英語化**
3. **ドキュメント言語属性（`KnowledgeGraphDocument.Language`）による EARS / テスト文言テンプレート切替（`en` / `ja`）**
   * 新規プロジェクト作成時のデフォルトは `"en"`。
   * 既存 `v2.0` / `v2.1` JSON（`language` 未指定）インポート時は `"ja"` へフォールバックし、日本語プロジェクトの資産を壊さない。
4. **サンプルデータ 2 種（`DoorLock` / `CRUD`）のネイティブ英語刷新**
   * 用語・要求・AC・Journey・手動検証メモを自然な英語へ刷新し、SysML v2（`.sysml`）および `/graph` が海外エンジニアにそのまま通じる品質にする。
5. **`README.md` の英語メイン化**
   * 冒頭に `v2.1.0`（日本語 UI 版）への案内を配置し、USDM / WDD の思想を Methodology セクションで紹介する。

### スコープ外（V2.2.0 では実装しない）

* UI の日英ランタイム切替（i18n 辞書・`JA | EN` トグル）
* Mermaid / Cytoscape.js のローカル同梱（引き続き CDN 参照を維持）
* Spec Diff・サブグラフ出力などの新機能追加（v2.3 以降）

---

## 2. グローバル用語統一表（UI / Core 共通）

全画面・Linter・インスペクタ・README で以下の表記に統一する。

| 旧表現（v2.1.0 日本語） | 新表現（v2.2.0 英語） | 備考 |
| :--- | :--- | :--- |
| `USDM`（タブ名） | **`Spec`** | ルートは `/spec`（互換のため `/usdm` も `@page` 併記可） |
| `達成基準 (AC)` | **`Achievement Criteria (AC)`** | 単数形 `Achievement Criterion`、略称 `AC` |
| `根拠 (Rationale / US)` | **`Rationale`** | フォーム補助文に `Why / User Story` を併記 |
| `親要求 (Composite)` | **`Composite Requirement`** | 狭い UI では `Composite` |
| `子要求 (Atomic)` | **`Atomic Requirement`** | 狭い UI では `Atomic` |
| `禁止・安全 (Prohibit)` | **`Prohibit`** | 既存のステレオタイプ `«prohibit»` と統一 |
| `語彙 (Glossary)` | **`Glossary`** | 種別：`System`, `Actor`, `DomainObject`, `LifecycleState`, `StateVariable`, `Attribute`, `Event` |
| `振る舞い (Behaviors)` | **`Behaviors`** | 動詞カタログ |
| `観点タグ` | **`Viewpoint Tags`** | サンプル例：`Normal`, `Prohibit`, `Safety`, `Fault`, `Timing`, `Physical:Bounce` |
| `手動検証観点メモ` | **`Manual Verification Note`** | 離散論理モデル外の実機・手動確認メモ |
| `横飛び火` | **`Lateral Impact`** | サブ表記 `Shared Terms` |
| `実現漏れ` / `検証漏れ` / `観点未割当` | **`Unrealized AC`** / **`Unverified AC`** / **`Unassigned Composite`** | Linter 警告タイトル |
| `文書` / `SysML 要求図` / `SysML v2 (.sysml)` | **`Document`** / **`SysML Diagram`** / **`SysML v2 (.sysml)`** | `Spec` タブ内 3 択切替 |
| `状態遷移図` / `SysML v2 (.sysml)` | **`State Diagram`** / **`SysML v2 (.sysml)`** | `FSM` タブ内 2 択切替 |

---

## 3. ドメインモデル・レンダラー設計（`ReqPipeline.Core`）

### 3.1 `KnowledgeGraphDocument` のスキーマ拡張（`"2.2"`）

* `CurrentSchemaVersion` を `"2.2"` へ更新する。
* `KnowledgeGraphDocument` に以下を追加する：

```csharp
/// <summary>
/// Template rendering language for EARS statements and generated test case text ("en" or "ja").
/// </summary>
public string Language { get; set; } = "en";
```

* **後方互換ルール（`FromJson`）:**
  * `"2.0"`, `"2.1"`, `"2.2"` を受理する（未知バージョンは引き続き `JsonException`）。
  * JSON に `language` プロパティが存在しない（または空文字の）場合：
    * `schemaVersion` が `"2.0"` または `"2.1"` なら **`"ja"`** にフォールバック（既存の日本語ドキュメントの EARS 表示を維持）。
    * `schemaVersion` が `"2.2"` なら **`"en"`** を適用。
  * `"en"` / `"ja"` 以外の値が渡された場合は安全に `"en"` へフォールバック（またはバリデーション）する。
* **`CreateEmpty` のシグネチャ拡張:**

```csharp
public static KnowledgeGraphDocument CreateEmpty(
    string title,
    string description = "",
    bool includeDefaultCrudBehaviors = false,
    string language = "en")
```

* **`CreateDefaultCrudBehaviors()` の英語化:**
  * 標準 CRUD 動詞プリセット 6 種を英語表現（`Create`, `Read`, `Update`, `Delete`, `List`, `Validate` 等、既存コードの ID・構造に合わせて自然な英語名称・説明）へ更新する。

### 3.2 EARS ＆ テスト文言テンプレートの `en` / `ja` 分岐

* **英語モード（`Language == "en"`・デフォルト）:** Mavin 氏の標準 EARS 構文に準拠して生成する。
  * Ubiquitous: `The <System> shall <Action>.`
  * State-driven: `While <State>, the <System> shall <Action>.`
  * Event-driven: `When <Event>, the <System> shall <Action>.`
  * Complex (State + Event): `While <State>, when <Event>, the <System> shall <Action>.`
  * Optional / Conditional: `Where <Condition>, the <System> shall <Action>.`
  * Unwanted / Prohibit: `If <Condition>, then the <System> shall not <Action>.`（または既存の条件構造に即した `While <State>, when <Event>, the <System> shall not <Action>.`）
* **日本語モード（`Language == "ja"`）:** 従来の v2.1.0 日本語 EARS レンダリングと日本語テスト文言生成をそのまま維持する。
* **テストケース生成（`TestCase` / `Journey` / 条件反転・境界値テスト）:**
  * テストケースのタイトル接頭辞、Given / When / Then の定型句、期待結果テンプレートを `document.Language` に応じて `"en"` / `"ja"` で切り替える。

### 3.3 `GraphLinter` メッセージの英語化

* 既存の `LINT-001` 〜 `LINT-010` および `AC-ERR-001` 〜 `AC-ERR-004`、`AC-WARN-001` 〜 `AC-WARN-003` のメッセージ本文を簡潔で明確な英語へ書き換える。
* ルール ID と重大度（`Error` / `Warning`）は一切変更しない。
* 例：
  * `AC-ERR-001`: `Achievement Criterion '{id}' references a missing or empty Rationale '{rationaleId}'.`
  * `AC-WARN-001`: `Unrealized AC: '{id}' has no linked Composite Requirement.`
  * `AC-WARN-002`: `Unverified AC: '{id}' has neither a linked E2E Journey nor a Manual Verification Note.`
  * `AC-WARN-003`: `Unassigned Composite: Requirement '{id}' is not linked to any Achievement Criterion.`

### 3.4 SysML 要求図・SysML v2 出力・グラフビルダーの英語整備

* `SysmlRequirementDiagramRenderer`: 凡例・フォールバックラベル・省略記号の英語統一。
* `SysmlV2Exporter`: 生成ヘッダコメントや禁止遷移注釈（`/* [PROHIBIT / INTERLOCK] ... */`）を英語に統一。英語化されたサンプルデータにより、`item def LockSwitchPressed;` / `state Locked;` のように自然な SysML v2 コードが出力されることを確認する。
* `KnowledgeGraphViewModelBuilder`: `TestSummary` ノードのラベルや説明文、未割当ラベル等を英語化する。

---

## 4. サンプルデータの英語刷新

`doorlock-sample.v2.json` および `crud-sample.v2.json` を `schemaVersion: "2.2"`, `language: "en"` へ更新し、全テキストをネイティブ英語化する。

* **`DoorLock`（Embedded Safety Sample）:**
  * タイトル例：`Automotive Door Lock Control System`
  * 語彙例：`DoorLockECU`, `Driver`, `DoorLockState` (`Unlocked`, `Locked`, `Fault`), `DoorAjarState` (`Closed`, `Ajar`), `VehicleSpeedKmh`, `LockSwitchPressed`, `UnlockSwitchPressed`
  * AC 構成（v2.1 の多対多・飛び火構造を維持）：
    * `AC-001`: Reliable locking/unlocking with hazard answer-back while doors are closed
    * `AC-002`: Safety interlock against ajar-door locking and driving-speed unlocking（`REQ-001` / `REQ-002` の多対多リンク＋`ManualVerificationNote`: switch bounce / simultaneous press verification＋タグ `Prohibit`, `Safety`, `Physical:Bounce`）
    * `AC-003`: Fail-safe behavior and diagnostic logging on actuator fault
* **`CRUD`（Web Business Sample）:**
  * タイトル例：`Task Management CRUD Service`（既存ドメインに準拠した自然な英語化）
  * `AC-001` / `AC-002` および `Journey` / `Glossary` を全件英語化。

---

## 5. Web UI の英語一本化（`ReqPipeline.Web`）

ウォーム・ドキュメント × CUD トークン × `UiIcon.razor` を維持したまま、全 UI 文字列を英語化する。

### 5.1 ナビゲーション・ヘッダー（`MainLayout`）

* 8 タブ表記：`Workbench` | `Glossary` | `Behaviors` | `Spec` | `FSM` | `Journey` | `Tests` | `Graph`
* プロジェクトスイッチャー：
  * `+ New Project...`
  * `Samples`: `DoorLock (Embedded Safety)` / `CRUD (Web Business)`
  * `Restore Local Draft`（存在時）
* ヘッダーアクション：`Import JSON` / `Export JSON`
* 起動時ドラフト復元バナー：`Unsaved local draft found.` `[Restore]` `[Discard]`

### 5.2 新規プロジェクト作成モーダル ＆ プロジェクト設定

* 新規作成モーダルに **`Template Language`** セレクタを追加：
  * `English (Default)` / `Japanese (EARS / Test Templates)`
  * ヘルプテキスト：`Controls generated EARS statements and test case wording. UI remains in English.`
* 未保存変更ガードモーダル：`Unsaved Changes` ➔ `[Cancel]` / `[Export JSON & Continue]` / `[Discard & Continue]`
* 任意でプロジェクトの `Language` を後から切り替えられる小さな設定コントロール（例：`Workbench` ヘッダまたはプロジェクト情報パネルに `EARS: EN / JA`）があると、既存日本語 JSON を読み込んだ際の確認や切替にも便利。

### 5.3 全 8 ビュー・`<EmptyState>`・JS メッセージの英語化

* `Workbench`: `[ Requirements | Achievement Criteria (AC) ]` セグメント切替、全フォームラベル・プレースホルダ・横飛び火プレビュー。
* `Glossary` / `Behaviors`: 一覧・編集フォーム・`Load Standard CRUD Verbs` ボタン。
* `Spec`（旧 `USDM`）: `[ Document | SysML Diagram | SysML v2 (.sysml) ]`、フィルタ、凡例、`Copy Mermaid` / `Download .mmd` / `Download SVG` / `Download .sysml`。
* `FSM`: `[ State Diagram | SysML v2 (.sysml) ]`、状態変数セレクタ、凡例。
* `Journey`: E2E ステップ編集・検証ビュー。
* `Tests`: AC 軸グルーピング、`Unassigned to AC` コンテナ、カバレッジ表示、エクスポートボタン。
* `Graph`: レイヤートグル（`Atomic`, `Glossary`, `Lateral Impact`, `E2E / Tests`）、`Fit` / `Clear Selection`、凡例（`Upstream` / `Downstream` / `Lateral Impact`）、右ペインインスペクタ（`Impact Summary`, `Lateral Impact via Shared Terms`, `Open in Workbench`）、および `v2-interop.js` 内の CDN フォールバック警告文。

---

## 6. ドキュメント整備（`README.md`）

* `README.md` を英語メインで刷新する。
  * 冒頭バッジ・概要の直下に 1 行案内：`> Looking for the Japanese UI? See release [v2.1.0](https://github.com/boxdate/ReqPipeline/releases/tag/v2.1.0).`
  * **Key Capabilities:** Single Source of Truth JSON → EARS Spec / SysML Diagram / FSM / SysML v2 (`.sysml`) / 3DEX-style Knowledge Graph / Deterministic Test Cases
  * **Methodology（思想紹介）:** USDM（Rationale-first hierarchical requirements）と WDD（Achievement Criteria as a many-to-many traceability hub）を MBSE ワークフローへ統合した独自設計であることを簡潔に解説。
  * **Quick Start:** `dotnet run` 手順とサンプルの試し方（`/graph` で `AC-001` をクリックして `Lateral Impact` を体験する 3 ステップ）。
* 日本語ドキュメントが必要な場合は旧 README を `README.ja.md` へ退避し、冒頭からリンクする（または `v2.1.0` 参照のみにする）。

---

## 7. 実装ステップ（推奨分割）

1. **Step 1（Core 英語化 ＋ `Language` 切替 ＋ サンプル刷新 ＋ テスト更新）:**
   * `KnowledgeGraphDocument`（`SchemaVersion = "2.2"`, `Language` 追加、v2.0/v2.1 ➔ `"ja"` フォールバック）
   * EARS / テスト文言テンプレートの `en` / `ja` 分岐実装
   * `GraphLinter` / `SysmlRequirementDiagramRenderer` / `SysmlV2Exporter` / `KnowledgeGraphViewModelBuilder` の英語化
   * `doorlock-sample.v2.json` / `crud-sample.v2.json` のネイティブ英語化
   * `ReqPipeline.UnitTests` の更新および追加（`en` / `ja` EARS 出力テスト、v2.1 日本語 JSON 後方互換テスト、英語サンプルでの多対多・飛び火・SysML v2 出力テスト）
   * `dotnet test` 全パス確認
2. **Step 2（Web UI 英語一本化 ＋ 残存日本語ゼロ確認 ＋ README 更新）:**
   * `MainLayout`（`Spec` タブ化含む）、全 8 ビュー、モーダル、`<EmptyState>`、`v2-interop.js` の英語化
   * 新規作成モーダルへ `Template Language (en / ja)` 選択を追加
   * `src/ReqPipeline.Web` および `src/ReqPipeline.Core`（日本語 EARS テンプレート専用コード除く）に残存日本語文字列がないか grep 検査
   * `README.md` の英語刷新
   * `DoorLock (EN)` / `CRUD (EN)` / 新規空プロジェクト（`en` および `ja`）のブラウザ実機検証

---

## 8. 受け入れ基準（Definition of Done）

* [ ] `dotnet build` および `dotnet test` がエラー 0 で全パスする。
* [ ] 全 8 ビュー（`Workbench`, `Glossary`, `Behaviors`, `Spec`, `FSM`, `Journey`, `Tests`, `Graph`）、モーダル、バナー、Linter、インスペクタに日本語テキストが残存していない（日本語 EARS テンプレート分岐コードを除く）。
* [ ] `DoorLock` サンプルを開いた際、EARS 仕様文・SysML 要求図・SysML v2（`.sysml`）・`/graph`・`Tests` のすべてが自然な英語で整合表示され、`AC-001` クリックで `AC-002` への `Lateral Impact` がアンバー破線で強調される。
* [ ] 新規プロジェクト作成モーダルで `Template Language: Japanese` を選んだ場合、UI は英語のまま、生成される EARS 文・テストケース文言が自然な日本語テンプレートで出力される。
* [ ] `v2.1.0` でエクスポートした日本語 JSON（`schemaVersion: "2.1"`, `language` なし）をインポートすると、自動的に `Language = "ja"` として読み込まれ、エラーなく動作する。
* [ ] 1280px 幅のヘッダーで 8 タブ（`Spec` 含む）とプロジェクトスイッチャーが 1 行に収まり、レイアウト崩れがない。
* [ ] `README.md` が英語で整備され、`v2.1.0`（日本語 UI 版）への案内と Methodology（USDM / WDD）の説明が記載されている。

---

## 9. 実装時の補足・設計確定事項

1. **日本語用入力フィールドの条件付き表示（`Glossary` / `Behaviors`）:**
   * モデル上の日本語用フィールド（`ApprovedGlossaryTerm.DisplayName` / `LogicalType.ValueLabels`、`BehaviorDefinition.JapaneseLabel` / `JapaneseTemplate`）は削除しない。
   * **`Document.Language == "ja"` のとき:** フォーム上にこれら日本語用入力欄を表示し、JSON 直書きなしで日本語の語彙・動詞登録ができる状態を維持する。
   * **`Document.Language == "en"` のとき:** これら日本語専用欄を非表示にし、英語 UI をスッキリ保つ。
2. **`CreateDefaultCrudBehaviors()` の `JapaneseTemplate` 維持:**
   * 標準 CRUD 動詞プリセット 6 種を英語化する際も `JapaneseLabel` / `JapaneseTemplate` は引き続き設定しておき、`Template Language: Japanese` の新規プロジェクトでも即座に日本語 EARS が機能するようにする。
3. **既存サンプル系ユニットテストの更新と日本語テンプレート回帰テスト:**
   * `crud-sample.v2.json` / `doorlock-sample.v2.json` の英語刷新に合わせて既存サンプル検証テストを更新しつつ、`Language = "ja"` のインラインフィクスチャを用いた日本語 EARS・テスト文言の回帰テストを明示的に残す。
4. **`/usdm` ➔ `/spec` の内部リンク統一:**
   * `@page "/spec"` と `@page "/usdm"` の併記に加え、`KnowledgeGraphViewModelBuilder` や他画面からのジャンプ先 `TargetRoute` も `"/spec"` へ統一する。