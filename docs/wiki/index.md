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
