# Local gimmick optimization

The user selected implementation of local Eruption, Meteor, and Haboob optimizations, preserving seeded results and comparing costs before/after. This is a separate task after Phase 4, not authorization for Phase 5.

## Approach and boundaries

**Selected:** reduce temporary collections within the existing rule owners. **Alternative deferred:** introduce shared occupancy indexes across movement and placement; this expands invalidation and regression responsibilities and is not in this task.

Current source evidence (not yet timing measurements):

- `LavaEruptionGimmickRule.Plan` recreates the same five-cell cross during candidate filtering and fallback search. Retain one cross per candidate for this invocation. Preserve the cross topology owner, row-major candidates, stable filtering, fallback order, and RNG calls.
- Eruption target capture builds a per-character matching-site array to take only its first element. Stop at the first matching site instead. Landing tests build LINQ iterators for each anchor; use the same cell-admission contract in an explicit loop. Keep latest-state reconciliation and destination reservations.
- `MeteorGimmickRule.Plan` creates a square cell array for every candidate, including rejected ones. Store row-major square anchors, use exact square-overlap checks for selection/fallback, and materialize cells only for selected footprints. Preserve bounds, arithmetic validation, fallback completeness, ordering, and RNG.
- `HaboobGimmickRule.SelectCells` materializes every possible anchor to choose one. Draw the same index from the same candidate count, skip the old row-major index when applicable, and map the selected index to coordinates. Preserve no-draw single-choice/unchanged cases and normalized footprint behavior.

No new runtime store, persistent cache, Framework service, Job, package, or generic rule framework. Public contracts and Buffer ownership remain unchanged. No changes to unrelated gimmick internals, D2 forecast interpretation, View, scenes, or assets. Code comments remain Korean; documents remain English. No commit/push.

## Evidence and acceptance

Capture a frozen deterministic baseline before product edits, including selected cells/centers, target lists, landing candidates, schedule facts, and final environment RNG. Cover multiple seeds, empty/blocked boards, shortages, fallback, one choice, and relocation excluding the old anchor. New comparison tests must match the original baseline after optimization. Existing tests continue to enforce the gameplay contracts independently.

Measure warmed per-operation allocation calls and elapsed time using the Unity runtime, with fixture construction outside the measured interval. The .NET byte counter returned zero for a known allocation probe on this installed Editor, so use Unity's `GC.Alloc` ProfilerRecorder sample count, as the installed performance-test package does. Keep that engine-specific measurement in the CoreIntegration test assembly; the pure Core test assembly remains engine-independent. Time is measured with allocation recording stopped. Store raw repeated samples and report medians. Time is observational, not a flaky CI threshold. Assert a conservative allocation-call reduction only after the baseline establishes a meaningful bound; never report counts as bytes. If a proposed change produces no useful improvement, retain the original implementation and record that result.

Run the focused gimmick/forecast/evidence fixtures, full Core, and the same 26 relevant CoreIntegration fixtures used by Phase 4. Preserve the frozen D2 forecast reference. Keep test failures and infrastructure failures distinct.

## Change locality

The expected product edit scope is three rule files, plus a small owner-local helper only if needed. Understanding remains within each selection rule, existing geometry/admission contracts, deterministic RNG, and its evidence caller. No editor needs to learn unrelated gimmick rules to change one selector. Full Core/integration verification remains required because accepted transitions and forecast behavior are shared contracts. Allocation/time benefits remain expectations until measured.
