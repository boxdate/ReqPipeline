# ReqPipeline V2.1.0

[![.NET](https://img.shields.io/badge/.NET-10.0-purple.svg)](https://dotnet.microsoft.com/)
[![Blazor](https://img.shields.io/badge/Blazor-Interactive_Server-512BD4.svg)](https://dotnet.microsoft.com/apps/aspnet/web-apps/blazor)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

[🇺🇸 Read this in English](README.md)
[🇯🇵 Read this in Japanese](README_ja.md)

**ReqPipeline V2.1.0** is a deterministic requirements specification workbench, static verification engine, MBSE/SysML exporter, and interactive knowledge graph suite combining **WDD (Achievement Criteria)**, **USDM**, **EARS**, **User-Defined Behavior Catalogs**, **FSM Analysis**, **Journey Simulation**, **SysML v2 Export**, **Interactive Knowledge Graph (`/graph`)**, and **Test View**.

It catches specification contradictions, missing preconditions, unreachable/dead-end states, broken end-to-end flows, and cross-requirement **Lateral Impact** across shared domain states **100% deterministically**, and automatically derives **Unit / Component (FSM) / E2E** test specifications exported to **Gherkin (`.feature`), CSV (UTF-8 BOM / RFC 4180), and Markdown** — plus **SysML Requirement Diagrams** and **SysML v2** text — before a single line of implementation code is written.

![ReqPipeline V2.1 DEMO](docs/images/demo_v2_1.gif)

## Vision & Motivation

In software and systems engineering, **requirements definition is both where defects are most easily introduced and where fixing them is cheapest**. Traditional natural-language specs suffer from:

* **Context Mismatch**: Unspoken assumptions between authors, reviewers, and developers.
* **Ambiguity & Omission**: Missing abnormal/safety conditions and undefined edge cases.
* **Silent Contradictions & Hidden Ripple Effects**: Conflicting requirements or unintended side effects across features that share the same state variables or domain objects.

**ReqPipeline V2.1** eliminates these specification bugs upstream (Shift-Left) by modeling requirements as a strongly-typed **Knowledge Graph (`SchemaVersion = "2.1"`, backward-compatible with `"2.0"`)** instead of free-form prose:

1. **Glossary (`ApprovedGlossaryTerm`)**: Defines `System`, `Actor`, `DomainObject`, `Attribute`, `Event`, `StateVariable`, and `LifecycleState` with closed `Boolean` / `Enum` value domains, Japanese display labels (`ValueLabels`), and banned terminology (`DeprecatedLabels`).
2. **2-Layer Behavior Architecture (`SemanticEffect` × `BehaviorCatalog`)**:
   * **4 Core Semantic Primitives (`SemanticEffect`)**: `MutateState`, `ManageEntity`, `EmitAction`, `Prohibit`.
   * **User-Defined `BehaviorCatalog` (`BehaviorDefinition`)**: Define domain-specific verbs (e.g., CRUD verbs or automotive ECU verbs like `BEH-LOCK`, `BEH-UNLOCK`, `BEH-INTERLOCK`) with allowed target types, required slots (`FromValue` / `ToValue`), and bilingual EARS templates (`{target}`, `{from}`, `{to}`, `{prohibitedAction}`).
3. **WDD Achievement Criteria (`AchievementCriterion`) & Lateral Impact Traceability**:
   * Connects `Rationale`, `CompositeRequirement` (many-to-many), `UserJourney`, and manual verification notes as first-class **Achievement Criteria (AC)**.
   * **`AcTraceabilityAnalyzer`**: Deterministically resolves all Atomic requirements and referenced Glossary terms per AC, and detects **Lateral Impact** links between ACs that share `LifecycleState`, `StateVariable`, `DomainObject`, `Attribute`, or `Event` terms (automatically excluding `System` and `Actor` to prevent graph noise).
4. **Deterministic Verification, MBSE Export & Graph Visualization Engines**:
   * **`GraphLinter` (`LINT-001` – `LINT-013`, `AC-ERR-001` – `AC-ERR-004`, `AC-WARN-001` – `AC-WARN-003`)**: Verifies reference integrity, concept types, logical domain closure, precondition satisfiability & requirement conflicts (`LINT-008`), FSM completeness (`LINT-012`), glossary hygiene (`LINT-009` – `LINT-011`, `LINT-013`), and AC traceability coverage.
   * **`FsmGraphBuilder` & `FsmMermaidRenderer`**: Builds live state-transition graphs for `LifecycleState` terms and flags unreachable or dead-end states.
   * **`JourneySimulator`**: Deterministically walks through multi-step user journeys, verifying preconditions, state transitions (`StateMismatch`), and safety interlocks (`Blocked`).
   * **`SysmlRequirementDiagramRenderer` & `SysmlV2Exporter`**: Generates Mermaid `requirementDiagram` views and **SysML v2** textual models (`requirement def`, `state def`, `derive`, `verify`) directly from the single JSON source of truth.
   * **`KnowledgeGraphViewModelBuilder` & Interactive Graph (`/graph`)**: Projects Rationale, Composite, Atomic/Prohibit, AC, Glossary, Journey, and Test Summary nodes into a **Cytoscape.js + `dagre`** hierarchical graph with 3-direction impact highlighting (**Upstream / Downstream / Lateral Impact**).
   * **`TestSpecificationGenerator` & 3-Format Exporters (`Gherkin` / `CSV` / `Markdown`)**: Deterministically derives Unit (1-condition negation & safety interlocks with full-requirement re-evaluation), Component (2D state-transition matrices), and E2E (Journey) test cases with stable natural-key IDs.
   * **Bilingual EARS / USDM Renderers**: Generates consistent Japanese and English EARS sentences plus hierarchical USDM Markdown from the single JSON source of truth.

### End-to-End Workflow (`WDD (AC) ➔ Glossary ➔ ReqPipeline V2.1 ➔ Graph / SysML / Test View`)

ReqPipeline V2.1.0 keeps a clean separation of responsibilities between human test analysis and deterministic verification/expansion:

1. **WDD / Upstream Test Analysis (Human)**: Elicit **Achievement Criteria (AC)**, QA *What if* questions, and non-functional/environmental viewpoints into `Rationale → AC ↔ CompositeRequirement` containers.
2. **Glossary & BehaviorCatalog**: Establish closed domain vocabulary (`Boolean` / `Enum`), display labels, and domain verbs (`SemanticEffect`).
3. **ReqPipeline V2.1 Workbench (`GraphLinter` / `FSM` / `Journey`)**: Author structured `AtomicRequirement` specs and eliminate contradictions, dead-end states, and broken flows statically.
4. **Knowledge Graph (`/graph`), SysML (`/usdm`, `/fsm`), & Test View (`/tests`)**: Visually inspect 3-direction impact & shared-state ripple effects, export SysML Requirement Diagrams / SysML v2 text, and automatically expand deterministic test cases into **Gherkin**, **CSV**, or **Markdown**.

---

## Getting Started

ReqPipeline V2.1 runs cross-platform on Windows, macOS, and Linux. **No external database or LLM is required** for the Web Workbench or unit test suite.

### 1. Prerequisites

* [**.NET 10.0 SDK**](https://dotnet.microsoft.com/download/dotnet/10.0)

### 2. Clone, Test, and Run

```bash
# Clone the repository
git clone https://github.com/boxdate/ReqPipeline.git
cd ReqPipeline

# Run the unit test suite (104 tests: Core AST, AC Traceability, GraphLinter, FSM, Journey, SysML, Graph Builder, Test Spec)
dotnet test

# Run the Blazor Web Workbench
dotnet run --project src/ReqPipeline.Web
```

### 3. Open in Browser

Open the URL shown in the terminal (default: `http://localhost:5087`) in your browser.

---

## Basic Usage (Blazor Workbench)

The Web UI features **8 tabs** in the header (`Workbench`, `Glossary`, `Behaviors`, `USDM`, `FSM`, `Journey`, `Tests`, `Graph`) along with real-time `Errors` / `Warnings` badges, a **Project Switcher** (Create New Empty Project, switch between **`CRUD`** / **`DoorLock`** samples, local draft auto-save/restore, and unsaved-change `IsDirty` guard), and **JSON Import / Export**:

1. **Workbench (`/`)**:
   * Left pane: Switchable **`USDM` (`Rationale → Composite → Atomic`)** and **`Rationale & AC`** tree views.
   * Center pane: Structured EARS 5-pattern & dynamic `BehaviorCatalog` slot editor, Escape Hatch for non-formalizable constraints, and **AC Editor** (many-to-many Composite/Journey links, viewpoint tags, manual verification notes, and Lateral Impact summary).
   * Right pane: Live Japanese & English EARS preview and real-time `GraphLinter` diagnostics.
2. **Glossary (`/glossary`)**:
   * Manage `ApprovedGlossaryTerm` entries, `Boolean` / `Enum` domains, `ValueLabels`, `DeprecatedLabels`, and Glossary JSON import/export.
3. **Behaviors (`/behaviors`)**:
   * Add, edit, and delete `BehaviorDefinition` entries in `BehaviorCatalog`. Selecting a `SemanticEffect` auto-fills recommended `AllowedTargetTypes`, slot flags, and bilingual templates with a live dummy-vocabulary preview.
4. **USDM View (`/usdm`)**:
   * 3-mode viewer: **USDM Markdown** (Japanese & Canonical English EARS), **SysML Requirement Diagram** (Mermaid `requirementDiagram`), and **SysML v2** textual export with copy/download.
5. **FSM View (`/fsm`)**:
   * View live Mermaid `stateDiagram-v2` diagrams, state health (`Initial`, `Reachable`, `Dead-end`, incoming/outgoing counts), and **SysML v2 `state def`** textual export for every `LifecycleState`.
6. **Journey (`/journey`)**:
   * Create and run deterministic walkthrough scenarios (`InitialStates` + `Steps`) to verify happy paths (`Passed`) and interlock/prohibition rules (`Blocked`).
7. **Test View (`/tests`)**:
   * Left pane: Viewpoint container tree (`Show All`, `AC Axis` summary & coverage, `Rationale → CompositeRequirement` with `EscapeRecord` manual-review badges, `FSM Transition Matrices` with undefined cell counts, and `E2E Scenarios`).
   * Right pane: Interactive 2D state-transition matrix (`ValidTransition`, `ConditionalTransition`, `ExplicitProhibit`, `UndefinedNoOp`, plus `HasProhibit` coexistence badges, "Highlight Undefined Cells Only" toggle, and click-to-expand cell details) and filtered test case cards with direct `Open in Workbench →` / `Open in Journey →` links.
   * Top bar: Summary metrics (viewpoints, total cases, Atomic requirement coverage %, undefined cells, Escape manual review count), Japanese/English toggle, and 3-format export (**Markdown** copy/DL, **CSV** UTF-8 BOM DL with optional execution columns, **Gherkin `.feature`** copy/DL with level filter).
8. **Graph (`/graph`)**:
   * Interactive **Cytoscape.js + `dagre` (Left → Right)** knowledge graph with non-color cues (distinct node `shape` × Warm Document CUD palette) and 4 layer toggles (`Atomic`, `Glossary`, `Lateral Impact`, `E2E / Tests`).
   * Click any node to highlight **Upstream (Slate Blue)**, **Downstream (Deep Teal)**, and **Lateral Impact (Warm Amber dashed)** in 3 directions. Clicking a `Glossary` diamond traces downstream through `Atomic → Composite → AC → Journey / TestSummary`.
   * Right-pane inspector shows graph statistics, **AC Quick Pivot**, `SharedTermInfo`-backed lateral impact cards (click to smoothly pivot to the impacted AC), direct upstream/downstream pills, and one-click jump to the corresponding editor. Safely shows `EmptyState` on empty projects.

---

## Multi-Domain Sample Datasets

Use the **Project Switcher** in the header to start from an empty project or explore two contrasting Schema `2.1` domains running on the exact same verification engine:

| Sample | File | Domain | Verbs in `BehaviorCatalog` | Highlights |
| --- | --- | --- | --- | --- |
| **CRUD** | `samples/crud-sample.v2.json` | Customer Management Web App | `BEH-CREATE`, `BEH-DELETE`, `BEH-SET`, `BEH-TRANSITION`, `BEH-DISPLAY`, `BEH-PROHIBIT` | 4-state screen lifecycle (`List`, `Create`, `Detail`, `Edit`), non-Admin delete prohibition (`JRN-002` `Blocked`), `AC-001 ↔ AC-002` lateral impact via `Customer` & `ScreenState` |
| **DoorLock** | `samples/doorlock-sample.v2.json` | Vehicle Door Lock & Warning ECU | `BEH-LOCK`, `BEH-UNLOCK`, `BEH-CHIME`, `BEH-RECORD-DTC`, `BEH-INTERLOCK` (no CRUD verbs) | Cyclic `Unlocked ⇄ Locked` FSM, half-door lock & driving unlock interlocks (`LINT-008` fires if preconditions are removed), many-to-many `REQ-001 → AC-001/AC-002`, `AC-001 ↔ AC-002` lateral impact via `DoorLockState`/`DoorAjarState`/`DrivingState` (`AC-003` isolated) |

---

## Project Structure

* `src/ReqPipeline.Core/`: V2.1 Domain AST (`KnowledgeGraphDocument`, `AchievementCriterion`, `BehaviorCatalogModels`), `AcTraceabilityAnalyzer`, `KnowledgeGraphViewModelBuilder`, `GraphLinter`, `FsmGraphBuilder`, `JourneySimulator`, `Testing` (`TestSpecificationGenerator`, `GherkinTestExporter`, `CsvTestExporter`, `MarkdownTestExporter`), and EARS/USDM/Mermaid/SysML v2 renderers (`SysmlRequirementDiagramRenderer`, `SysmlV2Exporter`).
* `src/ReqPipeline.Web/`: Blazor Interactive Server Workbench (`Home`, `GlossaryEditor`, `BehaviorsEditor`, `UsdmView`, `FsmView`, `JourneyView`, `TestView`, `Graph`, shared `EmptyState` & `UiIcon`).
* `tests/ReqPipeline.UnitTests/`: 104 xUnit tests covering `AchievementCriteriaTests`, `GraphViewModelBuilderTests`, `SysmlGenerationTests`, `GraphLinter`, `FsmGraphBuilder`, `JourneySimulator`, `TestSpecificationGenerator` + 3-format exporters, and both V2.1 sample datasets.
* `samples/`: V2.1 sample knowledge graph documents (`crud-sample.v2.json`, `doorlock-sample.v2.json`).
* `docs/requirements_dev/`: V2.0 / V2.1 design notes and implementation specifications.
* `src/ReqPipeline.Linter/`: Legacy V1 CLI prototype (optional Ollama LLM integration via `OllamaSettings__ModelName`).

---

## Contributing

ReqPipeline is an open-source project aiming for a world where everyone can write unambiguous, verifiable specifications.

### Ways to Contribute

* **Domain Sample Datasets**: Real-world `*.v2.json` knowledge graphs from embedded control, workflow, inventory, or web domains to stress-test `SemanticEffect`, `GraphLinter`, and `AcTraceabilityAnalyzer`.
* **Verification & Analysis Rules**: New deterministic checks, FSM/Journey/AC diagnostics, and edge-case tests in `tests/ReqPipeline.UnitTests/`.
* **UI/UX Improvements (Blazor)**: Enhancements to the Workbench, Knowledge Graph View, Behaviors editor, FSM View, and Journey Simulator.
* **Bug Reports & Documentation**: Issues, reproduction steps, and bilingual documentation improvements.

### How to Start Developing

1. Fork this repository.
2. Create a new branch (`git checkout -b feature/amazing-feature`).
3. Make your changes and verify `dotnet build` and `dotnet test` pass.
4. Commit and push your branch, then open a Pull Request.

## Tested Environments

Built on .NET 10, ReqPipeline is designed for Windows, macOS, and Linux (verified on Ubuntu / Linux). Feedback and test reports on Windows and macOS (including Apple Silicon) are very welcome via Issues!
