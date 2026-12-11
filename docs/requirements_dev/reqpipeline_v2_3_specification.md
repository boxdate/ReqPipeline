# ReqPipeline v2.3 Specification: Spec Diff, Spec Packet & Offline Resilience

**Target File:** `docs/requirements_dev/v2.3-spec-diff-and-packet-spec.md`  
**Theme:** XDDP Change Impact Analysis × Spec-Driven AI Implementation × Air-Gapped Offline Support  
**Target Stack:** .NET 8+ (`ReqPipeline.Core` / `ReqPipeline.Web` Blazor) / xUnit / Material for MkDocs  
**Schema Compatibility:** Full backward compatibility with Schema v2.0 / v2.1 / v2.2 (no breaking schema migration required)

---

## 1. Background, Goals & Non-Goals

ReqPipeline v2.2 established an English-first deterministic requirements workbench (`Single JSON → EARS / SysML v2 / FSM / 3-Way Impact Graph / Tests`).  
v2.3 evolves ReqPipeline from a **specification authoring tool** into a **change-management and Spec-Driven AI implementation bridge** built on four core pillars:

* **JSON Structural Diff (Spec Diff) & Regression Scope Extraction:** Detect semantic additions, modifications, and deletions between two JSON models and compute affected Achievement Criteria (AC) and Journeys (Direct + Lateral Impact).
* **Spec Packet & Impact Subgraph Export:** Export minimal, deterministic context bundles (Markdown / lightweight JSON) from `/graph` (Create Mode) and `/diff` (Delta Mode) that enable AI coding agents and engineers to implement and verify code without naming drift, duplicated safety guards, or regression.
* **Linter × Graph Integration:** Overlay static linter diagnostics (isolated glossary terms, unassigned parent requirements, broken references, `LINT-008` guard conflicts) directly onto `/graph` and stamp `Lint Status` onto exported Spec Packets as a pre-implementation quality gate.
* **Local JS Asset Bundling (100% Offline Support):** Bundle Mermaid and Cytoscape.js locally under `wwwroot/lib/` to eliminate external CDN dependencies in air-gapped automotive and enterprise networks.

### Non-Goals (Explicitly Out of Scope for v2.3)
* **Built-in multi-revision history inside JSON:** Version history remains delegated to Git. ReqPipeline does not store revision logs or per-node revision counters inside the model JSON.
* **Change-reason authoring workflow:** Free-text change justification forms (e.g., XDDP change-request memos) are excluded to keep the diff engine stateless and lightweight.
* **Target-language code generator:** ReqPipeline outputs language-agnostic Spec Packets and test filter hints rather than coupling Core to specific programming languages or frameworks.

---

## 2. Core Architecture & New Modules (`ReqPipeline.Core`)

All diffing, state classification, truth-table expansion, packet formatting, and graph-lint mapping live in `ReqPipeline.Core` as pure deterministic functions with zero UI dependencies (reusable for a future CLI / CI Gate).

```text
src/ReqPipeline.Core/
├── Diff/
│   ├── SpecDiffEngine.cs          // Baseline vs. Current ID-keyed structural diff
│   ├── SpecDiffModels.cs          // DiffChangeKind, FieldChange, EntityDiff, SpecDiffResult
│   └── ChangeImpactAnalyzer.cs    // Direct + Lateral Impact propagation & test filter builder
├── Export/
│   ├── StateRoleClassifier.cs     // Automatic Controlled vs. Observed state inference
│   ├── StateSpaceExpander.cs      // Exhaustive Cartesian truth-table builder (with cap)
│   ├── SpecPacketModels.cs        // SpecPacketMode, SpecPacketOptions, SpecPacketArtifact
│   └── SpecPacketExporter.cs      // Deterministic Markdown & Lightweight Subgraph JSON emitter
└── Graph/
    └── GraphLintOverlay.cs        // Maps Linter diagnostics to Graph node/edge severity badges
```

---

## 3. Feature 1: JSON Structural Diff (Spec Diff) & XDDP Impact Analysis

