# Chapter Map Stage Placement — Implementation Plan

**Goal.** Give players distinct non-combat stage choices within each map column and delay Chapter 1 shops and training grounds until the third playable column. A column is a graph depth. The start marker is depth 0 and the fixed 1-1 battle is depth 1.

| Placement rule | Chapter 1 | Chapter 2 |
|---|---|---|
| Copies of one non-combat `StageKey` at one depth | At most one | At most one |
| Different keys of the same kind at one depth | Allowed | Allowed |
| Copies of one combat key at one depth | Allowed | Allowed |
| Earliest random shop or training ground | Depth 3 | Depth 2 |
| Earliest random recovery stage | Depth 2 | Depth 2 |

Keys become available again at the next depth, subject to the existing chapter-wide exclusion of the first-stage key. Earliest depth means eligibility. Existing chapter minimums still apply across the whole map. Development pins retain their existing depth override and count toward the minimum for their kind.

## Phase 1 — Enforce distinct non-combat keys during Core generation

- [x] Add a failing Core case for each row in the acceptance table below. Use test-owned pools and arbitrary keys so the tests also work when production content changes.
- [x] Make Core own one calculation of remaining capacity for a kind at a depth. For a non-combat kind, start with the set of drawable keys, apply the existing first-stage exclusion, remove keys fixed at that depth, then subtract the number of reservations of that kind that still need a key. A fixed key already absent from the drawable set consumes no second key. For combat, any drawable key can fill all remaining eligible slots. Use the existing kind classification from the stage pools.
- [x] In `ChapterGraphGenerator.AssignKinds`, place fixed nodes first and retain the seeded slot order for minimum reservations. **Accept a reservation layout only when it meets every minimum and all remaining slots can be filled.** For each depth, the combined remaining capacity of eligible positive-weight kinds must cover its free slots. If it falls short, revisit movable minimum reservations in deterministic order, including reservations already satisfying their own minimum. Exhaust feasible alternatives before reporting a configuration error. Zero-weight kinds supply their required minimum and never enter the weighted draw.
- [x] Fill free slots by drawing from positive-weight kinds with capacity at that depth. Each eligible kind contributes its configured weight once. As soon as a kind exhausts its keys, draw from the remaining eligible kinds with their existing relative weights.
- [x] In `ReduceConsecutiveKinds`, evaluate both destination depths **after** removing the outgoing reservations and adding the incoming ones. Accept a swap only when it satisfies depth and capacity constraints and improves the existing repeat score. In `AssignStageKeys`, draw uniformly from the remaining keys for that kind and depth. Keep topology, kind placement, and key selection on their existing separate random streams.
- [x] Use the existing cross-table boundary in `ChapterGraphSpec` and `StageGeneratorSystem.BuildSpec` for key-aware validation. The map SO alone has no candidate keys. Check minimum placement at narrow widths and residual fill at wider widths, accounting for the single first layer. Use the same capacity rules during graph preparation with actual pins and widths. Report an impossible configuration with its map and conflicting placement requirement before publishing a graph.

| Core acceptance case | Required result |
|---|---|
| One column has two shop slots and two distinct shop keys | Both keys may appear together. With only one shop key, the other slot draws from eligible kinds. Repeated combat keys remain legal. |
| Two playable columns of widths 1 and 2. Shop has one key and positive weight. Recovery has one key, zero weight, and minimum 1. Both kinds are eligible from depth 1. | Every seed produces a shop in the first column and a shop plus recovery in the second. A recovery reservation in the first column must move even though it already meets the minimum. |
| The same two columns with only one positive-weight shop key and no recovery or combat capacity | The width-two column cannot be filled. Preparation reports the conflict and publishes no partial graph. |
| The first-stage key and a development pin in another column name the same shop. A second shop key is available. | Both fixed nodes keep their keys. The second shop key remains drawable in the pinned column. Cover a pin on the first node separately under the existing pin-precedence rule. |
| A proposed cross-column swap improves the consecutive-kind score but would exhaust a destination's distinct keys | Skip that swap. A legal swap still preserves fixed nodes, minimum counts, depth limits, and topology. |

