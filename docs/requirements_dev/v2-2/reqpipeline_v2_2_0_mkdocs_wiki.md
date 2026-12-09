# ReqPipeline V2.2.0 MkDocs Wiki 構築仕様書

**Material for MkDocs による公式ドキュメントサイト構築 ＋ コア 3 ページ＆チュートリアル整備**

- **対象バージョン:** `v2.2.0`（English-First Edition）
- **目的:** リポジトリ内の Markdown を正本として、GitHub Pages 上に読みやすい英語公式ドキュメントサイト（Wiki）を自動公開する。
- **対象外:** アプリケーション本体（`src/`）のコード変更は行わない。`docs/requirements_dev/` 配下の開発用仕様書は公開対象から除外する。

---

## 1. ディレクトリ構成

開発用仕様書（`docs/requirements_dev/`）と公開用ドキュメント（`docs/wiki/`）を明確に分離する。

```text
ReqPipeline/
├── mkdocs.yml                         # Material for MkDocs 設定
├── .github/workflows/docs.yml         # GitHub Pages 自動ビルド＆デプロイ
├── README.md                          # 公式ドキュメント・チュートリアルへのリンクを追加
└── docs/
    ├── requirements_dev/              # 開発用仕様書（MkDocs ビルド対象外）
    └── wiki/                          # MkDocs 公開ルート（docs_dir）
        ├── assets/images/             # チュートリアル用スクリーンショット (.png)
        ├── index.md                   # Home（概要・全体図・v2.1.0 日本語版案内）
        ├── tutorial.md                # Getting Started & Tutorial（Antigravity 案）
        ├── philosophy.md              # Background & Philosophy（USDM × WDD × SysML v2）
        └── modeling-guide.md          # Modeling Guide（6ステップ・4つの指針・アンチパターン）
```

---

## 2. MkDocs ＆ GitHub Actions 設定

### 2.1 `mkdocs.yml`（リポジトリルートに配置）

```yaml
site_name: ReqPipeline
site_description: Local-first, deterministic requirements engineering workbench (USDM × WDD × SysML v2)
site_url: https://boxdate.github.io/ReqPipeline/
repo_url: https://github.com/boxdate/ReqPipeline
repo_name: boxdate/ReqPipeline
docs_dir: docs/wiki

theme:
  name: material
  palette:
    - scheme: default
      primary: teal
      accent: amber
      toggle:
        icon: material/brightness-7
        name: Switch to dark mode
    - scheme: slate
      primary: teal
      accent: amber
      toggle:
        icon: material/brightness-4
        name: Switch to light mode
  features:
    - navigation.instant
    - navigation.sections
    - navigation.top
    - search.suggest
    - content.code.copy

markdown_extensions:
  - admonition
  - tables
  - toc:
      permalink: true
  - pymdownx.details
  - pymdownx.superfences:
      custom_fences:
        - name: mermaid
          class: mermaid
          format: !!python/name:pymdownx.superfences.fence_code_format

nav:
  - Home: index.md
  - Quick Start & Tutorial: tutorial.md
  - Background & Philosophy: philosophy.md
  - Modeling Guide: modeling-guide.md
```

### 2.2 `.github/workflows/docs.yml`

`main` ブランチへの push（`docs/wiki/**` または `mkdocs.yml` の変更時、および手動トリガー `workflow_dispatch`）で `gh-pages` ブランチへ自動デプロイする。

```yaml
name: Deploy MkDocs

on:
  push:
    branches:
      - main
    paths:
      - "docs/wiki/**"
      - "mkdocs.yml"
      - ".github/workflows/docs.yml"
  workflow_dispatch:

permissions:
  contents: write

jobs:
  deploy:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-python@v5
        with:
          python-version: "3.12"
      - name: Install MkDocs Material
        run: pip install mkdocs-material
      - name: Deploy to GitHub Pages
        run: mkdocs gh-deploy --force
```

> **GitHub 側設定メモ:** 初回デプロイ後、リポジトリの `Settings > Pages > Build and deployment` で `Source: Deploy from a branch`、`Branch: gh-pages / (root)` を選択する。

---

## 3. `docs/wiki/tutorial.md` 作成仕様（Antigravity 執筆対象）

コードベース（v2.2.0 の実 UI ラベル・`DoorLock` サンプルの実際の ID・Linter コード）と 100% 一致する英語チュートリアルを以下の構成で作成する。

