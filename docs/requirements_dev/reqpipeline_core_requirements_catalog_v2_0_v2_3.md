# ReqPipeline Core Requirements Catalog (v2.0–v2.3)

**Document Role:** 正本要求カタログ（要求ベーステスト / プロパティベースドテスト / 意地悪テスト / CI 品質ゲート用）  
**Target Stack:** `.NET 10` (`net10.0`, `Nullable=enable`, `ImplicitUsings=enable`)  
**Test Project:** `tests/ReqPipeline.UnitTests/`  
**Traceability Contract:** 各要件 ID は xUnit テストの `[Trait("REQ", "REQ-CORE-xxx")]` および `[Trait("Category", "Requirement" | "PBT" | "Adversarial")]` と対応付ける。

---

## 1. 共通基盤・スキーマ互換性・決定論性

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-001** | **後方互換性:** Schema v2.0 / v2.1 / v2.2 の既存 JSON を破壊的マイグレーションなしで読み込み・処理できる。`documentVersion` 等の任意フィールド欠損・`null` を安全に処理し、v2.0 / v2.1 の言語未指定 JSON は `"ja"` へ自動フォールバックする。 | `Requirement` / `Adversarial` | `samples/` 配下の全バージョン JSON および任意フィールド欠損 JSON が正常に読込・変換できること。 |
| **REQ-CORE-002** | **単一正本・決定論的生成:** 同一の JSON モデルから EARS・FSM・SysML v2・Gherkin・3-Way 影響グラフ・Spec Packet を決定論的に生成する（現在時刻・乱数・非決定的な列挙順序への依存を排除）。 | `Requirement` / `PBT` | 同一入力に対する複数回実行および配列順序シャッフル時の出力完全一致。 |
| **REQ-CORE-003** | **不正・空入力耐性:** 全コレクションが空のドキュメント、重複 ID、ダングリング参照（存在しない ID 参照）、循環 `ParentRequirementId` を入力しても、全エンジン（Linter / Diff / Expander / Exporter）が未処理例外でクラッシュしない。 | `Adversarial` | 規定のエラー診断出力または安全なスキップにより処理が完了すること。 |

---

## 2. 静的 Linter と Graph 連動 (`GraphLinter` / `GraphLintOverlay`)

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-010** | **安全制約矛盾検知 (`LINT-008`):** 通常要求・遷移が `PROHIBIT` 制約に反する条件（必要ガード欠落等）を持つ場合、Error (`RequirementConflict`) として検知する。 | `Requirement` | ガード欠落・矛盾条件の検知、および正当なガード付与時の非検知。 |
| **REQ-CORE-011** | **構造不整合検知（全 20 ルール）:** `LINT-001`〜`LINT-013`（`MissingReference`, `ConceptTypeMismatch`, `LogicalDomainViolation`, `NodeStructureViolation`, `BehaviorFieldIntegrity`, `TopLevelRationaleMissing`, `PendingEscapeRecord`, `RequirementConflict`, `GlossarySymbolConvention`, `GlossaryValueLabelsIntegrity`, `DeprecatedLabelUsage`, `FsmCompleteness`, `UnusedGlossaryTerm`）、`AC-ERR-001`〜`004`（Error）、`AC-WARN-001`〜`003`（Warning）を規定の Severity で検知する。 | `Requirement` | 全 20 ルール ID に対する検知・非検知の境界確認。 |
| **REQ-CORE-012** | **Graph 診断マッピング (`GraphLintOverlay`):** Linter の診断結果を `/graph` の対象ノード ID・エッジ ID へ正確にマッピングし、Error と Warning の重大度を区別して出力する。 | `Requirement` | 同一ノードに複数診断が付与された場合の Error 優先集約と正確な ID マッピング。 |

---

