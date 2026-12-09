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
