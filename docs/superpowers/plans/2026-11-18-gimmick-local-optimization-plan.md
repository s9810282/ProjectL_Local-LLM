# Local Gimmick Optimization Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans for inline execution. Complete this one optimization phase, report, and stop. No commit/push.

**Goal:** Reduce avoidable local allocations while preserving every characterized selection and RNG outcome.

**Architecture:** Existing feature owners keep their formulas and operation-local collections. Buffer, Framework, movement admission, event ordering, and D2 cache ownership remain unchanged.

**Tech Stack:** Unity 6000.0.73f1, C#, NUnit; no new dependency.

**Spec:** [Selected design](../specs/2026-11-18-gimmick-local-optimization-design.md).

## Constraints and review focus

- Work in the current folder as selected by the user; retain earlier uncommitted D2/Phase 4 work and unrelated FMOD/font edits.
- Preserve row-major selection order and exact random calls, including one-choice cases and fallback after an unlucky first draw.
- Keep all candidate and footprint validation, complete minimum-count search, original victim ordering, and full-footprint landing admission.
- Do not remove state reconciliation or event/health validation to improve a measurement.
- Retain a change only when allocation/time evidence supports it; do not claim PlayMode or frame-time improvement from a selector microbenchmark.

## Task 1 — Capture reproducible behavior and cost

Create `Assets/Tests/EditMode/GimmickSelectionOptimizationTests.cs` and `Assets/Tests/EditMode/CoreIntegration/GimmickSelectionAllocationMeasurements.cs` with matching `.meta` files; store reference and measurements under `docs/superpowers/reports/2026-11-18-gimmick-local-optimization-evidence/`.

- [x] Add deterministic capture/comparison cases for Eruption planning, target capture and landing candidates, Meteor planning, and Haboob initialization/relocation. Capture original output before any product edit.
- [x] Add an explicit measurement test using Unity `ProfilerRecorder` for `GC.Alloc` calls and `Stopwatch`, warm-up, repeated batches, and CSV output. The .NET byte-counter probe returned zero; retain that failed probe in the execution record. Keep fixture construction and serialization out of measured intervals, and stop allocation recording during timing batches.
- [x] Run the baseline fixture through the approved Unity AppData-access route and inspect results. Expected: nonzero tests, no failure, reference and baseline samples written once.

## Task 2 — Optimize the three owners

Modify only `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StageGimmicks/{LavaEruptionGimmickRule,MeteorGimmickRule,HaboobGimmickRule}.cs`.

- [x] Reuse candidate crosses in Eruption `Plan`, stop target-site search at the first match, and replace per-anchor landing LINQ with direct iteration. Keep `CurrentInput` and admission calls.
- [x] In Meteor `Plan`, retain anchors and use exact square intersection; create final square arrays only for chosen sites. Preserve fallback traversal and checked arithmetic.
- [x] In Haboob `SelectCells`, map the unchanged random candidate index to row-major coordinates with the old anchor omitted. Preserve degenerate-board behavior.
- [x] Run the frozen comparison and allocation check. Expected: identical outputs/RNG and fewer measured allocations. Record timings separately; correct owning implementations if behavior differs.

## Task 3 — Regression and report

- [x] Run focused cases, full `ProjectL.Tests.Core`, and the 26 selected CoreIntegration fixtures from the Phase 4 report. Require fresh nonzero result counts and zero failures, reporting existing explicit skips separately.
- [x] Perform one independent review of this optimization diff only, then verify any fixes.
- [x] Report measured before/after medians, remaining candidates, actual edit/understanding/regression scope, and limitations. Check `.meta`, pure-code dependencies, diff whitespace, and preservation of pre-existing work. Stop here.

## Execution result

Completed 2026-11-18. All 681 frozen scenarios match. Final focused run: 44 passed. Full Core: 6,169 passed, 0 failed, 13 opt-in skips (6,182 total). Selected CoreIntegration: 215 passed, 0 failed across 26 fixtures. One independent review found no actionable issue. [Measured reductions, raw evidence, instrumentation limitations, locality, and remaining candidates](../reports/2026-11-18-gimmick-local-optimization-report.md). No commit/push; stop after this optimization phase.
