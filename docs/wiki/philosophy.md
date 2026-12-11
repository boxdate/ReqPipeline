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

* **Browser-native diagrams** (Mermaid & Cytoscape.js) bundled locally for **100% air-gapped offline execution**.
* **Standard SysML v2 (`.sysml`)** for Git code review or handoff into formal SysML v2 ecosystems (such as SysIDE, SysON, or enterprise MBSE platforms).

---

## 5. XDDP Change Impact & Spec-Driven AI Implementation (v2.3)

Real-world engineering rarely happens in a vacuum—most work is **derivative development** (modifying an existing safety-critical specification without breaking adjacent invariants). Inspired by **XDDP (eXtreme Derivative Development Process)**, ReqPipeline treats Git-backed JSON diffs as a first-class engineering artifact:

* **Stateless Structural Diff:** Rather than bloating the model JSON with embedded revision logs, ReqPipeline compares any Git-backed baseline `.json` (or a local browser-pinned snapshot) against the working model by immutable entity ID.
* **Direct + Lateral Regression Scope:** Changes propagate both directly along traceability links and laterally across shared `StateVariable`s, automatically emitting a minimal `dotnet test --filter` scope.
* **Bounded Context for AI Agents (Spec Packets):** Feeding an entire specification or prose wiki into an AI coding agent invites naming drift, duplicated guard logic, and missed edge cases. ReqPipeline's **Create Mode** and **Delta Mode Spec Packets** compile the exact subgraph into a deterministic contract—separating Controlled vs. Observed states, centralizing `PROHIBIT` invariants, expanding exhaustive truth tables (up to 64 cells), and flagging `[OUT OF SCOPE FOR AUTOMATION]` manual checks before a single line of code is written.