### 3.1 Baseline Management Strategy (Stateless Diff + Session Pin)
* **Primary workflow (Git-backed Baseline):** Users load any baseline `.json` file (e.g., from a previous Git commit or release tag) into `/diff` and compare it against the currently loaded document.
* **Secondary workflow (`Pin Current as Baseline`):** A one-click action stores an immutable JSON snapshot in browser `localStorage` (keyed by project ID, separate from the working document). This allows immediate live diffing during an editing session without polluting the exported JSON file.
* **Optional metadata:** An optional top-level `documentVersion` string (e.g., `"1.1.0"`, nullable) may be shown in diff headers if present; absence defaults gracefully to `"Current"` / `"Baseline"`.

### 3.2 Deterministic ID-Keyed Diff Rules
Comparison matches entities strictly by their immutable IDs across all model collections:
* `Glossary` (Terms / StateVariables / Events / Systems)
* `CompositeRequirements` & `AtomicRequirements` (including `Prohibit` flags, guards, and AC links)
* `AchievementCriteria` (title, description, viewpoint tags, manual verification notes)
* `Transitions` (FSM edges)
* `Journeys` (Given / When / Then steps and linked ACs)

Each entity is classified into `Added`, `Modified`, `Deleted`, or `Unchanged`. For `Modified` entities, field-level `FieldChange(PropertyName, BeforeValue, AfterValue)` records are captured in deterministic property order.

### 3.3 XDDP Impact Propagation Algorithm
Given a `SpecDiffResult`, `ChangeImpactAnalyzer` computes the minimal regression verification scope using the existing 3-Way Impact Graph logic:

1. **Direct Impact:** Any `AC` or `Journey` that is itself `Added`/`Modified`/`Deleted`, or directly linked to a changed `AtomicRequirement` / `CompositeRequirement` / `Transition`.
2. **Lateral Impact:** Any `AC` not in the Direct Impact set that shares at least one `StateVariable` (from `Glossary`) with a changed requirement, transition, or Directly Impacted AC. The shared state variable IDs are preserved as `LateralImpactReason`.
3. **Deleted-Reference Orphan Check:** Flags any surviving `AC` or `Journey` still referencing a `Deleted` requirement or glossary term.
4. **Selective Test Filter Output:** Emits copyable runner filter snippets based on impacted AC IDs (Direct ∪ Lateral):
   * xUnit / .NET: `dotnet test --filter "AC=AC-002|AC=AC-003"`
   * Tag list (plain): `AC-002, AC-003`

### 3.4 Core Data Contracts (C#)

```csharp
namespace ReqPipeline.Core.Diff;

public enum DiffChangeKind { Unchanged, Added, Modified, Deleted }

public sealed record FieldChange(
    string FieldName,
    string? Before,
    string? After);

public sealed record EntityDiff(
    string EntityType,          // "Glossary", "AtomicReq", "AC", "Transition", "Journey"
    string EntityId,
    string DisplayLabel,
    DiffChangeKind Kind,
    IReadOnlyList<FieldChange> Changes);

public sealed record LateralImpactEntry(
    string AcId,
    IReadOnlyList<string> SharedStateVariables,
    IReadOnlyList<string> TriggeringEntityIds);

public sealed record ChangeImpactResult(
    IReadOnlyList<string> DirectlyImpactedAcIds,
    IReadOnlyList<LateralImpactEntry> LaterallyImpactedAcs,
    IReadOnlyList<string> ImpactedJourneyIds,
    string DotNetTestFilterCommand);

public sealed record SpecDiffResult(
    string BaselineLabel,
    string CurrentLabel,
    IReadOnlyList<EntityDiff> Entities,
    ChangeImpactResult Impact);
```

---

## 4. Feature 2: Spec Packet & Impact Subgraph Exporter

Design reflects verified findings from the DoorLock AI implementation experiments (100% naming compliance, zero duplicated `PROHIBIT` guards, and 24/24 state-space closure).

### 4.1 Modes & Output Formats

| Mode | Trigger Location | Target Scope | Primary Use Case |
| :--- | :--- | :--- | :--- |
| **Create Mode** | `/graph` (Selected AC or All ACs) | Selected AC subgraph (Upstream + Downstream + Lateral Guardrails) | Greenfield implementation of a feature or module by an AI agent or engineer |
| **Delta Mode** | `/diff` (Baseline vs. Current) | Diff summary + Directly Impacted ACs + Laterally Impacted Guardrails | XDDP incremental modification without regressing adjacent safety contracts |

