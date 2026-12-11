# ReqPipeline

**A lightweight, local-first requirements engineering workbench that turns a single structured JSON model into synchronized EARS specifications, SysML diagrams, SysML v2 text, impact graphs, and test cases.**

> **Looking for the Japanese UI?**
> Starting from `v2.2.0`, ReqPipeline is English-first. For the frozen Japanese UI edition, see [release v2.1.0](https://github.com/boxdate/ReqPipeline/releases/tag/v2.1.0).
> *(Note: `v2.2.0` still supports Japanese EARS and test wording templates per document via `Template Language: Japanese`.)*

---

## Why ReqPipeline?

In real-world systems and embedded software engineering, specifications, diagrams, state machines, and test cases constantly drift out of sync. Heavy MBSE suites solve part of this problem, but come with steep licensing, vendor lock-in, and high setup friction.

**ReqPipeline takes a deterministic, single-source-of-truth approach.** You author structured domain models once in a portable JSON file (`Schema v2.2` / `v2.3` compatible), and ReqPipeline deterministically projects every artifact from it—completely locally and **100% offline**, with zero cloud dependency or non-deterministic AI generation in the core engine.

```mermaid
flowchart LR
    JSON["Single Source of Truth<br/>KnowledgeGraphDocument (.json)"]
    JSON --> EARS["Spec View<br/>USDM + EARS"]
    JSON --> SYSML_D["SysML Diagram<br/>Requirements & «verify»"]
    JSON --> SYSML_T["SysML v2 Text<br/>(.sysml Export)"]
    JSON --> FSM["FSM View<br/>State Transitions"]
    JSON --> GRAPH["Knowledge Graph<br/>3-Way Impact & Lint Overlay"]
    JSON --> DIFF["Spec Diff (/diff)<br/>XDDP Impact & Regression Filter"]
    JSON --> PACKET["Spec Packet (.md / .json)<br/>Create & Delta AI Contracts"]
    JSON --> TEST["Test View<br/>AC-Grouped Test Cases"]
```

---

## Key Capabilities

* **Rationale-First Hierarchy (USDM-inspired):** Trace every requirement back to its *Why* (`Rationale`), organized into `Composite` groups and `Atomic` EARS statements (including explicit `Prohibit` safety constraints).
* **Achievement Criteria Hub (WDD):** Connect requirements (realization) and verification (E2E Journeys / test cases) through many-to-many **Achievement Criteria (`AC`)**.
* **SysML v2 Native Export (`.sysml`):** Deterministically export your Glossary, Requirements, Verifications, and State Machines into clean, Git-diffable SysML v2 textual notation.
* **3-Way Impact Graph & Linter Overlay (`/graph`):** Click any AC or domain term to highlight **Upstream** specifications, **Downstream** verification, and **Lateral Impact** across other ACs via shared state variables. Toggle **`Show Lint Issues`** and **`Focus Issues Only`** to spot `LINT-008` guard conflicts, isolated glossary terms, and unassigned requirements directly on the graph.
* **XDDP Spec Diff & Regression Scope (`/diff`):** Compare any Git-backed baseline JSON or local **`Pin Current as Baseline`** snapshot against your current model to compute `Added / Modified / Deleted` entities, Direct + Lateral impacted ACs, orphan references, and copyable `dotnet test --filter` commands.
* **Spec Packet & Impact Subgraph Export (Create & Delta Mode):** Export deterministic Markdown Spec Packets (`.md`) and pruned Impact Subgraph JSON (`.json`)—complete with Controlled vs. Observed state classification, centralized `PROHIBIT` safety invariants, exhaustive Cartesian truth tables (≤ 64 cells), and `[OUT OF SCOPE FOR AUTOMATION]` boundaries—for AI coding agents and engineers.
* **100% Offline & Air-Gapped Ready:** Mermaid and Cytoscape.js are bundled locally under `wwwroot/lib/` so every tab renders with **0 external network requests**.

---

## Documentation Map

| Guide | What You Will Learn |
| :--- | :--- |
| **[Quick Start & Tutorial](tutorial.md)** | Install ReqPipeline locally, experience 5 "Aha!" moments with the `DoorLock` sample in 3 minutes, and build your first spec from scratch in 5 minutes. |
| **[Background & Philosophy](philosophy.md)** | Why deterministic modeling matters, and how USDM, WDD, EARS, and SysML v2 fit together. |
| **[Modeling Guide](modeling-guide.md)** | Practical 6-step workflow, 4 modeling heuristics, and common anti-patterns to avoid. |