### 構成要件
1. **Installation (30 Seconds)**
   - 前提条件（.NET SDK バージョンを実プロジェクト `.csproj` に合わせる）
   - `git clone` → `dotnet run --project src/ReqPipeline.Web` → ブラウザで開く手順（コピペ可能なコードブロック）
2. **Part 1: 3-Minute Guided Tour (`DoorLock` Sample)**
   - 5 つの "Aha!" モーメントを、実際のボタン名・タブ名・ID を使ってステップバイステップで案内する：
     1. **Graph タブ:** `AC-001` をクリック → 上流（青）・下流（ティール）・共有状態経由の **Lateral Impact（アンバー破線 → `AC-002`）** を体験
     2. **Workbench タブ:** 通常施錠の前提条件（`DoorAjarState == Closed`）をわざと外す → **`LINT-008`（衝突エラー）** が即座に赤く点灯するのを体験（確認後に元に戻す手順も記載）
     3. **Spec / FSM タブ:** 同じ単一正本から `Document` / `SysML Diagram` / `SysML v2 (.sysml)` / `State Diagram` が 1 クリックで切り替わるのを体験
     4. **Journey タブ:** `InitialStates` を切り替えて **`BLOCKED`（安全インターロック発動）** を体験
     5. **Tests タブ:** 2 次元マトリクスのセルをクリックして、全要求再評価された `GIVEN / WHEN / THEN` と Gherkin / CSV エクスポートを確認
3. **Part 2: 5-Minute Build from Scratch (`+ New Project...`)**
   - 空プロジェクト作成（`Template Language: English`）→ `Glossary`（3 語彙）→ `Behaviors`（`Load Standard CRUD Verbs`）→ `Workbench`（`Rationale` → `Composite` → `Atomic` → `AC`）→ `Export JSON` までの最小手順。
   - 末尾に **[Modeling Guide](modeling-guide.md)** への導線リンクを配置する。
4. **図解（Mermaid ダイアグラム）＆ 操作画面スクリーンショットの組み込み**
   - **Mermaid 図:** `mkdocs.yml` で有効化済みの `mermaid` コードブロックを活用し、Part 1（`AC-001` の 3 方向インパクトと `LINT-008` 衝突の仕組み）および Part 2（ゼロから構築する最小フロー）にそれぞれ分かりやすい Mermaid 図を 1〜2 点ずつ配置する。
   - **操作画面スクリーンショット（`docs/wiki/assets/images/`）:** `dotnet run --project src/ReqPipeline.Web` で実アプリを起動し、ブラウザで以下の代表画面を撮影して `tutorial.md` に相対パス（`![...](assets/images/...)`）で埋め込む：
     1. `graph-lateral-impact.png`: `DoorLock` サンプルの `/graph` で `AC-001` をクリックし、3 方向ハイライト＋右ペインインスペクタが表示された状態
     2. `workbench-lint008.png`: `Workbench` で前提条件を外して `LINT-008` 衝突エラーが点灯した状態
     3. `spec-sysml-diagram.png`: `Spec` タブの `SysML Diagram`（または `SysML v2 (.sysml)`）表示状態
     4. `tests-matrix.png`: `Tests` タブの 2 次元状態遷移マトリクス＋セルクリック詳細展開状態
     5. `new-project-modal.png`（Part 2 入口）: プロジェクトスイッチャーから `+ New Project...` を開いたモーダル（`Template Language: English / Japanese` の選択状態が見える画面）
     6. `scratch-workbench-result.png`（Part 2 完成形）: ゼロから 1 件構築した直後の `Workbench`（スロット入力＋右ペインの英語 EARS 自動生成プレビュー）

---

## 4. コア 3 ページの確定本文（そのまま配置）

以下の 3 ファイルはそのまま `docs/wiki/` 配下へ配置する。必要に応じて、`index.md` 内のリンク（`tutorial.md` へのリンク等）を実ファイル名に合わせて整合させること。

### 4.1 `docs/wiki/index.md`

````markdown
# ReqPipeline

**A lightweight, local-first requirements engineering workbench that turns a single structured JSON model into synchronized EARS specifications, SysML diagrams, SysML v2 text, impact graphs, and test cases.**