Both modes support two export formats:
1. **Markdown Spec Packet (`.md` / Clipboard):** Human- and LLM-readable structured specification contract.
2. **Lightweight Impact Subgraph (`.json`):** Pruned JSON containing only the nodes, edges, glossary terms, requirements, and journeys inside the selected/impacted subgraph.

### 4.2 Deterministic Rules Baked into the Exporter

1. **Lint Status Quality Gate Header:**
   * Runs the static linter before export and prints `Lint Status: 0 Errors, N Warnings` in the packet header.
   * If `Errors` is 1 or more, inserts a prominent warning callout listing blocking diagnostic IDs (e.g., `LINT-008`) so AI agents do not silently implement contradictory specs.
2. **Automatic Controlled vs. Observed State Classification (`StateRoleClassifier`):**
   * **Controlled State:** Any `StateVariable` mutated as a target state in one or more FSM transitions. Packet mandates encapsulation (`private set`, mutated only via event handler) and invariance on `Blocked`.
   * **Observed State:** Any `StateVariable` referenced only in guard conditions, initial states, or event pre-effects. Packet clarifies that event-induced Observed State updates remain applied even when a Controlled State transition is `Blocked`.
   * **Default Value:** Inferred from the state variable's designated initial state (or first declared enum value) and printed as `(default)`.
3. **Centralized Safety Invariants (`PROHIBIT` / DRY Contract):**
   * All `Prohibit` requirements are extracted into a dedicated **Prohibit / Safety Invariants** subsection.
   * Fixed Agent Execution Rule mandates centralizing each `PROHIBIT` guard into a single shared helper/evaluator (no duplicated guard checks across event handlers).
4. **Exhaustive State-Space Truth Table Expansion (`StateSpaceExpander`):**
   * When the scoped FSM has a Cartesian product (`Controlled States × Relevant Observed States × Scoped Events`) of **64 cells or fewer**, expands all rows deterministically with priority order: `Already in target state (NoOp)` takes precedence over `PROHIBIT (Blocked)`, which takes precedence over `Transitioned`.
   * Any cell not deterministically covered by transitions or guards is explicitly marked `[UNSPECIFIED — clarify or treat as NoOp]` so specification gaps are surfaced before coding.
   * When the Cartesian product exceeds 64 cells, gracefully falls back to the compact **State Transition Slice (FSM)** table and notes the total state-space size.
5. **Traceability & Defense Tag Contract:**
   * Domain tests must be annotated with `[Trait("AC", "...")]`, `[Trait("REQ", "...")]`, and `[Trait("JRN", "...")]` (or language-equivalent tags).
   * Undefined enum/event defense tests must be tagged `[Trait("AC", "DEFENSE")]` rather than polluting business AC tags.
6. **Automation Boundaries:**
   * Any AC carrying a `Manual Verification Note` (e.g., `Physical:Bounce`) is automatically emitted under `[OUT OF SCOPE FOR AUTOMATION]` instructing agents not to fabricate timers, delays, or hardware mocks.
7. **Implementation Discretion Section:**
   * Explicitly lists non-binding choices (return result DTO structure, `Reason` natural-language text, Observed State setter/input API style, namespace/project layout) to avoid over-constraining target languages.

### 4.3 Canonical Markdown Spec Packet Structure

```markdown
# Implementation Spec Packet (Mode: Create | Delta)
- **Project:** <ProjectName>
- **Target Scope:** <AC IDs>
- **Source Schema:** ReqPipeline v2.3 | **Lint Status:** <0 Errors / N Warnings>

### Agent Execution Rules (v2.3 Contract)
1. **Strict Vocabulary:** Use exact identifiers from Section 1; never convert state enums to booleans.
2. **Controlled vs. Observed State:** Encapsulate Controlled State; `Blocked` preserves Controlled State while keeping event-induced Observed State updates applied.
3. **Centralized Safety Invariants (DRY):** Implement each `PROHIBIT` check in one shared helper/evaluator; never duplicate safety guards across event handlers.
4. **Defense & Traceability:** Throw on undefined event enum values (tag test `AC=DEFENSE`); tag domain tests with `AC`, `REQ`, and `JRN` IDs.
5. **Automation Boundaries:** Do not implement or mock items marked `[OUT OF SCOPE FOR AUTOMATION]`.
6. **Implementation Discretion:** Result DTO shape, `Reason` prose, sensor update API, and project layout remain at implementer discretion.

## 0. Change Summary & Regression Filter (Delta Mode Only)
- [ADDED / MODIFIED / DELETED] ...
- Selective Test Filter: `dotnet test --filter "AC=..."`

## 1. Canonical Vocabulary (Strict Naming Contract)
- System / Controlled State (with default) / Observed State (with default) / Events / TransitionOutcome

## 2. Target Achievement Criteria (AC)
## 3. Requirements & Safety Contracts (Functional EARS + Separate PROHIBIT Section)
## 4. State-Space Truth Table (Exhaustive <= 64 cells, else FSM Slice)
## 5. Lateral Impact Guardrails (Shared State Variables & Neighboring ACs to Keep Green)
## 6. Named Verification Journeys & Automation Boundaries
```