**Review point.** Demonstrate the feasible and impossible two-column cases together. The first proves that a bad reservation can be repaired. The second proves that exhausting the candidate pool produces a useful failure.

**Phase 1 review, 2026-11-22.** Unity 6000.0.73f1 passed all 21 selected EditMode cases (Core and CoreIntegration). The initial acceptance run reproduced eight failures in ten cases. With playable widths 1 and 2, seeds 0 through 127 placed the shop first and the shop plus recovery second. At the chapter entry boundary, disabling the recovery reservation on the same map and seed reported map 1 and depth 2 and preserved the Buffer snapshot.

Minimum reservations follow the shuffled slot order. Each tentative placement must leave a feasible completion for every remaining minimum and weighted slot. The same per-depth key capacity governs validation, draws and cross-depth swaps. Map validation checks both width bounds. Development pins are checked against their seeded widths because a node ID can change depth. The review also verified the existing exception for a null distribution rule.

## Phase 2 — Tune Chapter 1 through the existing map asset

- [x] In `Assets/ProjectL/DataBaseSO/InGameGroup/StageMap/Item/StageMap_Chapter1.asset`, change `shopDistribution.minDepth` and `enhancementDistribution.minDepth` from 2 to 3. Training grounds already use the enhancement pool. Keep recovery at 2 and the fixed first-stage key at 1120.
- [x] Inspect the asset diff for those two value changes. In Chapter 2, confirm that shop, enhancement, and recovery each retain minimum depth 2.
- [x] Exercise normal graph preparation with test-owned chapter settings. Confirm that Chapter 1 depth 2 excludes shops and training, recovery is eligible at depth 2, and each delayed kind can first appear at depth 3. Confirm that Chapter 2 still admits both facility kinds at depth 2.

**Review point.** Future facility-timing changes use the chapter asset. The generator consumes `MinDepth` without reading chapter IDs, shop prices, or player gold.

**Phase 2 review, 2026-11-22.** The Chapter 1 asset diff changed two minimum depths from 2 to 3. Recovery starts at depth 2 and the fixed first-stage key is 1120. Chapter 2 admits all three facility kinds from depth 2. Both graph preparation cases passed across 64 seeds per chapter using test-owned maps and pools.

## Phase 3 — Verify regression and integration boundaries

- [x] In `ChapterGraphGoldenTests.ChapterSettings_KeepRecordedGraph`, inspect seed 0. Its recorded nodes 3 and 4 both use shop key 20 at depth 2. Assert that the duplicate disappears and compare node IDs, depths, width indices, and connections with the recorded topology before updating expected stage assignments. Pair it with the two-distinct-shop-keys case from Phase 1.
- [x] Run the existing graph generation, distribution, contract, repeat-reduction, lane-change, and golden EditMode suites. Verify deterministic output for identical inputs across connection modes, fixed-node behavior, and weighted shares when all kinds are eligible.
- [x] Run the relevant CoreIntegration distribution and authoring suites and `DataBaseAssetTests`. Check that an already published graph retains its assignments when settings change. Use the approved AppData-enabled path for Unity 6000.0.73f1 and report the results at the phase review.

**Phase 3 review, 2026-11-22.** Unity 6000.0.73f1 passed all 237 selected EditMode cases, including 39 `DataBaseAssetTests`. Before refreshing the four golden records, each graph matched its original node IDs, depths, width indices, and connections. Chapter settings seed 0 now places combat key 12 at node 3 and shop key 20 at node 4. The three default connection modes replace the duplicate shop at seed 4 with recovery. Tests also confirmed distinct shop keys can share a column, deterministic generation, preserved fixed nodes, relative weighted shares, and retention of the published graph after settings change. The training distribution fixture uses width 1 so its single positively weighted training key can cover the remaining slots while exercising the same minimum and kind rules.

**Change boundary.** Stage pools supply the keys and the map asset supplies distribution settings. Capacity is derived during validation and generation. The existing graph remains the published source for Buffer and View consumers. Stage placement work therefore requires Core generation and graph-publication regression checks. It introduces no public API, save format, purchasing, or View changes.

Stop after each phase for review. All checkboxes describe planned implementation or verification.
