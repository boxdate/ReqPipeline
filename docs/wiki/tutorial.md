# Quick Start & Tutorial

Get ReqPipeline running locally in 30 seconds, experience 5 "Aha!" moments with the built-in **DoorLock** safety sample in 3 minutes, and build your first specification from scratch in 5 minutes.

---

## Installation (30 Seconds)

### Prerequisites

* [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (required by `ReqPipeline.Web` targeting `net10.0`)
* A modern desktop browser (Chrome, Edge, Firefox, or Safari)

### Clone & Run

```bash
git clone https://github.com/boxdate/ReqPipeline.git
cd ReqPipeline
dotnet run --project src/ReqPipeline.Web
```

Once the console prints `Now listening on: http://localhost:5087`, open **[http://localhost:5087](http://localhost:5087)** in your browser.

> **No external database or API key required.** ReqPipeline starts immediately with the **DoorLock (Embedded Safety)** sample loaded in memory (`SchemaVersion = "2.2"`).

---

## Part 1: 3-Minute Guided Tour (`DoorLock` Sample)

The pre-loaded **Automotive Door Lock Control System** (`DOC-DOORLOCK-001`) models an embedded door lock ECU with normal lock/unlock control, door-ajar and driving-speed safety interlocks, an answer-back buzzer, and DTC fault logging.

Walk through these 5 moments to see how ReqPipeline keeps requirements, diagrams, state machines, and tests deterministically in sync.

### 1. Trace 3-Way Impact & Lateral Coupling (`Graph` Tab)

1. Click the **`Graph`** tab in the top navigation bar.
2. In the right-hand **`AC Quick Pivot`** panel, click **`AC-001`** (*Reliable Locking/Unlocking with Answer-Back Feedback*).

ReqPipeline highlights three traceability directions at once:

* **Upstream (Blue):** `RAT-001` and `REQ-001` (with its atomic requirements `REQ-001-1`, `REQ-001-2`, `REQ-001-3`).
* **Downstream (Teal):** Verification journey `JRN-001` and its derived test cases.
* **Lateral Impact (Amber Dashed Line → `AC-002`):** Even though `AC-001` and `AC-002` belong to different Rationales, they share Glossary state variables and events (`DoorLockState`, `DoorAjarState`, `DrivingState`, `LockSwitchPressed`, `UnlockSwitchPressed`). The right-hand **`Lateral Impact via Shared Terms`** card lists every shared term so you immediately know that modifying `AC-001` requires re-verifying the safety interlock in `AC-002`.

```mermaid
flowchart LR
    RAT1["RAT-001<br/>Entry/Exit Convenience"] --> REQ1["REQ-001<br/>Normal Lock / Unlock"]
    REQ1 --> AC1["AC-001<br/>Reliable Locking"]
    AC1 --> JRN1["JRN-001<br/>Normal Lock Flow"]
    AC1 -. "Lateral Impact<br/>(Shared Glossary Terms:<br/>DoorLockState, DoorAjarState, ...)" .-> AC2["AC-002<br/>Safety Interlock"]
```

![Graph tab showing AC-001 3-way impact highlighting and Lateral Impact to AC-002](assets/images/graph-lateral-impact.png)

### 2. Trigger a Real-Time Safety Conflict (`Workbench` Tab)

1. Click the **`Workbench`** tab and select **`REQ-001-1` (`Lock Doors When Closed`)** in the left **Knowledge Graph Tree**.
2. Under **`2. Preconditions`**, click the red **trash icon** next to `Door Ajar State [DoorAjarState]` (`EQ Closed`) to remove the guard.
3. Look immediately at the top header (**`Errors: 2`** turns red) and the right-hand **`GRAPHLINTER DIAGNOSTICS`** panel:
   * **`[LINT-008] Error`**: *Conflicts with requirement 'REQ-002-1' under overlapping conditions and trigger (allow vs prohibit contradiction).*

Without the `DoorAjarState == Closed` guard, `REQ-001-1` (allow locking) directly contradicts `REQ-002-1` (prohibit locking when `DoorAjarState == Ajar`).

```mermaid
flowchart TD
    R1["REQ-001-1 (EventDriven)<br/>Lock DoorLockState<br/>(Guard removed!)"] -->|"Overlapping trigger & state"| C{"LINT-008 Conflict<br/>Allow vs. Prohibit"}
    R2["REQ-002-1 (Prohibit)<br/>Interlock lock when<br/>DoorAjarState == Ajar"] -->|"Forbids BEH-LOCK"| C
```

![Workbench showing LINT-008 conflict error after removing the DoorAjarState precondition](assets/images/workbench-lint008.png)

> **Restore the guard before continuing:** Under **`2. Preconditions`**, click **`+ Add Condition`**, choose **`Door Ajar State [DoorAjarState]`**, operator **`EQ`**, and select the **`Closed`** chip. `Errors: 0` returns immediately. *(Alternatively, re-select **DoorLock (Embedded Safety)** from the project switcher dropdown in the header and choose **Discard & Continue**.)*

### 3. Switch Between Spec, SysML Diagram, SysML v2, and FSM (`Spec` & `FSM` Tabs)

Every view is projected deterministically from the same JSON document—no manual redrawing:

1. Click the **`Spec`** tab and switch across the three sub-tabs:
   * **`Document`**: Human-readable USDM + EARS specification.
   * **`SysML Diagram`**: Live Mermaid requirement diagram pairing solid decomposition arrows with dashed `«verify»` links from `AC-001`..`AC-003` and red `«prohibit»` safety blocks (`REQ-002-1`, `REQ-002-2`).
   * **`SysML v2 (.sysml)`**: Standard SysML v2 textual notation (`package DOC_DOORLOCK_001`) ready to copy or download via **`Download .sysml`**.
2. Click the **`FSM`** tab to inspect the live Mermaid **`State Diagram`** (`Unlocked` ↔ `Locked`), **`State Health Summary`** (verifying reachability with zero dead ends), and clickable **`Transition Table`**.

![Spec tab rendering the SysML Requirement Diagram with verification links and prohibit nodes](assets/images/spec-sysml-diagram.png)

### 4. Simulate Safety Interlocks Live (`Journey` Tab)

1. Click the **`Journey`** tab.
2. Select **`JRN-001` (`Normal Lock and Answer-Back Chime Flow`)** in the left list—both steps pass (`OK`) because `DoorAjarState` starts as `Closed`.
3. Under **`Initial States`** in the left pane, click the **`Ajar`** chip for **`DoorAjarState`**.
4. Watch Step 1 (`REQ-001-1`) flip immediately to **`BLOCKED`** as the `REQ-002-1` safety interlock intercepts the lock transition. Click **`Closed`** again to restore the passing flow.

### 5. Inspect 2D State Matrices & Export Tests (`Tests` Tab)

1. Click the **`Tests`** tab.
2. In the left sidebar under **`FSM TRANSITION MATRICES`**, click **`DoorLockState State Transition Matrix`**.
3. Click the **`Unlocked` × `LockSwitchPressed`** cell (`Locked (Cond.)` / `Blocked`).
4. Below the matrix, **`SELECTED CELL DETAILS`** expands every derived test case with full-requirement re-evaluated **`GIVEN / WHEN / THEN`** steps—both the normal transition (`TC-FSM-LC001-Unlocked-EVT001-01`, `DoorAjarState = Closed`) and the safety interlock (`TC-FSM-LC001-Unlocked-EVT001-02`, `DoorAjarState = Ajar`, tagged `@safety`).
5. Use the toolbar buttons (**`MD` / `.md`**, **`CSV`**, **`Gherkin` / `.feature`**) to copy or download the full suite.

![Tests tab showing the 2D DoorLockState transition matrix and expanded GIVEN/WHEN/THEN cell details](assets/images/tests-matrix.png)

---

## Part 1.5 (v2.3): XDDP Spec Diff & Spec-Driven AI Implementation Walkthrough

In `v2.3`, ReqPipeline bridges **change-impact analysis (XDDP)** and **Spec-Driven AI implementation** through two deterministic workflows: **Create Mode** (from `/graph`) and **Delta Mode** (from `/diff`).

```mermaid
flowchart LR
    BASE["Baseline JSON<br/>(Git Release / Pinned Snapshot)"] --> DIFF["/diff Tab<br/>Structural Diff & XDDP Impact"]
    CUR["Current Working Model"] --> DIFF
    DIFF --> FILTER["Selective Test Filter<br/>dotnet test --filter AC=..."]
    DIFF --> DELTA["Delta Spec Packet (.md / .json)<br/>Direct ACs + Lateral Guardrails"]
    CUR --> GRAPH["/graph Tab<br/>Lint Overlay Quality Gate"]
    GRAPH --> CREATE["Create Spec Packet (.md / .json)<br/>Truth Table + DRY Prohibit Contract"]
```

### A. Visual Quality Gate & Create Mode Spec Packet (`/graph`)

1. Open the **`Graph`** tab with the **DoorLock** sample loaded.
2. Confirm **`Show Lint Issues`** is toggled ON in the toolbar. When errors or warnings exist:
   * **Errors** (e.g., `LINT-008` guard conflict) render with a crimson ring (`#DC2626`), `!` badge, and high-contrast dashed conflict edge.
   * **Warnings** (e.g., isolated Glossary terms `LINT-013`, unassigned Composite requirements `AC-WARN-003`) render with an amber ring (`#D97706`) and warning dot badge.
   * Toggle **`Focus Issues Only`** to dim healthy nodes to 20% opacity so defects stand out immediately.
3. Click **`AC-001`** (or leave unselected for the full graph) and look at the right-hand **`Export Spec Packet`** panel:
   * Click **`Copy Create Spec Packet (.md)`** or **`Download Create Spec Packet (.md)`** to export a deterministic implementation contract containing:
     * **Lint Status Quality Gate Header** (`0 Errors, N Warnings`, plus a warning callout if blocking errors exist).
     * **Canonical Vocabulary** automatically split into **Controlled State** (`DoorLockState`, encapsulated `private set`) and **Observed State** (`DoorAjarState`, `DrivingState`).
     * **Centralized `PROHIBIT` Safety Invariants** (DRY guardrail rule).
     * **Exhaustive State-Space Truth Table** (expanded when `≤ 64` cells; otherwise compact FSM slice).
     * **`[OUT OF SCOPE FOR AUTOMATION]`** boundaries for any AC carrying a `Manual Verification Note`.
   * Click **`Download Impact Subgraph (.json)`** to export a pruned JSON bundle scoped strictly to the selected AC and its lateral guardrails.

### B. XDDP Structural Diff & Delta Mode Spec Packet (`/diff`)

1. Click the **`Diff`** tab in the top navigation bar.
2. Click **`Try DoorLock v1.0 Baseline`** (or load any previous release `.json` via **`Load Baseline JSON...`**, or click **`Pin Current as Baseline`** before editing in `Workbench`).
3. Inspect the **Change & Impact Summary**:
   * **Added / Modified / Deleted** entity counts with inline `Before → After` field tables filterable by change kind and entity type.
   * **Directly Impacted ACs** and **Lateral Impact Guardrails** (neighboring ACs sharing modified `StateVariable`s that must stay green).
   * **Orphan Reference Warnings** if a surviving AC or Journey still points to a deleted requirement or glossary term.
   * **Selective Test Filter:** Copy the generated `dotnet test --filter "AC=..."` command directly into your terminal or CI job.
4. Click **`Copy Delta Packet (.md)`** (or **`Download (.md)`** / **`Impact Subgraph (.json)`**) and hand the packet to your AI coding agent or engineer to implement the change without naming drift, duplicated safety guards, or lateral regressions.

---

## Part 2: 5-Minute Build from Scratch (`+ New Project...`)

Now create a minimal project from zero to see how Glossary terms, Behavior verbs, and EARS slots fit together.

```mermaid
flowchart LR
    S1["1. + New Project...<br/>Template Language: English"] --> S2["2. Glossary<br/>Add 3 Terms"]
    S2 --> S3["3. Behaviors<br/>Load Standard CRUD Verbs"]
    S3 --> S4["4. Workbench<br/>RAT → REQ → Atomic → AC"]
    S4 --> S5["5. Export JSON<br/>Save .json Source of Truth"]
```

### Step 1: Create an Empty Project

1. Click the project switcher dropdown in the top-right header (e.g., **`Automotive Door ...`**) and select **`+ New Project...`**. *(If prompted about unsaved edits from Part 1, click **Discard & Continue**.)*
2. In the **`Create New Project`** modal:
   * **Project Title:** `User Account Service`
   * **Template Language:** `English (Default)` *(select `Japanese (EARS / Test Templates)` only when you want Japanese EARS/test text while keeping the English UI)*
   * Keep **`Seed standard CRUD verbs (6 presets)`** checked—or leave it unchecked if you prefer to load them manually in Step 3.
3. Click **`+ Create Empty Project`**.

![Create New Project modal with Template Language selection and CRUD verb preset option](assets/images/new-project-modal.png)

### Step 2: Register 3 Core Terms (`Glossary` Tab)

1. Open the **`Glossary`** tab and click **`+ Add Term`** three times to define your domain nouns:
   * **`AccountService`** — Concept Type: `System`
   * **`Admin`** — Concept Type: `Actor`
   * **`UserAccount`** — Concept Type: `DomainObject`

> **Note:** In English mode (`Template Language: English`), enter each term's **`Canonical Symbol (CanonicalName)`** directly.

### Step 3: Confirm Your Verbs (`Behaviors` Tab)

1. Open the **`Behaviors`** tab.
2. If you left the preset checkbox unchecked in Step 1, click **`Load Standard CRUD Verbs`** to seed the 6 standard verbs (`create`, `delete`, `set`, `transition`, `display`, `prohibit`). Otherwise, verify that `BEH-CREATE` (`create`) is ready in the table.

### Step 4: Author Your First Requirement & AC (`Workbench` Tab)

1. Open the **`Workbench`** tab.
2. Click **`+ Rationale`** → set **Title** to `User Onboarding` (`RAT-001`).
3. Click **`+ Composite`** (or the `+` button on `RAT-001`) → set **Title** to `Account Provisioning` (`REQ-001`).
4. Click the **`+`** button on `REQ-001` to add an Atomic requirement (`REQ-001-1`):
   * **Title:** `Create User Account`
   * **1. EARS Pattern:** `Ubiquitous`
   * **Subject System:** `AccountService`
   * **Behavior Verb:** `create` (`BEH-CREATE`)
   * **Target Term:** `UserAccount`
5. Check the right-hand **`REAL-TIME PREVIEW`**: ReqPipeline immediately renders **`The AccountService shall create UserAccount.`** with **`No lint errors or warnings.`** (`Errors: 0`).
6. Switch the top toggle in the center pane to **`Achievement Criteria (AC)`**, click **`+ AC`**, title it `Successful User Account Creation`, and check **`REQ-001`** under **`Realization: Linked Composite Requirements`** to clear the unassigned-composite warning.

![Workbench showing a freshly built User Account Service requirement and its real-time English EARS preview](assets/images/scratch-workbench-result.png)

### Step 5: Save Your Specification (`Export JSON`)

Click **`Export JSON`** in the top-right header to download your `KnowledgeGraphDocument` (`.json`) and commit it to Git. You can reload it anytime via **`Import JSON`**.

---

## Next Steps

Ready to design larger systems with many-to-many ACs, safety interlocks, and clean state machines? Continue to the **[Modeling Guide](modeling-guide.md)**.