---

## 5. Feature 3: Linter × Graph Integration

Strengthens `/graph` as a visual quality gate before Spec Packet export or review.

### 5.1 Diagnostic-to-Graph Mapping (`GraphLintOverlay`)

| Linter Issue Category | Target Graph Element | Visual Highlight (CUD-Safe) |
| :--- | :--- | :--- |
| **Error** (e.g., `LINT-008` guard conflict, broken ID reference) | Affected Requirement / Transition / AC node & conflicting edge | Solid crimson/vermilion ring (`#DC2626`) + `!` badge + high-contrast dashed conflict edge |
| **Warning** (e.g., isolated Glossary term, unassigned parent Req, unrealized AC) | Affected Glossary / Requirement / AC node | Solid amber/ochre ring (`#D97706`) + warning dot badge |

### 5.2 Graph UI Interactions
* **Toolbar Toggle:** `Show Lint Issues` (default: ON) and `Focus Issues Only` (dims healthy nodes to 20% opacity so orphans and conflicts stand out immediately).
* **Node Inspector Integration:** Clicking any highlighted node displays its attached Linter diagnostic code, severity, message, and quick navigation link to the authoring tab (`Workbench`, `Glossary`, or `Behaviors`) to fix it.
* **Export Gate Indicator:** The `Export Spec Packet` button displays an error count badge when `Errors` is 1 or more, prompting a confirmation notice before exporting an unverified spec.

---

## 6. Feature 4: Local JS Asset Bundling (100% Offline Support)

Eliminates all external runtime network dependencies (`cdn.jsdelivr.net`, `unpkg.com`, Google Fonts if any) from `src/ReqPipeline.Web`.

### 6.1 Asset Layout & Pinning
```text
src/ReqPipeline.Web/wwwroot/lib/
├── mermaid/
│   └── mermaid.min.js        (pinned version recorded in wwwroot/lib/VERSIONS.md)
├── cytoscape/
│   └── cytoscape.min.js      (plus any used layout plugin, e.g., dagre/cytoscape-dagre)
└── VERSIONS.md               (exact versions, upstream URLs, MIT license notices)
```

### 6.2 Verification Requirement
* Disconnect network / enable DevTools **Offline** throttling, reload all tabs (`Workbench`, `Glossary`, `Behaviors`, `Spec`, `FSM`, `Journey`, `Tests`, `Graph`, `Diff`), and confirm:
  * **0 external HTTP requests** in DevTools Network tab.
  * Mermaid diagrams (`FSM`, `Journey`) and Cytoscape.js (`Graph`) render identically to online mode.

---

## 7. Web UI / UX & Navigation Updates

### 7.1 Header & Tab Layout (1280px Viewport Compliance)
* Add the **`Diff`** tab to the Blazor Workbench navigation bar (total 9 tabs: `Workbench`, `Glossary`, `Behaviors`, `Spec`, `FSM`, `Journey`, `Tests`, `Graph`, `Diff`).
* Maintain single-row non-wrapping header layout at **1280px** width (compact tab padding / icon-plus-short-label styling consistent with v2.2 warm-document aesthetic).