## 3. JSON 構造差分 (`SpecDiffEngine`)

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-020** | **ID キー差分判定（8 エンティティ種別）:** `Glossary`・`CompositeReq` / `AtomicReq`（Requirements 内分類）・`AchievementCriteria`・`Transitions`・`Journeys`・`BehaviorDef`・`Rationale` の全 8 種を不変 ID で突き合わせ、`Unchanged` / `Added` / `Modified` / `Deleted` に分類する。 | `Requirement` | 全 8 エンティティ種別における追加・変更・削除・無変更の網羅確認。 |
| **REQ-CORE-021** | **フィールド差分決定論性:** `Modified` エンティティについて、変更されたプロパティを `FieldChange(FieldName, Before, After)` として決定論的な順序で出力する。 | `Requirement` | プリミティブ値および配列型プロパティ（タグ・リンク ID 群等）の差分抽出と順序固定。 |
| **REQ-CORE-022** | **反射性・対称性:** 任意のドキュメント $A, B$ に対し、`Diff(A, A)` は変更 0 件。`Diff(A, B)` の `Added` 集合は `Diff(B, A)` の `Deleted` 集合と一致し、`Modified` の `Before` / `After` が反転する。 | `PBT` | ランダム摂動（追加・削除・変更）に対する代数的性質の成立。 |
| **REQ-CORE-023** | **配列順序不変性:** JSON 内の各コレクション要素の並び順をランダムにシャッフルした $A'$ に対し、`Diff(A, A')` は変更 0 件となる。 | `PBT` | コレクション順序に依存しない意味的差分判定。 |

---

## 4. 変更影響分析 (`ChangeImpactAnalyzer` / 3-Way Impact)

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-030** | **Direct Impact 算出:** 変更された AC / Journey 自身、および変更された要求・遷移に直接リンクする AC / Journey を `Direct Impact` として漏れなく抽出する。 | `Requirement` / `PBT` | 変更 AC 自身が必ず `DirectlyImpactedAcIds` に含まれること。 |
| **REQ-CORE-031** | **Lateral Impact（横飛び火）算出:** Direct Impact に含まれない AC のうち、変更エンティティまたは Direct Impact AC と 1 つ以上の `StateVariable` を共有する AC を `Lateral Impact` として抽出し、原因変数（`SharedStateVariables`）とトリガー ID を保持する。 | `Requirement` / `Adversarial` | ガード条件のみ変更・`Prohibit` フラグのみ反転・状態値追加時の波及漏れがないこと。 |
| **REQ-CORE-032** | **排他性・孤立参照検知:** `DirectlyImpactedAcIds` と `LaterallyImpactedAcs` は必ず互いに素（重複 0 件）。また、削除された要求・語彙を参照し続ける生存 AC / Journey を孤立参照として検知する。 | `PBT` / `Adversarial` | 集合の排他性保証、および削除参照が残るモデルでの孤立検知。 |
| **REQ-CORE-033** | **選択的テストフィルタ生成:** 影響 AC 集合（Direct $\cup$ Lateral）から決定論的順序で `dotnet test --filter "AC=..."` を生成する。影響 AC が 0 件のときは空文字を返す。 | `Requirement` / `PBT` | 重複排除・ソート順の固定、および差分 0 件時の空文字返却。 |

---

## 5. 状態ロール分類と状態空間展開 (`StateRoleClassifier` / `StateSpaceExpander`)

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-040** | **Controlled / Observed 自動分類:** スキーマ拡張なしで、FSM 遷移の遷移先として書き換わる状態変数を `Controlled State`、ガード条件・初期状態等のみで参照される状態変数を `Observed State` に直和分割する。デフォルト値を初期状態または先頭値から推論する。 | `Requirement` / `PBT` | 全 `StateVariable` の直和分割（重複・漏れ 0 件）、自己遷移や孤立変数の安全な分類。 |
| **REQ-CORE-041** | **64 セル以下の全状態空間展開:** `Controlled × Relevant Observed × Scoped Events` の直積が `DefaultMaxCells` (64) 以下の場合、全セルを決定論的に展開する。優先順位は `NoOp (既に遷移先状態)` > `PROHIBIT (Blocked)` > `Transitioned` とし、未定義セルは `[UNSPECIFIED — clarify or treat as NoOp]` と明示する。 | `Requirement` / `PBT` | 展開行数が理論直積と厳密に一致し、入力タプルの重複が 0 件であること。 |
| **REQ-CORE-042** | **64 セル境界と状態爆発防御:** 直積 64 セルは全展開、65 セル以上でコンパクトな FSM 遷移スライスへフォールバックし総状態空間サイズを注記する。`long.MaxValue` を超える極大な直積でも `OverflowException` や OOM を起こさず安全にフォールバックする。 | `Adversarial` / `PBT` | 64 / 65 境界の厳密性、および `long.MaxValue` 超過時のオーバーフロー捕捉・安全フォールバック。 |

---

## 6. Spec Packet & Impact Subgraph 出力 (`SpecPacketExporter`)

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-050** | **Create / Delta 両モードと 2 形式出力:** `Create Mode`（指定 AC または全体）と `Delta Mode`（`SpecDiffResult` ベース）の双方について、Markdown Spec Packet (`.md`) と Lightweight Impact Subgraph (`.json`：ルートキー `mode`, `sourceSchema`, `documentId`, `documentVersion`, `projectTitle`, `lintStatus`, `targetAcIds`, `lateralAcIds`, `stateRoles`, `glossary`, `requirements`, `achievementCriteria`, `journeys`, `truthTables`, `diff`) を出力できる。 | `Requirement` | 2 モード × 2 形式の正常出力と、Lightweight JSON の有効な構文・スコープ剪定（Create 時は `diff` 省略）。 |
| **REQ-CORE-051** | **Linter 品質ゲート刻印:** 出力前に静的 Linter を実行し、ヘッダに `Lint Status` を刻印する。`Errors >= 1` の場合はブロッキング診断 ID を列挙した警告コールアウトを挿入する。 | `Requirement` | Error 0 件 / Warning のみ / Error 1 件以上の 3 パターンでのヘッダおよびコールアウト検証。 |
| **REQ-CORE-052** | **固定実行契約と PROHIBIT 分離:** `PROHIBIT` 要求を通常要求から分離出力し、固定の Agent Execution Rules（Strict Vocabulary・Controlled/Observed 契約・PROHIBIT の DRY 集約・未定義 Enum 防御 `AC=DEFENSE`・`Implementation Discretion`）を含める。 | `Requirement` | `PROHIBIT` あり／0 件の双方でセクション構成が破綻しないこと。 |
| **REQ-CORE-053** | **自動化境界の明示:** `Manual Verification Note` を持つ AC（例：`Physical:Bounce`）を `[OUT OF SCOPE FOR AUTOMATION]` として出力する。 | `Requirement` | 対象 AC の自動化対象外セクションへの正確な転記。 |
| **REQ-CORE-054** | **出力決定論性と Markdown 非破壊:** 入力配列順をシャッフルしても出力文字列が完全一致する。語彙名や要求文にパイプ `\|`・改行 `\n`・バッククォート `` ` `` や日本語を含んでも、真理値表・FSM 表の Markdown 列構造が崩壊しない。 | `PBT` / `Adversarial` | 特殊文字エスケープ後のテーブル列数一致、およびシャッフル後の文字列完全一致。 |