> **Looking for the Japanese UI?**
> Starting from `v2.2.0`, ReqPipeline is English-first. For the frozen Japanese UI edition, see [release v2.1.0](https://github.com/boxdate/ReqPipeline/releases/tag/v2.1.0).
> *(Note: `v2.2.0` still supports Japanese EARS and test wording templates per document via `Template Language: Japanese`.)*

---

## Why ReqPipeline?

In real-world systems and embedded software engineering, specifications, diagrams, state machines, and test cases constantly drift out of sync. Heavy MBSE suites solve part of this problem, but come with steep licensing, vendor lock-in, and high setup friction.

**ReqPipeline takes a deterministic, single-source-of-truth approach.** You author structured domain models once in a portable JSON file (`Schema v2.2`), and ReqPipeline deterministically projects every artifact from it—completely locally, with zero cloud dependency or non-deterministic AI generation in the core engine.

```mermaid
flowchart LR
    JSON["Single Source of Truth<br/>KnowledgeGraphDocument (.json)"]
    JSON --> EARS["Spec View<br/>USDM + EARS"]
    JSON --> SYSML_D["SysML Diagram<br/>Requirements & «verify»"]
    JSON --> SYSML_T["SysML v2 Text<br/>(.sysml Export)"]
    JSON --> FSM["FSM View<br/>State Transitions"]
    JSON --> GRAPH["Knowledge Graph<br/>3-Way Impact Analysis"]
    JSON --> TEST["Test View<br/>AC-Grouped Test Cases"]
```

---

## Key Capabilities

* **Rationale-First Hierarchy (USDM-inspired):** Trace every requirement back to its *Why* (`Rationale`), organized into `Composite` groups and `Atomic` EARS statements (including explicit `Prohibit` safety constraints).
* **Achievement Criteria Hub (WDD):** Connect requirements (realization) and verification (E2E Journeys / test cases) through many-to-many **Achievement Criteria (`AC`)**.
* **SysML v2 Native Export (`.sysml`):** Deterministically export your Glossary, Requirements, Verifications, and State Machines into clean, Git-diffable SysML v2 textual notation.
* **3-Way Impact Graph (`/graph`):** Click any AC or domain term to highlight **Upstream** specifications, **Downstream** verification, and **Lateral Impact** across other ACs via shared state variables or domain objects.
* **Deterministic Static Linter:** Catch unrealized ACs, unverified ACs, unassigned requirements, and dangling references instantly.
* **Local-First & Portable:** Runs on your machine as a lightweight .NET Blazor app. Your specifications stay in plain JSON and `.sysml` files under your own version control.

---

## Documentation Map

| Guide | What You Will Learn |
| :--- | :--- |
| **[Quick Start & Tutorial](tutorial.md)** | Install ReqPipeline locally, experience 5 "Aha!" moments with the `DoorLock` sample in 3 minutes, and build your first spec from scratch in 5 minutes. |
| **[Background & Philosophy](philosophy.md)** | Why deterministic modeling matters, and how USDM, WDD, EARS, and SysML v2 fit together. |
| **[Modeling Guide](modeling-guide.md)** | Practical 6-step workflow, 4 modeling heuristics, and common anti-patterns to avoid. |
````

---

### 4.2 `docs/wiki/philosophy.md`

````markdown
# Background & Philosophy

ReqPipeline was born out of practical friction in automotive and embedded software development: **documents rot the moment they are written, spreadsheets hide cross-cutting side effects, and heavyweight MBSE tools are often too slow for day-to-day iterative design.**

Its architecture rests on four core design principles.

---

## 1. Deterministic Core, Bounded AI

Large Language Models are excellent for early brainstorming and exploring ambiguous ideas, but **specification verification and traceability must never be probabilistic.**

* ReqPipeline contains **no LLM calls in its core pipeline**.
* Every EARS sentence, SysML diagram, `.sysml` file, impact graph, lint error, and test outline is generated deterministically from typed data structures.
* If you use an AI assistant upstream (e.g., to draft ideas from workshops or meeting notes), ReqPipeline acts as the strict compiler downstream—turning rough drafts into an explicit checklist of missing terms, broken links, and unverified criteria.

---

## 2. Rationale-First Requirements (USDM Influence)

Traditional requirement lists often degrade into flat rows of *"The system shall do X"* with no record of **why** `X` exists. When change requests arrive months later, nobody knows whether a constraint is still valid.

ReqPipeline adopts the structural philosophy of **USDM (Universal Specification Describing Manner)**, a methodology widely proven in Japanese embedded and enterprise engineering:

1. **Rationale (`RAT-*`) comes first:** Capture the underlying user need, safety concern, or business reason before writing functional specs.
2. **Composite Requirements (`REQ-*`):** Group related behaviors at a human-readable capability level.
3. **Atomic Requirements (`REQ-*-*`):** Break each group down into unambiguous, single-responsibility **EARS** (Easy Approach to Requirements Syntax) statements bound directly to Glossary terms and explicit `Prohibit` constraints.

---

## 3. Achievement Criteria as a Many-to-Many Hub (WDD)

Simple 1-to-1 traceability matrices (`1 Requirement → 1 Test`) break down quickly in real systems. A single safety goal—such as *"prevent unsafe door locking while a door is ajar or the vehicle is moving"*—often spans multiple functional requirements and multiple verification scenarios.

ReqPipeline implements **WDD (Why / Wai-Gaya Driven Development)** by placing **Achievement Criteria (`AC`)** at the center of a bow-tie graph:

```mermaid
flowchart LR
    RAT["Rationale (Why)"] --> COMP["Composite Requirements<br/>(Realization Side)"]
    COMP <-->|"M:N «verify»"| AC["Achievement Criteria (AC)<br/>Central Value Hub"]
    AC <-->|"M:N «test»"| JRN["Journeys & Tests<br/>(Verification Side)"]
```

### Why "Achievement Criteria" Instead of "Acceptance Criteria"?

The naming is intentional. *"Acceptance"* implies a passive handoff checklist at the end of a sprint. **Achievement Criteria** frame the target as an active engineering outcome the team commits to achieving—combining functional realization, E2E verification, viewpoint tags (`Normal`, `Prohibit`, `Safety`, `Fault`), and pragmatic manual verification notes.

---

## 4. Bridging Lightweight Editing and Industry-Standard MBSE

Engineers should not have to choose between an approachable daily workflow and formal MBSE standards.

With **SysML v2**, textual notation is now a first-class, standard model representation rather than unreadable XML/XMI. Because ReqPipeline stores typed Glossaries, Requirements, Verifications, and State Machines, it can project the exact same model into:

* **Browser-native diagrams** (Mermaid & Cytoscape.js) for instant daily feedback.
* **Standard SysML v2 (`.sysml`)** for Git code review or handoff into formal SysML v2 ecosystems (such as SysIDE, SysON, or enterprise MBSE platforms).
````

---

### 4.3 `docs/wiki/modeling-guide.md`

````markdown
# Modeling Guide

This guide walks through the recommended workflow for modeling a system from scratch in ReqPipeline—along with practical heuristics to keep your models clean, readable, and useful as they grow.

---

## The 6-Step Modeling Workflow

When starting from `+ New Project...`, follow this order so each layer naturally constrains the next:

### Step 1: Fix Your Vocabulary (`Glossary` & `Behaviors`)
Before writing requirements, define the nouns and verbs of your domain.

* **Glossary:** Register your `System`, `Actor`, `DomainObject`, `Event`, `Attribute`, and `LifecycleState` / `StateVariable` (including discrete states such as `Unlocked`, `Locked`, `Fault`).
* **Behaviors:** Define reusable action verbs (or click **Load Standard CRUD Verbs** for typical web/business services).

> **Tip:** Getting state variables and events into the Glossary first eliminates synonym drift (e.g., calling the same signal *"Door Open"*, *"Ajar"*, and *"Not Closed"* across three specs).

### Step 2: Capture the "Why" (`Workbench` → `Rationales`)
Create one `Rationale` (`RAT-*`) per stakeholder goal, user story, or safety concern. Keep it focused on intent and context—not implementation details.

### Step 3: Define Value Targets (`Workbench` → `Achievement Criteria`)
Before diving into low-level conditions, create `Achievement Criteria` (`AC-*`) under each Rationale.

* Give each AC a clear outcome statement.
* Tag it with **Viewpoint Tags** (e.g., `Normal`, `Prohibit`, `Safety`, `Fault`, `Timing`) so coverage gaps are visible early.

### Step 4: Decompose into Composite & Atomic EARS (`Workbench`)
Create `Composite` requirements (`REQ-*`) to realize your ACs, then decompose them into `Atomic` EARS requirements bound to Glossary states, events, and behaviors.

* Link `Composite` requirements to `AC`s (many-to-many links are encouraged where requirements collaborate on a shared goal).
* Model safety interlocks and forbidden transitions explicitly as **`Prohibit`** atomic requirements rather than burying them in free-text notes.

### Step 5: Model Transitions & Verification (`FSM` & `Journey`)
* **FSM:** Define state transitions (`From` → `Event` / `Guard` → `To`) using your Glossary terms. Check the **FSM** tab to confirm there are no unintended dead ends or missing interlocks.
* **Journey:** Build E2E `Given / When / Then` scenarios (`JRN-*`) and link them to your ACs.

### Step 6: Inspect Gaps & Side Effects (`Tests`, `Spec`, & `Graph`)
1. Resolve `LINT-*` and `AC-*` warnings (`Unrealized AC`, `Unverified AC`, `Unassigned Composite`).
2. Open **`Graph`** (`/graph`) and click each AC—check the **amber dashed lines (`Lateral Impact`)** to see if modifying one AC risks breaking another through a shared state variable.
3. Open **`Spec`** (`/spec`) to review the SysML Requirement Diagram and export your **SysML v2 (`.sysml`)** model.

---

## 4 Practical Modeling Heuristics

### 1. Design Many-to-Many ACs Deliberately
Do not force a 1:1 ratio between Requirements and ACs.

In the built-in **DoorLock** sample, `AC-002` (*Safety interlock against ajar-door locking and driving-speed unlocking*) links to **both** `REQ-001` (normal lock control) and `REQ-002` (safety interlock). This explicitly tells reviewers that changing normal lock behavior must also be re-verified against the safety interlock AC.

### 2. Understand Why `System` and `Actor` Are Excluded from Lateral Impact
In `/graph`, **Lateral Impact** connects two ACs only when their underlying requirements share a **`StateVariable`**, **`LifecycleState`**, **`DomainObject`**, **`Attribute`**, or **`Event`**.

`System` (e.g., `DoorLockECU`) and `Actor` (e.g., `Driver`) are intentionally excluded from lateral impact calculation. Almost every requirement touches the same ECU or user—including them would turn the graph into an unreadable complete graph and bury real state coupling.

### 3. Know What *Not* to Model Formally
Trying to force every physical or non-discrete phenomenon into a state machine makes the model brittle and unreadable.

For behaviors outside discrete logic—such as **mechanical switch bounce**, **simultaneous button presses**, **thermal limits**, or **EMC noise**—keep the formal FSM clean and record the check in the AC's **`Manual Verification Note`** with a descriptive viewpoint tag (e.g., `Physical:Bounce`). ReqPipeline preserves these notes across Linter checks, Test views, and SysML v2 comments without cluttering your state machine.

### 4. Use `Graph` Reviews Before Committing Spec Changes
Before finalizing a requirement edit:
1. Click the modified **`Glossary`** state variable (e.g., `DoorAjarState`) in `/graph`.
2. Inspect every highlighted downstream `Atomic` → `Composite` → `AC` → `Journey`.
3. Treat that highlighted set as your minimum regression review scope.

---

## Common Anti-Patterns to Avoid

| Anti-Pattern | Symptom in ReqPipeline | Better Practice |
| :--- | :--- | :--- |
| **Writing free text instead of Glossary links** | `/graph` shows no `Lateral Impact`; FSM and Spec drift apart. | Bind triggers, guards, and states to `Glossary` terms. |
| **Giant single Composite for the whole system** | Every AC points to one `REQ-001`; impact analysis loses precision. | Split `Composite` requirements by cohesive capability or safety concern. |
| **Hiding safety interlocks in descriptions** | `SysML Diagram` has no `«prohibit»` nodes; FSM misses blocked transitions. | Create explicit `Prohibit` atomic requirements linked to the relevant state/event. |
| **Over-modeling physical phenomena in FSM** | State explosion and unreadable Mermaid diagrams. | Use `Manual Verification Note` + `Viewpoint Tags` on the AC. |
````

---

## 5. `README.md` 連携 ＆ 受け入れ基準（Definition of Done）

- [ ] `mkdocs.yml` と `.github/workflows/docs.yml` がリポジトリに配置されている。
- [ ] `docs/wiki/` に `index.md`, `tutorial.md`, `philosophy.md`, `modeling-guide.md` の 4 ファイルが配置され、ページ間の相対リンク切れがない。
- [ ] `docs/wiki/tutorial.md` 内のタブ名・ボタン名・サンプル ID・Linter コード（`LINT-008` 等）が v2.2.0 の実コードと完全に一致している。
- [ ] `README.md` の冒頭または Documentation セクションから、GitHub Pages（`https://boxdate.github.io/ReqPipeline/`）および `docs/wiki/tutorial.md` へリンクされている。
- [ ] `docs/requirements_dev/` 配下の開発用仕様書が MkDocs ビルド対象外になっている。
- [ ] （ローカルに Python がある場合）`mkdocs build --strict` が警告・エラー 0 で通る（環境がない場合は YAML 構文とリンク整合を目視確認する）。