### 7.2 `/diff` Page Workflow
1. **Baseline Bar:** `Load Baseline JSON...` file picker + `Pin Current as Baseline` button + `Clear Baseline` + version labels (`Baseline` vs. `Current`).
2. **Impact Summary Strip:** Counts of `Added / Modified / Deleted` entities, `Directly Impacted ACs`, `Laterally Impacted ACs`, and one-click copyable `dotnet test --filter` command.
3. **Structured Diff List:** Filterable by `All / Added / Modified / Deleted` and entity type, showing inline `Before → After` field changes.
4. **Action Bar:** `Copy Delta Spec Packet (.md)`, `Download Delta Spec Packet (.md)`, and `Download Impact Subgraph (.json)`.

### 7.3 `/graph` Page Enhancements
* Add **Export Panel** in the right-hand inspector when an AC (or full graph) is selected:
  * `Copy Create Spec Packet (.md)`
  * `Download Create Spec Packet (.md)`
  * `Download Impact Subgraph (.json)`
* Add `Show Lint Issues` and `Focus Issues Only` toggles in the graph toolbar.

---

## 8. Verification & Acceptance Criteria

### 8.1 Automated xUnit Test Suite (`ReqPipeline.Core.Tests`)
* **SpecDiffEngineTests:** Added/Modified/Deleted detection across all entity types; identical JSON yields zero changes; field-level diff determinism.
* **ChangeImpactAnalyzerTests:** Direct impact propagation; Lateral Impact propagation via shared `StateVariable` (verified using DoorLock v1.0 → v1.1 auto-lock scenario); deleted-reference orphan detection; `dotnet test --filter` formatting.
* **StateRoleClassifierTests:** Accurately splits `DoorLockState` (`Controlled`) from `DoorAjarState` / `VehicleSpeedState` (`Observed`) without schema changes.
* **StateSpaceExpanderTests:** Expands full 24/24 truth table for DoorLock + Auto-Lock; marks missing combinations as `[UNSPECIFIED]`; falls back cleanly when state space exceeds 64 cells.
* **SpecPacketExporterTests:** Snapshot/golden assertions for Create Mode (Markdown + JSON) and Delta Mode (Markdown + JSON), verifying `Lint Status`, `PROHIBIT` separation, `[OUT OF SCOPE FOR AUTOMATION]`, and `AC=DEFENSE` rules.
* **GraphLintOverlayTests:** Maps `LINT-008`, isolated glossary terms, and unassigned requirements to exact graph node/edge IDs.

### 8.2 Release Gates
* `dotnet build` — **0 warnings / 0 errors**
* `dotnet test` — **100% pass** (all existing 117 tests + new v2.3 tests)
* `mkdocs build --strict` — **0 warnings / 0 errors**
* **Offline check:** 0 external network requests across all 9 tabs
* **Responsive check:** Clean header & panel rendering at `1280×800`

---

## 9. Phased Implementation Roadmap (For Antigravity Execution)

1. **Phase 1 — Offline Foundation & Core Engines:**
   * Bundle local Mermaid / Cytoscape.js assets into `wwwroot/lib/` and remove CDN links.
   * Implement `Diff/` (`SpecDiffEngine`, `ChangeImpactAnalyzer`) and `Export/` (`StateRoleClassifier`, `StateSpaceExpander`, `SpecPacketExporter`) in `ReqPipeline.Core` with full xUnit coverage.
2. **Phase 2 — Linter × Graph Integration & Create Spec Packet UI:**
   * Implement `GraphLintOverlay` in Core.
   * Update `/graph` Blazor UI with Linter severity rings, `Focus Issues Only` toggle, inspector diagnostics, and `Export Spec Packet (Create)` / `Impact Subgraph (.json)` buttons.
3. **Phase 3 — `/diff` Workbench Tab & Delta Spec Packet UI:**
   * Build `/diff` page (`Load Baseline JSON`, `Pin Current as Baseline`, diff explorer, impact summary, selective test filter copy, and `Export Spec Packet (Delta)`).
   * Add a bundled baseline sample (`samples/doorlock-sample.v2.baseline.json` or v1.0 → v1.1 auto-lock diff fixture) so users can test `/diff` in one click.
4. **Phase 4 — Documentation & Release Polish:**
   * Update `docs/wiki/` (`tutorial.md`, `philosophy.md`, `modeling-guide.md`) with an XDDP Diff & Spec-Driven AI Implementation walkthrough.
   * Refresh screenshots / demo GIF and verify all release gates.