---

## 7. 既存コア生成・シミュレーション機能（v2.0–v2.2 基盤）

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-CORE-060** | **多言語 EARS / USDM レンダリング:** `EnglishRequirementRenderer` / `JapaneseRequirementRenderer` / `UsdmMarkdownRenderer` が `Language` (`"en"` / `"ja"`) に応じて決定論的に仕様書を出力する。 | `Requirement` | `"en"` / `"ja"` 切替および v2.0 / v2.1 の `"ja"` フォールバック検証。 |
| **REQ-CORE-061** | **FSM 構築・Mermaid 出力:** `FsmGraphBuilder`（到達性・Sink 判定）および `FsmMermaidRenderer` が正確な状態遷移グラフと Mermaid 記法を生成する。 | `Requirement` | 到達不能状態・Sink 状態の判定、Mermaid 構文の妥当性。 |
| **REQ-CORE-062** | **Journey シミュレーション:** `JourneySimulator` が初期状態展開・`FromValue` 一致検証を行い、`Passed` / `Blocked` / `StateMismatch` / `PreconditionFailed` を正確に判定する。 | `Requirement` | 4 種類のシミュレーション結果の境界確認。 |
| **REQ-CORE-063** | **テスト仕様導出 ＆ 3 形式エクスポート:** `TestSpecificationGenerator`（全要求再評価・決定論的 ID 採番・2 次元状態遷移マトリクス）および `GherkinTestExporter` / `CsvTestExporter`（RFC 4180・UTF-8 BOM）/ `MarkdownTestExporter` が決定論的にテスト仕様を出力する。 | `Requirement` | 3 形式のフォーマット準拠（RFC 4180、BOM、Gherkin 構文）と ID 決定論性。 |
| **REQ-CORE-064** | **SysML 要求図 ＆ SysML v2 (`.sysml`) 出力:** `SysmlRequirementDiagramRenderer` および `SysmlV2Exporter`（ASCII 識別子サニタイザ、`Full` / `RequirementsOnly` / `StateMachinesOnly`）が有効なモデルを出力する。 | `Requirement` | 非 ASCII 識別子のサニタイズと 3 モードの出力切替。 |
| **REQ-CORE-065** | **Glossary 転送 ＆ Knowledge Graph DTO:** `GlossaryTransfer` による単体入出力、および `KnowledgeGraphViewModelBuilder` による System / Actor ノイズ除外グラフ構築が正常動作する。 | `Requirement` | インポート/エクスポートの往復一致とノイズノード除外の確認。 |

