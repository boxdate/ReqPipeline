# ReqPipeline V2.3.0

[![CI](https://github.com/boxdate/ReqPipeline/actions/workflows/ci.yml/badge.svg)](https://github.com/boxdate/ReqPipeline/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-10.0-purple.svg)](https://dotnet.microsoft.com/)
[![Blazor](https://img.shields.io/badge/Blazor-Interactive_Server-512BD4.svg)](https://dotnet.microsoft.com/apps/aspnet/web-apps/blazor)
[![Docs](https://img.shields.io/badge/Docs-GitHub_Pages-009688.svg)](https://boxdate.github.io/ReqPipeline/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

> **Official Documentation (Wiki):** [https://boxdate.github.io/ReqPipeline/](https://boxdate.github.io/ReqPipeline/) — start with the **[Quick Start & Tutorial](docs/wiki/tutorial.md)**, **[Background & Philosophy](docs/wiki/philosophy.md)**, and **[Modeling Guide](docs/wiki/modeling-guide.md)**.
> Looking for the Japanese UI? See release [v2.1.0](https://github.com/boxdate/ReqPipeline/releases/tag/v2.1.0).

**ReqPipeline V2.3.0** is an English-first, **100% offline-capable** deterministic requirements workbench, XDDP change-impact analyzer, Spec-Driven AI implementation bridge, MBSE / SysML v2 exporter, and 3DEX-style interactive knowledge graph suite. From a single strongly-typed JSON source of truth (full backward compatibility with `SchemaVersion` `"2.0"`, `"2.1"`, and `"2.2"`), it deterministically projects **EARS Specifications**, **SysML Requirement Diagrams**, **Finite State Machines (FSM)**, **SysML v2 (`.sysml`)**, an interactive **Knowledge Graph with Linter Overlay (`/graph`)**, **XDDP Spec Diff & Regression Scope (`/diff`)**, **Create / Delta Spec Packets (`.md` / `.json`)**, and **Unit / Component / E2E Test Cases** — with zero LLM hallucinations, zero external CDN requests, and zero external database dependencies.

![ReqPipeline V2.3 DEMO](docs/images/demo_v2_3.gif)

---

## Key Capabilities

From a single JSON source of truth (`KnowledgeGraphDocument`), ReqPipeline deterministically produces:

* **Structured EARS Specifications (`/spec`)**: Mavin-style EARS requirements (`Ubiquitous`, `Event-Driven`, `State-Driven`, `Unwanted / Prohibit`, `Optional Feature`) backed by a closed `Glossary` and user-defined `BehaviorCatalog`.
* **Per-Document Template Language (`en` / `ja`)**: The UI, linter, and bundled samples are English-first, while each project can select `English (Default)` or `Japanese (EARS / Test Templates)` for generated EARS statements and test case wording. Legacy `v2.0` / `v2.1` JSON files without a `language` field automatically default to `"ja"`.
* **SysML Requirement Diagrams & SysML v2 Export (`/spec`, `/fsm`)**: Live Mermaid requirement diagrams (solid decomposition × dashed `«verify»` / `«test»`) and deterministic **SysML v2** textual notation (`.sysml`) covering `part def`, `item def`, `attribute def`, `concern def`, `requirement`, `verification`, and `state def`.
* **3DEX-Style Interactive Knowledge Graph & Linter Overlay (`/graph`)**: Cytoscape.js + `dagre` hierarchical graph with 3-direction impact highlighting (**Upstream**, **Downstream**, and **Lateral Impact** via shared Glossary terms), plus **`GraphLintOverlay`** severity rings (`#DC2626` Error + `!` badge + dashed `LINT-008` conflict edge / `#D97706` Warning + dot badge), **`Show Lint Issues`** & **`Focus Issues Only`** (20% dimming), and quick-fix navigation.
* **XDDP Spec Diff & Regression Scope (`/diff`)**: Stateless ID-keyed structural diff against any Git-backed baseline `.json` or browser-pinned **`Pin Current as Baseline`** snapshot, computing `Added / Modified / Deleted` entities, Direct + Lateral impacted ACs, orphan reference warnings, and copyable `dotnet test --filter` commands.
* **Spec Packet & Impact Subgraph Export (Create & Delta Mode)**: Deterministic Markdown Spec Packets (`.md`) and pruned Impact Subgraph JSON (`.json`) for AI coding agents and engineers—complete with `Lint Status` quality gate, automatic Controlled vs. Observed state classification, centralized `PROHIBIT` safety invariants, exhaustive Cartesian truth tables (≤ 64 cells), and `[OUT OF SCOPE FOR AUTOMATION]` boundaries.
* **100% Offline Air-Gapped Support**: Mermaid, Cytoscape.js, and `dagre` are bundled locally under `src/ReqPipeline.Web/wwwroot/lib/`—**0 external HTTP requests** across all 9 tabs.
* **Deterministic Static Verification (`GraphLinter`)**: Catches missing references, type mismatches, logical domain violations, precondition/behavior conflicts (`LINT-008`), unreachable or dead-end FSM states (`LINT-012`), unused or deprecated glossary terms (`LINT-011`, `LINT-013`), and AC realization/verification gaps (`AC-ERR-*`, `AC-WARN-*`).
* **Deterministic Test Case Derivation (`/tests`)**: Auto-derives Unit (1-condition negation & safety interlocks with full-requirement re-evaluation), Component (interactive 2D FSM transition matrices), and E2E (Journey) test cases, exportable to **Gherkin (`.feature`)**, **CSV (UTF-8 BOM / RFC 4180)**, and **Markdown**.

---

## Methodology: USDM × WDD × MBSE

ReqPipeline integrates two practical Japanese requirements-engineering practices into a formal MBSE workflow:

1. **USDM (Universal Specification Describing Manner)**: Enforces a **Rationale-first** hierarchy (`Rationale → Composite Requirement → Atomic Requirement`). Every top-level requirement must trace back to an explicit *Why / User Story*, and high-level composite requirements are decomposed into verifiable atomic behaviors before implementation begins.
2. **WDD (Why-Driven Development) Achievement Criteria (`AC`)**: Introduces **Achievement Criteria (AC)** as a first-class **many-to-many traceability hub** between realizing `Composite Requirements` and verifying `E2E Journeys` (or `Manual Verification Notes` for physical/bench checks outside discrete logic). Because ACs resolve down to shared domain states and events in the `Glossary`, ReqPipeline automatically surfaces **Lateral Impact**—cross-cutting ripple effects between seemingly independent features that touch the same state variables.

---

## Quick Start

### Prerequisites

* [**.NET 10.0 SDK**](https://dotnet.microsoft.com/download/dotnet/10.0) (Windows, macOS, or Linux — no external database or LLM required)

### Run Tests & Launch Workbench

```bash
git clone https://github.com/boxdate/ReqPipeline.git
cd ReqPipeline

# Run the unit test suite (158 xUnit tests: Requirement, PBT, Adversarial)
dotnet test

# Launch the Blazor Web Workbench (default: http://localhost:5087)
dotnet run --project src/ReqPipeline.Web
```

### Try Lateral Impact in 3 Steps

1. Open the header **Project Switcher** and select **`DoorLock (Embedded Safety)`**.
2. Navigate to the **`Graph`** tab (`/graph`).
3. Click **`AC-001`** (either on the canvas or via **AC Quick Pivot** in the right inspector) to see **Upstream**, **Downstream**, and the warm-amber dashed **Lateral Impact** edge to **`AC-002`** via shared terms (`Door Lock State`, `Door Ajar State`, `Driving State`).

---

## 9-Tab Web Workbench

The header provides 9 tabs (`Workbench`, `Glossary`, `Behaviors`, `Spec`, `FSM`, `Journey`, `Tests`, `Graph`, `Diff`) in a single non-wrapping row at `1280×800`, real-time `Errors` / `Warnings` badges, a **Project Switcher** (`+ New Project...` with `Template Language`, bundled samples, local draft auto-save/restore, and unsaved-changes guard), and **Import JSON / Export JSON**:

1. **Workbench (`/`)**: Switch between **Requirements** and **Achievement Criteria (AC)** trees, edit structured EARS slots or Escape Hatch records, toggle `EARS: EN / JA` template language, and inspect live `GraphLinter` diagnostics.
2. **Glossary (`/glossary`)**: Manage approved terms (`System`, `Actor`, `DomainObject`, `LifecycleState`, `StateVariable`, `Attribute`, `Event`), `Boolean` / `Enum` domains, `Unit`, `AbstractionNote`, `DeprecatedLabels`, and Glossary JSON import/export.
3. **Behaviors (`/behaviors`)**: Define domain-specific verbs mapped to the 4 `SemanticEffect` primitives (`MutateState`, `ManageEntity`, `EmitAction`, `Prohibit`), or load the 6 standard CRUD verb presets.
4. **Spec (`/spec`, alias `/usdm`)**: 3-mode viewer — **Document** (structured preview & Markdown), **SysML Diagram** (Mermaid with Rationale filter, layer toggles, and `.mmd` / SVG export), and **SysML v2 (`.sysml`)** with scope selection (`Full Model`, `Requirements & Verification`, `State Machines Only`).
5. **FSM (`/fsm`)**: 2-mode viewer — **State Diagram** (live Mermaid `stateDiagram-v2`, state health table, transition table) and **SysML v2 (`.sysml`)** state machine export.
6. **Journey (`/journey`)**: Author and simulate deterministic multi-step E2E scenarios (`Initial States` + `Steps`) to verify state handoffs (`PASS`), mismatches (`STATE MISMATCH`), and safety interlocks (`BLOCKED`).
7. **Tests (`/tests`)**: Inspect derived test cases grouped by **Achievement Criteria (AC)**, **Unassigned to AC**, **FSM Transition Matrices** (interactive 2D matrix with undefined-cell highlighting), and **E2E Scenarios**, with **Markdown**, **CSV (UTF-8 BOM)**, and **Gherkin (`.feature`)** export.
8. **Graph (`/graph`)**: Explore the full dependency network with layer toggles (`Atomic`, `Glossary`, `Lateral Impact`, `E2E / Tests`), Linter overlay controls (`Show Lint Issues`, `Focus Issues Only`), node-level diagnostics with quick-fix links, and **Create Mode Spec Packet (`.md`) / Impact Subgraph (`.json`)** export with Lint Quality Gate confirmation.
9. **Diff (`/diff`)**: Compare the working model against any baseline `.json`, a locally pinned snapshot (`Pin Current as Baseline`), or the bundled **DoorLock v1.0 Baseline** fixture; review Direct + Lateral impacted ACs, copy `dotnet test --filter`, and export **Delta Mode Spec Packet (`.md`) / Impact Subgraph (`.json`)**.

---

## Bundled Sample Datasets (Schema `2.2` / `2.3`, English)

| Sample | File | Domain | Verbs in `BehaviorCatalog` | Highlights |
| --- | --- | --- | --- | --- |
| **DoorLock (Embedded Safety)** | `samples/doorlock-sample.v2.json` | Automotive Door Lock Control System | `BEH-LOCK`, `BEH-UNLOCK`, `BEH-CHIME`, `BEH-RECORD-DTC`, `BEH-INTERLOCK` | Cyclic `Unlocked ⇄ Locked` FSM, ajar-door lock & driving-speed unlock interlocks (`LINT-008` fires if preconditions are removed), many-to-many `AC-002 → REQ-002 & REQ-001`, `AC-001 ↔ AC-002` Lateral Impact (`AC-003` isolated) |
| **DoorLock v1.0 Baseline (Diff Fixture)** | `samples/doorlock-sample.v2.baseline.json` | DoorLock v1.0.0 Baseline | Same as DoorLock | One-click `/diff` baseline fixture demonstrating `Added / Modified` diffing, Direct/Lateral AC impact, and Delta Spec Packet export |
| **CRUD (Web Business)** | `samples/crud-sample.v2.json` | Customer Management CRUD Service | `BEH-CREATE`, `BEH-DELETE`, `BEH-SET`, `BEH-TRANSITION`, `BEH-DISPLAY`, `BEH-PROHIBIT` | 4-state screen lifecycle (`List`, `Create`, `Detail`, `Edit`), non-Admin delete prohibition (`JRN-002` `BLOCKED`), `AC-001 ↔ AC-002` Lateral Impact via `Customer` & `ScreenState` |

---

## Project Structure

* `src/ReqPipeline.Core/`: Schema `2.2`/`2.3` Domain AST (`KnowledgeGraphDocument`, `AchievementCriterion`, `BehaviorCatalogModels`), `Diff/` (`SpecDiffEngine`, `ChangeImpactAnalyzer`), `Export/` (`StateRoleClassifier`, `StateSpaceExpander`, `SpecPacketExporter`), `Graph/` (`GraphLintOverlay`), `AcTraceabilityAnalyzer`, `KnowledgeGraphViewModelBuilder`, `GraphLinter`, `FsmGraphBuilder`, `JourneySimulator`, `Testing` (`TestSpecificationGenerator`, `GherkinTestExporter`, `CsvTestExporter`, `MarkdownTestExporter`), and renderers (`RequirementRenderer`, `EnglishRequirementRenderer`, `JapaneseRequirementRenderer`, `UsdmMarkdownRenderer`, `FsmMermaidRenderer`, `SysmlRequirementDiagramRenderer`, `SysmlV2Exporter`).
* `src/ReqPipeline.Web/`: Blazor Interactive Server Workbench (`Home`, `GlossaryEditor`, `BehaviorsEditor`, `UsdmView`, `FsmView`, `JourneyView`, `TestView`, `Graph`, `DiffView`, shared `EmptyState`, `SysmlCodeViewer`, `UiIcon`) with locally bundled offline assets in `wwwroot/lib/`.
* `tests/ReqPipeline.UnitTests/`: 158 xUnit tests (`Requirement`, `PBT` via CsCheck, and `Adversarial`) covering Schema compatibility, `SpecDiffEngine`, `ChangeImpactAnalyzer`, `StateRoleClassifier`, `StateSpaceExpander`, `SpecPacketExporter`, `GraphLintOverlay`, AC Traceability, `GraphLinter`, `FsmGraphBuilder`, `JourneySimulator`, SysML diagram & SysML v2 export, `KnowledgeGraphViewModelBuilder`, `TestSpecificationGenerator`, and bundled sample datasets.
* `samples/`: Native English sample documents (`doorlock-sample.v2.json`, `doorlock-sample.v2.baseline.json`, `crud-sample.v2.json`).
* `docs/wiki/`: Official MkDocs Material documentation source ([GitHub Pages](https://boxdate.github.io/ReqPipeline/), [Quick Start & Tutorial](docs/wiki/tutorial.md)).
* `docs/requirements_dev/`: Internal design notes and versioned implementation specifications (excluded from MkDocs builds).

---

## Contributing

Contributions are welcome!

1. Fork this repository and create a feature branch (`git checkout -b feature/my-feature`).
2. Make your changes and verify `dotnet build` and `dotnet test` pass cleanly.
3. Open a Pull Request.

## License

MIT License.
