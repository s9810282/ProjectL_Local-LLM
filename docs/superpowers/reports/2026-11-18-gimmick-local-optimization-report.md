# Local gimmick optimization — execution record

**Status:** Complete. Focused comparison, allocation reduction, independent review, full Core, and selected integration gates passed.

**Authorized scope:** local Eruption, Meteor, and Haboob optimization, selected by the user after comparing it with a broader shared-occupancy change. This does not start Phase 5. No commit/push.

## Changes

Only three product files changed in this task:

- `LavaEruptionGimmickRule.cs`: cache each candidate's cross within one planning call; use indexed intersection/landing loops and stop target-site search at the first match. Existing admission, reservations, and latest-state reconciliation remain in place.
- `MeteorGimmickRule.cs`: retain square anchors during selection and fallback, compare square intersection directly, and materialize cell arrays only for selected footprints.
- `HaboobGimmickRule.cs`: map the same random index to the same row-major anchor, omitting the old location without allocating a candidate list.

The original versions of these files are preserved under `C:/Temp/ProjectL-GimmickOptimization-20261118/baseline/`. They include the earlier uncommitted D2/Phase 4 work, so compare against those snapshots to isolate this optimization from that work.

## Measurements

Unity **6000.0.73f1**, isolated batch EditMode, fixed test-owned inputs. Each workload uses eight warm-up calls and nine samples of 24 calls. Tables show per-call medians. Fixture construction and serialization are outside the measured intervals. Time is measured with allocation recording stopped.

The .NET allocated-byte API returned zero for a known allocation probe (`baseline.xml` records the failed instrumentation check). Unity's `GC.Alloc` ProfilerRecorder was then validated against eight known allocations, following the installed performance-test package's approach. **Counts below are allocation calls, not bytes.** The Unity-specific recorder stays in CoreIntegration tests; no engine reference was added to the pure Core assembly.

| Workload | Allocation calls before → after | Reduction | Time before → after (µs) |
|---|---:|---:|---:|
| Eruption planning, 8×8 | 434 → 107 | 75.3% | 36.38 → 19.12 |
| Meteor planning, 8×8 | 347 → 94 | 72.9% | 42.50 → 12.51 |
| Blocked Meteor planning, 8×8 | 110 → 2 | 98.2% | 9.35 → 2.48 |
| Haboob initialization, 8×8 | 36 → 31 | 13.9% | 5.12 → 3.82 |
| Eruption planning, 32×32 stress case | 10,790 → 1,839 | 83.0% | 914.75 → 535.92 |
| Meteor planning, 32×32 stress case | 8,077 → 98 | 98.8% | 1,406.65 → 103.65 |
| Blocked Meteor planning, 32×32 stress case | 2,702 → 2 | 99.9% | 252.05 → 58.63 |
| Haboob initialization, 32×32 stress case | 41 → 31 | 24.4% | 12.50 → 3.84 |
| Eruption target capture | 152 → 97 | 36.2% | 8.88 → 5.23 |
| Eruption landing search | 1,219 → 1,021 | 16.2% | 91.74 → 106.39 |

Landing timing was 84.01 µs in the first optimized run and 106.39 µs in the final run despite unchanged landing code between those runs. Its repeatable allocation reduction is retained; **no landing CPU speedup is claimed**. These are selector microbenchmarks, not frame-time or PlayMode acceptance evidence. The 32×32 case is a stress input, not a claim about production board sizes.

Raw evidence is in [the evidence directory](2026-11-18-gimmick-local-optimization-evidence/): `baseline.csv`, `red.csv`, `optimized-first.csv`, `optimized.csv`, and the frozen `selection-baseline.txt`.

## Correctness and regression

The original implementation produced a frozen **681-scenario** reference covering seeded planning, blocked boards, insufficient sites, fallback placement, Haboob initialization/relocation, target capture, and full-footprint landing candidates. After both optimization passes, selections, order, clocks, and final RNG matched exactly. Existing independent gameplay tests remain unchanged.

Artifacts are under `C:/Temp/ProjectL-GimmickOptimization-20261118/`.

| Gate | Result | Artifacts |
|---|---|---|
| Original profiler baseline and frozen comparison | 2 passed | `baseline-profiler2.xml`, `.log` |
| Allocation reduction before product edits | Expected failure: all four selected workloads retained exactly their original allocation counts | `allocation-red.xml`, `.log` |
| Final focused behavior, D2 forecast reference, and allocation reduction | 44 passed, 0 failed | `focused-final.xml`, `.log` |
| Intermediate full Core | 6,169 passed; one opt-in capture guard failed; 12 skips. Added the explicit-mode guard so normal full runs do not attempt to recapture the reference | `core-final.xml`, `.log` |
| Final full Core | 6,169 passed; 0 failed; 13 skips (12 existing opt-in diagnostics plus the new manual baseline capture), 6,182 total | `core-final2.xml`, `.log` |
| Selected CoreIntegration, same 26 fixtures as Phase 4 | 215 passed; 0 failed; 0 skipped | `integration-final.xml`, `.log` |

One independent read-only review of the three-file delta, including the final indexed loops, found no actionable issue. It checked deterministic draw counts, stable candidate removal, fallback completeness, square geometry, degenerate Haboob choices, and ownership. No blanket speedup claim is made. Review exclusions were the earlier D2/Phase 4 implementation itself, actual PlayMode/frame performance, and memory exhaustion on extreme board sizes; this task preserves those existing scope boundaries rather than expanding into them.

## Locality and limits

Before the change, each selector allocated representations that could be reconstructed or reused locally. Afterwards, changes to each selector still require understanding only that rule's geometry, ordering, RNG contract, and existing admission/evidence callers. No shared runtime cache, state copy, service, Job, registration layer, or package was added. Public contracts and Buffer transaction ownership are unchanged.

Focused comparison follows the actual dependency path; full Core and selected integration remained mandatory gates and passed. Shared landing admission still scans terrain/entities, and Chain evidence still queries occupants along its path. Those are recorded candidates for a later measured change, not edits made here. Existing D2 reference data, unrelated assets, View, scenes, and production settings are preserved. Final static checks include matching test `.meta` files, LF source files, and clean `git diff --check`. Two pre-existing CRLF rule files were normalized to LF after the runs with source content verified identical apart from line endings.