---

## 8. オフライン耐性・CI 品質ゲート

| ID | 要件 | テスト種別 | 検証ポイント |
| :--- | :--- | :--- | :--- |
| **REQ-INFRA-001** | **完全オフライン動作:** `src/ReqPipeline.Web/` 内に外部 CDN 参照（`cdn.jsdelivr.net`, `unpkg.com`, `cdnjs.cloudflare.com`, `fonts.googleapis.com` 等、`VERSIONS.md` を除く）が存在しない。Mermaid / Cytoscape.js は `wwwroot/lib/` にローカル同梱される。 | `CI-Gate` | GitHub Actions 上での `grep` 検知による回帰防止（現状 0 件達成済み）。 |
| **REQ-INFRA-002** | **ビルド・テストゼロ警告ゲート:** ソリューション全体で `dotnet build -p:TreatWarningsAsErrors=true` が 0 warnings / 0 errors で通り、`dotnet test` が全件パスする（`src/ReqPipeline.Api` の `NU1903` 解消を含む）。 | `CI-Gate` | Push / PR 時の必須ゲート（`net10.0`）。 |
| **REQ-INFRA-003** | **ドキュメント厳格ビルド:** `mkdocs build --strict` が 0 warnings / 0 errors で通る。 | `CI-Gate` | リンク切れ・設定不備の自動検知。 |

---

## 9. テスト実行レイヤー（CI 運用方針）

| レイヤー | 実行タイミング | 対象フィルタ例 |
| :--- | :--- | :--- |
| **常時必須ゲート** | すべての Push / PR (`main`) | `dotnet test`（既存単体テスト + `Category=Requirement` + `Category=Adversarial` + 軽量 `Category=PBT`） |
| **品質強化ゲート（任意）** | 週次 / 手動トリガー | 高反復 PBT / Stryker.NET ミューテーションテスト |