# Enemy AI tornado landing forecast — task plan

**24–25 November 2026 · Core plan · done (TL-a, TL-b, TL-c with fix A and batched misses); +12% thinking time on tornado stages accepted by the user. Not committed — split in §8.3.7.**

Design: [2026-11-24-enemy-ai-tornado-landing-forecast-design.md](../specs/2026-11-24-enemy-ai-tornado-landing-forecast-design.md) (TL1–TL8). Decisions: Q-TL1–Q-TL4 all A (user, 24 November: "권장안대로 계획"). The user also asked that enemies must not think longer (TL8, design §5).

Scope: `ProjectL.Core.Application`, plus test code in `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration`. There are no Buffer, View, DB, Factory or public contract changes.

## 0. Starting point

| Item | State |
| --- | --- |
| Branch | `feature/Cheon/Core/NewCombatSytem`, HEAD `fb2b6001e`. Design A committed as `412be96f4`. |
| Test baseline (design A record, plan A §6) | Full `ProjectL.Tests.Core`: 6838 cases, 0 failed. `ProjectL.Tests.CoreIntegration`: 1416 cases. Failures then were 2299 tail boss draft plus three trait growth cases; `226607d6a` fixed the trait growth cases. T0 reruns both. |
| Behavior baseline (pre-measurement, design §1) | Defaults: Chapter 1 attacks/moves/ends 184/384/56, Chapter 2 135/270/40. Production: Chapter 1 180/364/53, Chapter 2 139/263/41. |
| Rough latency (pre-measurement, with diagnostics overhead) | Chapter 1 tornado stages: defaults mean 18.5 ms / max 104 ms per decision; production 13.8 / 104. T0 measures these again without overhead. |
| Working tree | Other sessions' View files are uncommitted. Do not touch them. |
| Unity | Close the editor for batch runs. After each run, restore the FMOD catalog and cache and the font SDF assets if they changed. Back up their current state first, not HEAD. |

## 1. Choices this plan makes

**Confirmed as-is (user, 24 November: "그대로, TL-a 진행").** The design was updated to match TP-1, TP-2, TP-3 and TP-7: TL8, the §4 table, §5 and the proposed phases.

| ID | Choice | Differs from the design? |
| --- | --- | --- |
| TP-1 | **No separate static mask; one base set per world, shared by all units.** The runtime landing iterator is split into a mover-agnostic core, `TornadoCalculator.OccupiableCellSteps(input, excluded, candidates, reservations)`, which yields one cell per step. The mover wrapper `LandingSteps` calls it, unchanged in behavior. The forecast runs the core once per decision on the estimated world with nothing excluded, giving base set B, the free cells with every unit in place. Unit `u` ending at `e` lands in B − {e} ∪ {origin}, the origin only if `MovementRouteValidator.CanOccupy` allows it with `u` excluded. One rule, no copy of `CanOccupy`, one 169-step pass per decision instead of one per unit. | Yes: TL8's "static landing mask per forecast, unit cells subtracted per evaluation" becomes one base set per decision. The risk-cell list per forecast stays. |
| TP-2 | **Two preparation points.** The base set (and the terminal units' outcomes) is prepared once per decision in `SelectUtility`, before the actor loop, only when the forecast has a relocating fact. Risk-cell outcomes are prepared per actor in a new phase `UtilityLanding` in `EnemyActionCandidates`, before the Hold exposure. The prepared key is the unit's current state on the estimated world. Other keys compute synchronously and are counted; this covers a precise projected world or damage taken before the throw. | Yes: TL8 said readers never compute and `UnpreparedLandings` must be 0. Now 0 is required for the prepared keys only. The hard criterion is step size (design §5). |
| TP-3 | **The threat histogram is computed on first use** and memoized per unit per decision. It is at most 169 dictionary lookups, about 10 µs. | Yes: TL8 listed it as a prepared step. |
| TP-4 | **The beam passes the first tornado contact as a one-cell path.** `EntryRisk` keeps `ThrowCell`. The contact's `UnknownPosition` no longer enters the beam's entry gaps; there it would trigger the unbounded rule. The route rank `(Throws, Contacts)` is unchanged. | Not covered by the design |
| TP-5 | **Death ends for terminal cutoffs.** `possibleDeathEnd` = the earliest over landing outcomes. `deathEnd` is certain only if every landing dies, the zero-loss group included. | Not covered by the design |
| TP-6 | **`ScoredHpLoss` is an exact fraction** (`HazardLoss`, BigInteger numerator and denominator, like the placement weights). The scorer converts it to ‰ once, rounding down. | Detail of TL4 |
| TP-7 | **The rename comes first** (T1, mechanical). Later tasks then use the new names, and the rename is verified on its own. | Yes: the design put the rename in TL-b |
| TP-8 | **Production tuning in the corpus.** The harness gains an option, environment variable `PROJECTL_ENEMY_AI_TUNING=production`. It runs the session path (partition 1) with the DB `EnemyAiTuning_Default` values. It is kept, because both settings are now part of every enemy AI measurement. The pre-measurement used a temporary hook instead. | Not covered by the design |

## 2. Phases

| Phase | Content | Stop point |
| --- | --- | --- |
| TL-a | T0 baselines, T1 rename, tests first (T2–T5), then the hazard side (T6–T11). Background: full Core and CoreIntegration. | Report: hazard numbers and preparation done; focused tests; background runs started |
| TL-b | First placement (landing group, pit expansion), player risk, next-turn strike, tests (T12–T16). | Report: scoring done; focused tests; background runs started |
| TL-c | Corpus behavior on both settings, design §5 acceptance table, full regression, records (T17–T20). | Report: verification complete, ready to commit |

## 3. TL-a tasks

### T0 — Baselines (current code, no Core change)

1. Background: full `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration`.
2. `EnemyAdvancePreparationMeasurements`: add a tornado stage fixture next to N5, N6, N8 and G16, built from stage 1124. Test code only.
3. Measure the baseline with this harness: largest structural step, allocated bytes, gen-0 collections, preparation frames per decision.
4. Corpus baseline with `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`: the design §1 subset (Advance and HoldBack, no loadout), both settings. Keep the raw TSVs for TL-c.
   - Add the production-tuning option first (TP-8, test code).
   - Record per stage: decisions, attacks, moves, ends, mean/max ms, work units. Record the six tornado stages separately.

### T1 — Rename `QuicksandForecast` → `FirstPlacementForecast` (TP-7)

- Type and file: `TurnEndTerrainForecast.cs` keeps the type. Do not move files, to keep the diff small.
- Rename `HazardExposure.Quicksand` → `FirstPlacement`. References: `StageHazardForecast` (+ `.Verification` field label), `EnemyThreatField`, `EnemyUtilityScorer`, `EnemyDecisionSession`, `EnemyActionCandidates`, `EnemyDecisionSideCacheTests`.
- Keep local names that talk about quicksand itself, such as the pit branch in `AssessTerrain`.
- Check: the focused filter run (T11) gives the T0 result, with no behavior change.

### T2 — Tests: landing rule and relocation outcome (fail first)

New file `Assets/Tests/EditMode/TornadoLandingForecastTests.cs` (`ProjectL.Tests.Core`). It reuses `EnemyCombinedHazardAssessmentTests.Input` / `Tornado()` / `WithStorm` (internal static). Do not widen private helpers of other files; copy small ones.

1. `SweepOnSafeBoardIsBoundedByTheLandingSet`: actor on the published sweep path, nothing else on the board → `Known 0, Possible 0, Scored 0`. The expected landing count comes from `TornadoCalculator.GroupedLandingCandidates` in the test, not a literal.
2. `OneWarnedRockfallLandingIsExpectedNotWorst`: one warned rockfall cell in the landing set → `Possible` = rock loss, `Scored` = rock loss / |L|.
3. `EntryContactUsesTheSameLandingSet`: a route through the current footprint → same numbers as a sweep throw from the contact cell.
4. `LavaKeepsTheUnboundedRule`: lava eruption and lava chain cases still give whole health as possible.
5. `ImmuneActorIsNotRelocated`: unchanged behavior (forced-movement immune).

### T3 — Tests: memo and gate (fail first)

Same file:
1. `GateIsFalseWithoutTornado`: `MayRelocate` is false; the memo stays empty after a full decision on a tornado-free fixture.
2. `PreparedAndUnpreparedGiveTheSameExposure`: one call with the prepared memo, one without. Same `Known`, `Possible` and `Scored`. The unprepared one raises `UnpreparedLandings`.
3. `HoldAttacksAndLethalityShareOneLandingPass`: Hold, two in-place attacks and the lethality check on one sweep cell → one base-set pass and one outcome per risk cell (memo counters).
4. `SecondEndpointCostsOnlyAnAdjustment`: a second beam endpoint of the same unit adds no base-set pass.

### T4 — Rewrite the old-rule tests (the user's tests)

- `EnemyCombinedHazardAssessmentTests.RandomLandingIsNotKnownSafe` → assert `Known 0`, a bounded `Possible`, and `Scored` from the landing set.
- `TornadoBeforeRailMakesRailContactUncertain` → `Possible` = the rail loss at rail landings (whole health only if the rail hit is lethal). Keep the evidence check.
- `TwoHazardsCannotOvercountLife` → recheck. A 100% rockfall cell in the landing set keeps `Possible` = health; `Scored` = health × rock cells / |L|.
- `HazardForecastCharacterizationTests` T05–T07: regenerate the golden lines and review each changed number by hand in the record.
- Grep for any other tornado test that pins `PossibleHpLoss == CurrentHealth`; list them in the record.

### T5 — Test: decision level (fail first)

`EnemyUtilityDecisionTests` (or the new file): defaults, an enemy on the sweep path next to a player, with Kill Chain on the player side so the action is estimated. Expect Attack. Today it escapes (case 1124, design §1.3).

### T6 — Shared landing rule (TL1, TP-1)

`TornadoCalculator.cs`:
- New `internal static IEnumerable<string> OccupiableCellSteps(input, excluded, candidates, reservations, skip)`: the loop now in `LandingSteps`, with the `CanOccupy` check, one cell per step.
- `LandingSteps(input, mover, …)` calls it with `excluded = [mover]` and `skip = unit.Anchor`. It is still private to the runtime.
- `GroupedLandingCandidates` is unchanged. There is no runtime behavior change, and the runtime tests in §6 confirm it.

### T7 — Relocation outcome kind (TL2)

`HazardImpact.cs`:
- `HazardImpactOutcome.Relocation` (applies, no loss, relocates over the runtime landing set).
- A flag `Relocates` next to `Displaces`; they are mutually exclusive.
- `TornadoGimmickRule.ThrowImpact` returns `Relocation`. Immune units still get `Ignored`.

### T8 — Forecast: risk-cell list, gate, preparation (TL8, TP-1, TP-2)

New partial file `StageGimmicks/StageHazardForecast.Landing.cs` (+ `.meta`):
- **Risk-cell list.** Built in `Builder.Prepare`: cells with any fact after the current boundary, vents and pits of the visible terrain, arrival-rule tiles, collapse-on-entry tiles. Check that `ReadSet` already covers everything it reads (environment, gimmicks); if not, add the entry and note it.
- **`MayRelocate(unit, path, endpoint)`.** A relocating entry fact on the path (`_entries`), or a relocating fact under the endpoint footprint (`_cells`).
- **`PrepareBaseSteps(world, memo)`.** Drives `OccupiableCellSteps` with nothing excluded into the memo's base set B (one cell per step). Once per decision.
- **`PrepareUnitSteps(unit, world, memo)`.** For each throw order the unit can meet (entry, enemy side end, player side end; at most three), runs one continuation per risk cell in B ∪ {origin}, one per step.
- **New `StageGimmicks/HazardLandingMemo.cs` (+ `.meta`).** Holds B per world, risk outcomes keyed by (unit state, throw order, world, cell), and counters (`BasePasses`, `RiskOutcomes`, `Unprepared`).

### T9 — Continuation and three numbers (TL3, TL4, TL7, TP-5, TP-6)

`StageHazardForecast.cs` / `.Landing.cs`:
1. Make `EvaluateFixed` resumable: `(…, int startAfter = -1, bool terrainDone = false)`. The same loop body serves the normal path and a landing. The unit stays untranslated: pass the landing cell as `endpoint`.
2. **Relocation inside the loop**, at a fact whose outcome `Relocates`:
   - stop the outer loop. Each continuation starts after that fact's group end (`_groupEnds`): the runtime throws a unit once per tornado source and sweep (`TornadoContactResolution.Thrown`);
   - for each live branch, read or compute the landing outcomes: risk cells through the memo, and the zero-loss group = |L(e)| − risk cells in L(e);
   - combine: `Known` = min, `Possible` = max, `Scored` = worst over branches of the weighted mean;
   - `possibleDeathEnd` = min, `deathEnd` = certain only if all landings die (TP-5).
3. **Relocation at entry** (`Evaluate` path loop): pass the entry fact index as today, but do not fold its `UnknownPosition` into `entryGaps`. `EvaluateFixed` handles it before the loop.
4. `unboundedPositionLoss` is set only by `Displaces` and by incoming `UnknownPosition` (arrival rules, AU5), as today.
5. Arrival-rule landing cells are bounded at current health and flagged `UnsupportedEffect`. Collapse cells are lethal. A landing cell under a later relocating fact before the player turn adds no loss.
6. `HazardExposure`: add `ScoredHpLoss` (`HazardLoss`). Every path that is not a relocation sets it equal to `PossibleHpLoss`. Update the two production constructors and the test constructors (`EnemyActionCandidateTests` ×3, `EnemyExchangeModelTests` ×5). New argument at the end, with a default = possible.
7. `.Verification`: compare `ScoredHpLoss` too.

### T10 — Memo wiring and preparation calls (TL8, TP-2, TP-4)

- `EnemyDecisionContext`: owns `HazardLandingMemo Landings` (new per decision).
- `StageHazardForecast.Evaluate(…, HazardLandingMemo landings = null)`: pass it to `EvaluateFixed` and `ConsiderTerminal`. With null, compute without counting (tests).
- `EnemyActionCandidates`:
  - new phase `UtilityLanding`: if the forecast has a relocating fact and the actor is not forced-movement immune, run `PrepareUnitSteps` before `HoldExposure`;
  - pass `_context.Landings` to every `Evaluate`;
  - TP-4: `EntryRisk.ThrowCell`; `Contact` keeps the contact's gaps without `UnknownPosition`; the beam passes `[ThrowCell]` as the path.
- `EnemyDecisionSession.SelectUtility`: once before the actor loop, and only when the forecast has a relocating fact, run `PrepareBaseSteps` and the terminal units' `PrepareUnitSteps`. Pass `world.Context.Landings` in `PositionFacts`, `CandidateLethality` and Hold.
- `EnemyDecisionDiagnostics.UnpreparedLandings`.
- Scorer callers: `PositionFacts` and `CheapScore` use `ScoredHpLoss` through `EnemyUtilityScorer.LossPermille(HazardLoss, remaining, max)` (rounded down). `LethalRank`, `HazardRank` and the beam escape keep `PossibleHpLoss`.

### T11 — TL-a checks before reporting

1. Focused batch run of `ProjectL.Tests.Core`, filter `Enemy|TurnEndTerrain|Hazard|Fumarole|Quicksand|Tornado`. New tests T2, T3 and T5 pass; T4 rewritten; no other change from T0. T5 may need TL-b (player risk); if it still fails, mark it and move it to TL-b.
2. Background: full Core and CoreIntegration.
3. Restore the side files.

## 4. TL-b tasks

### T12 — Landing group in the first placement (TL5, TL6)

`FirstPlacementForecast`:
- add a `LandingGroup` part: base set reference, count, endpoint removed, origin added, and the zero-loss count. Explicit `Placement`s remain for risk cells that change the unit, dead landings and pit exits.
- `Complete` is true unless a landing is relocated again before the player turn.
- Weights: group cells 1/|L| each; pit exits = exit weight × 1/|L|.

`EvaluateFixed` sets it when the throw happens before the player turn (entry or the enemy side end). A throw at the player side end leaves the first placement as today and sets `NextStrikeUnavailable`. Either way `AllowsNextStrikeEstimate` is false for a thrown unit.

### T13 — Threat histogram (TP-3)

`EnemyThreatField.PlacementThreats`:
- for a landing group, build on first use a histogram of `(lossPermille, lethal) → count` over the base set, using `Evaluate(unit, cell)`;
- memoize it per unit per decision (memo in `EnemyDecisionContext`);
- adjust it for the endpoint and origin.

`EnemyUtilityScorer.PlayerRisk`: the weighted mean includes the group as Σ count × `SingleRisk` / |L|. `WeightedMean` gets an `Add(points, numerator, denominator)` overload.

`EnemySelfDestructPosition.Estimate`: a group outcome has no per-cell world, so it returns null as today. The behavior is unchanged; a test pins it.

### T14 — Tests (fail first where new)

1. `ThrowBeforePlayerTurnAveragesThreat`: player risk is the mean over the landing set (expected value computed in the test from `EnemyThreatField.Evaluate`).
2. `ThrowAtPlayerSideEndKeepsThreatAtEndpoint`.
3. `ThrownUnitHasNoNextStrike` (both timings).
4. `PitLandingExpandsToExits`: a pit board (`TurnEndTerrainForecastTests` style).
5. `SelfDestructHolderThrownKeepsZeroDelta`.
6. Decision level `NoWalkIntoSweepPathForPosition` (case 1129): production weights. Moving onto the sweep path for next-turn strike loses to the attack.
7. T5 passes now.

### T15 — `.Verification` and the cache

- Compare the landing group in `CheckPlacements`.
- `CacheOnOffIdenticalTracesOnProductionStages` stays green (TL-c).

### T16 — TL-b checks

Same as T11, filter extended by `Threat|Placement|SelfDestruct`. Background full runs.

## 5. TL-c tasks

### T17 — Corpus behavior (both settings)

Same subset and harness as T0. Report against T0:
- attacks, moves and ends;
- decisions that changed, per tornado stage;
- published actions that end in a throw;
- earlier main kills per tornado stage;
- the other stages must be identical (decisions and work units).
- Compare with the pre-measurement bounds: *half* (no change) and *stay* (15–20 changes).

### T18 — Design §5 acceptance

| Metric | Criterion |
| --- | --- |
| Largest structural step (tornado fixture, minimum over repeats) | ≤ 0.1 ms |
| Allocated bytes per decision, gen-0 collections | not above T0 |
| Decision mean/max ms, preparation frames per decision, complete side time (tornado stages) | not above T0 |
| `UnpreparedLandings` for prepared keys | 0 (others reported, TP-2) |

On failure, use the design §5 fallbacks in order (finer steps, then no pit expansion). Ask the user before anything else.

### T19 — Full regression

Full Core and CoreIntegration, and the corpus with `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`: `EveryEnemyKindAttacksWhenItCan`, `CacheOnOffIdenticalTracesOnProductionStages`, `MeasureProductionStages`.

### T20 — Records

- Design: implementation note with the measured effect, replacing "not measured".
- This plan: execution record.
- CLAUDE.md status line.
- Session notes pointer.

## 6. Change impact

| Changed | Check together | Tests to rerun | No need to recheck |
| --- | --- | --- | --- |
| Rename (T1) | Quicksand forecast, threat placements | `TurnEndTerrainForecastTests`, `EnemyDecisionSideCacheTests`, `EnemyThreatField` tests via the filter | Quicksand runtime (`QuicksandSettlement`, `QuicksandPublication`) |
| Shared landing iterator (T6) | Runtime tornado throw | `TornadoGimmickResolutionTests`, `GimmickOccupancyTests`, `TailBossOccupancyTests`, `TornadoRuntimeIntegrationTests` | View |
| Relocation kind and continuation (T7–T9) | Tornado entry and sweep, terminal units on sweep paths, quicksand after landing | `EnemyCombinedHazardAssessmentTests`, `EnemyHazardForecastTests`, `HazardForecastCharacterizationTests`, `TurnEndTerrainForecastTests`, new tests | Lava eruption and chain (`Displaces`), meteor, rockfall, railway, haboob, white flame |
| `ScoredHpLoss` (T9, T10) | Hold, candidates, beam cheap score | `EnemyFollowupEstimateTests`, `EnemyForecastBindDecisionTests`, `EnemyUtilityDecisionTests`, `EnemyActionCandidateTests`, `EnemyExchangeModelTests` | Lethal filter and ranks |
| Memo and preparation (T8, T10) | Step order on tornado stages, per-frame budget | `EnemyAdvancePreparationMeasurements`, `EnemyAiBaselineTests` (work units unchanged by steps) | Stages without a tornado (gate false) |
| Placement group and threat (T12, T13) | Player risk, next-turn strike, self-destruct position | New tests, `EnemySelfDestructPositionTests` | Fumarole and quicksand placements (explicit placements unchanged) |
| Behavior | The six Chapter 1 tornado stages | Corpus | Chapter 2 and Chapter 1 stages without a tornado |

## 7. Commit

Made by the user. Suggested split:
1. T1 rename alone. Mechanical; easy to review and revert.
2. TL-a and TL-b code and tests.
3. Docs (design, this plan, the CLAUDE.md line).

The measurement harness fixture and the production-tuning option from T0 (TP-8) go with commit 2. Leave out other sessions' View files.

## 8. Execution record

### 8.1 TL-a (24 November, user "그대로, TL-a 진행"; Claude, not committed)

**Result.** Done. Focused Core run (filter `Enemy|TurnEndTerrain|Hazard|Fumarole|Quicksand|Tornado`): 1168 tests, 1155 passed, 12 skipped, 1 failed — the frozen forecast baseline, before its 9 changed lines were updated (§8.1.5). Full Core + CoreIntegration: see §8.1.6.

#### 8.1.1 T0 baselines (current code + T1 rename + harness options)

- Full Core + CoreIntegration: 8254 total, 8227 passed, 26 skipped, 1 failed (`DataBaseAssetTests.Chapter2TailBossDraftPreparesThroughTheDatabaseAdapterWithoutReplacingTheLiveStage`, failing before this work).
- Corpus, design §1 subset (Advance + HoldBack, no loadout; 34 stages, 68 runs):

| Setting | Attacks | Moves | Idle / reachable | Mean ms | Max ms |
| --- | --- | --- | --- | --- | --- |
| default | 319 | 654 | 136 / 518 | 18.86 | 139.14 |
| production (TP-8) | 319 | 627 | 134 / 507 | 14.31 | 98.56 |

  Tornado stages 1123, 1124, 1129, 1130, 1131, 1142, production, three runs with identical decisions: 175 decisions (Attack 59, Move 102, End 14), latency mean 13.69 ms, max 83.89 ms (minimum over repeats). Raw TSVs are in the session scratchpad (`t0-corpus-default`, `t0-corpus-prod`, `t0-tornado-prod-r2`, `-r3`).
- **Measurement change (T0.2–T0.3).** The tornado fixture is a synthetic `TN8` (N8's enemies plus a warned tornado, member 200 at (5,1)), not a copy of stage 1124: `EnemyAiPreparationTestData` builds open encounters, not DB stages. It checks that the enemy side starts with a warned tornado. Both capture tests take `PROJECTL_ENEMY_AI_FIXTURES` (comma list; default unchanged).
  - Structural atoms (`CaptureStructuralAtoms`, fixtures TN8;N8, minimum over 4 repeats): largest step 0.0684 ms (N8), TN8 0.0680 ms; none above 0.1 ms.
  - Prepared service, acceptance mode `phase-7-service`, TN8: 120 decisions, 6.88 frames per decision, preparation 5.58 ms and execution 0.98 ms per decision, update p99 1.063 ms, 0.83 GC collections per 100 decisions. Allocated bytes are not available in this runtime (counter −1).
  - The old capture mode `prepared-service` fails on N8 too (its reference path is stale); it is not used.
  - The corpus also records a per-decision largest step (`largestStepTicks`). That is the maximum of a decision's steps in one run, not the per-atom structural minimum, so it carries GC noise (median 0.19 ms). It is kept for relative comparison only.

#### 8.1.2 Order of work

T1 (rename) and the harness options were done first. The code (T6–T10) was then written while the baselines ran, before the tests (T2–T5). To still show the tests fail first, the throw impact was switched back to the old `Displacement` for one run: 11 of the new and rewritten tests failed as expected, including the decision test (Move instead of Attack, the 1124 escape). With the old rule the frozen forecast baseline passed unchanged, so nothing outside the tornado changed.

#### 8.1.3 What was built

| Task | Change |
| --- | --- |
| T6 | `TornadoCalculator.OccupiableCellSteps(input, excluded, candidates, reservations, skip)`; `LandingSteps` calls it (runtime unchanged). |
| T7 | `HazardImpactOutcome.Relocates` / `Relocation`, marker `IRelocatingHazardImpact`; `ThrowImpact` returns `Relocation` (immune units still `Ignored`). |
| T8 | New `StageGimmicks/StageHazardForecast.Landing.cs` and `HazardLandingMemo.cs` (+ `.meta`): relocation index built in the forecast constructor, `MayRelocate`, `EntryRelocates`, risk cells per throw order, `PrepareBaseSteps`, `PrepareUnitSteps`, `PrepareTerminalSteps`. |
| T9 | `EvaluateFixed` resumes after a throw's group end (`startAfter`) at the landing cell; `Relocate` combines landing outcomes (known min, possible max, scored = worst pre-throw branch of the landing mean). Entry throws are evaluated at the contact cell. `HazardLoss` and `HazardExposure.ScoredHpLoss` (default = possible). Verification compares `Relocates` and `ScoredHpLoss` and shares one memo. |
| T10 | `EnemyDecisionContext.Landings`; `Evaluate(…, landings)`; `PositionFacts` and `CandidateLethality` take the memo (the two reflection delegates in `EnemyFollowupEstimateTests` and `EnemyForecastBindDecisionTests` gain the parameter); phase `UtilityLanding` in `SelectUtility` (base set + terminal units) and in `EnemyActionCandidates` (per actor, not in follow-up contexts); `EntryRisk.ThrowCell` / `ThrowPath` (TP-4); scorer `LossPermille(HazardLoss, …)` used by `PositionFacts` and `CheapScore`; `EnemyDecisionDiagnostics.UnpreparedLandings` and `LandingBasePasses`. |

#### 8.1.4 Decisions made during the work (accepted: user, 24 November, "Accept, start TL-b")

- **TP-9 — a throw whose cell is not published yet is a two-way branch.** An unpublished sweep (direction chosen later, within the horizon) is a cell-less fact applied to every unit. Before, every unit got possible loss = whole health in those phases (T01: 315 board cells at 100). Now it is "not thrown" (continue at the standing cell) and "thrown" (landing distribution); known = min, possible = max, scored = the worse of the two. This follows TL4's worst-over-branches rule; the design did not mention cell-less throws.
- **TP-10 — arrival-rule and collapse landing cells come from the decision input.** The side cache's read set does not compare mines, badges or weak-ground counts, so a reused forecast could hold stale ones. They live in the memo (`ArrivalCells`, `CollapseCells`), built from the decision input. Test `ArrivalTilesComeFromTheDecisionInput`.
- **TP-11 — projected worlds adjust the decision's base set.** A precise projected world does not run a new 169-cell pass: cells whose unit or structure occupancy changed are added (if `CanOccupy` holds there) or removed. Terrain changed by the projection (a broken wall) is not seen; one more explicit approximation next to TL2's.
- **TP-12 — one result per throw is remembered.** When nothing happened before the throw (one branch, no damage), the combined result is a function of the evaluation's arguments and is memoized (`RelocationKey`). Hold, in-place attacks, lethality and the terminal cutoffs read it again instead of re-combining.
- **TP-13 — the safe group is one representative continuation, not literal zero.** Cell-less facts after the throw apply to every landing, so the non-risk cells share one continuation at the first non-risk landing cell (board order), counted |L| − r times.
- Kept from today's rule: a unit whose position is already unknown, a multi-cell unit, or an entry whose caller already passed `UnknownPosition`.
- `HazardLoss` uses `long` with checked arithmetic and gcd reduction, not `BigInteger` (TP-6). Bound: health × product of landing counts over at most three nested throws, far below `long`.
- First placement in TL-a: a throw before the player's turn gives the "position uncertain" placement only when some landing outcome affects position (a pit landing), as before; otherwise none. TL-b replaces this with the landing distribution and next-turn strike 0.

#### 8.1.5 Tests

- New `Assets/Tests/EditMode/TornadoLandingForecastTests.cs` (+ `.meta`), 11 tests: T2 ×5, T3 ×4, cache safety ×1, T5 ×1.
- T4 rewrites, `EnemyCombinedHazardAssessmentTests` (the user's file):
  - `RandomLandingIsNotKnownSafe`: possible 0, scored 0 (no other hazard).
  - `TornadoBeforeRailMakesRailContactUncertain`: possible = whole health (the rail landing is lethal), scored = health / |L|.
  - `TwoHazardsCannotOvercountLife`: the railway is no longer evidence (the actor is thrown before the train, and its standing cell is not a landing); scored = health / |L|.
  - `UncertainKillDoesNotSuppressRemainingHazards`: the main's throw now has only safe landings, so the battle does not end and the actor's rockfall is known (20).
  - `CurrentTornadoEntryIsRiskEvenBeforeNextSweep`: the accumulated-entry check now passes the throw cell as the path with `UnknownPosition` removed (TP-4).
- Other tests pinning possible = health for a tornado throw: none (`EnemyHazardForecastTests` lines 274 and 318 are not throws and pass).
- Frozen forecast baseline (`docs/superpowers/reports/2026-11-17-hazard-forecast-d2-evidence/forecast-baseline.txt`): 9 of 67 scenario lines updated (B-X8 ×5, T01, T05, T06, T07). Reviewed by comparing old-rule and new dumps line by line:
  - no known loss changed;
  - every changed possible loss went from 100 (unknown position) to a bounded value: 0 when no landing is dangerous, still 100 when a landing is a lethal rail cell;
  - evidence and bind changes follow the order: a unit standing on a rail cell is thrown before the train, so the railway leaves its evidence; rockfall cells occupied by other units are not landings, so the possible bind from rockfall goes;
  - path lines now list the tornado facts met after an entry landing (a second throw by the sweep).

#### 8.1.6 Full run

Core + CoreIntegration after the baseline update: 8265 tests (T0's 8254 plus the 11 new), 8238 passed, 26 skipped, 1 failed — the same `DataBaseAssetTests.Chapter2TailBossDraft…` as at T0 (stage 2299 not found). Side files (FMOD catalog and cache, fonts) restored after every run.

#### 8.1.7 Files (commit split §7)

- Commit 1 (rename): `TurnEndTerrainForecast.cs`, `StageHazardForecast.cs` / `.Verification.cs` (rename lines only), `EnemyThreatField.cs`, `EnemyUtilityScorer.cs`, `EnemyActionCandidates.cs`, `EnemyDecisionSession.cs`, and the four tests' `.FirstPlacement` lines. The rename and the TL-a code share these files, so splitting needs hunk staging; one commit for both is also fine.
- Commit 2 (code + tests): `TornadoCalculator.cs`, `TurnEndTerrainOccupancy.cs` (`IsEndTerrain` internal), `HazardImpact.cs`, `TornadoGimmickRule.cs`, `StageHazardForecast.cs`, `.Verification.cs`, new `StageHazardForecast.Landing.cs` and `HazardLandingMemo.cs` (+ `.meta`), `EnemyDecisionContext.cs`, `EnemyDecisionDiagnostics.cs`, `EnemyDecisionSession.cs`, `EnemyActionCandidates.cs`, `EnemyUtilityScorer.cs`; tests `TornadoLandingForecastTests.cs` (+ `.meta`), `EnemyCombinedHazardAssessmentTests.cs`, `EnemyFollowupEstimateTests.cs`, `EnemyForecastBindDecisionTests.cs`; harness `EnemyStageBehaviorCorpus.cs`, `EnemyAdvancePreparationMeasurements.cs`, `EnemyAiPreparationTestData.cs`; the frozen baseline file.
- Commit 3 (docs): design, this plan, the CLAUDE.md line.

### 8.2 TL-b (24 November, user "Accept, start TL-b"; Claude, not committed)

TP-9 to TP-13 were accepted with the same message.

**Result.** Done. Focused Core run (filter extended with `Threat|Placement|SelfDestruct`): 1318 tests, 1306 passed, 12 skipped, 0 failed. Full Core + CoreIntegration: see the end of this section.

#### 8.2.1 What was built

| Task | Change |
| --- | --- |
| T12 | `FirstPlacementForecast.Groups` (new `LandingGroup` in `HazardLandingMemo.cs`: unit, base set, standing cell, origin, excluded cells, count, per-cell weight, the decision memo). `Relocate` builds the first placement when the throw comes before the player's first opportunity: explicit placements for risk cells (survivor moved there, death, pit exits scaled by 1/\|L\|, a second throw's distribution scaled), one group for the rest. The result is "position affected", so next-turn strike is 0. A throw at the player side end keeps the first placement as before and sets `NextStrikeUnavailable`. |
| T13 | `EnemyThreatField.PlacementThreats.Groups`: per group a list of (threat, cell count). The base-set histogram is built once per decision per (field, unit, base set) through `HazardLandingMemo.Cached`, then adjusted for the standing cell, the excluded cells and the origin; a count mismatch throws. `EnemyUtilityScorer.PlayerRisk` adds the buckets (count × cell weight); `WeightedMean.Add(points, numerator, denominator)`. `EnemySelfDestructPosition.Estimate` returns null when a group is present (no per-cell world), as the plan said. |
| T15 | `.Verification` compares the groups (unit, count, weights, standing, origin, cell sequence). |

`LandingTotal` no longer carries a first-placement flag; the TL-a "uncertain landing" placeholder is gone.

#### 8.2.2 Tests

- Seven new tests in `TornadoLandingForecastTests` (T14.1–T14.6 and the cache safety test from TL-a stays). Against the TL-a code, the five new-behavior tests failed as expected (threat mean, player-side-end strike flag, no next strike ×3 timings, pit exits, the 1129 check). The self-destruct test passes both ways; it pins today's behavior.
- **T5 changed (TP-15, to confirm).** The plan expected the TL-a decision test to keep passing as "Attack". With next-turn strike 0 for a thrown unit (TL5, Q-TL2 A), the original fixture (attack range 4) moves one cell off the sweep path and attacks after the move: follow-up 400 + next turn 200 = 500 against 400 − 88 = 312 for the in-place attack. That is a better plan, but in that fixture the old rule also escapes with a follow-up, so the test no longer separated old from new. The fixture now gives the actor orthogonal range 1 and move 1, so the in-place attack is the only strike this turn, and the check is "strikes this turn" (attack now, or a move off the path whose follow-up is positive). Old rule: in-place attack −3500 (hazard −4000) against an escape move +80, so it escapes; new rule: attacks.
- **1129 check (T14.6) relaxed.** With the new rule the sweep cells drop out of the move beam (the cheap score no longer counts their next-turn strike), so "a sweep candidate exists" was wrong. The test now checks that any sweep candidate has next turn 0 and that the decision is not a move onto the path. Against TL-a a sweep candidate had next turn 800.

#### 8.2.3 Decisions made during the work (to confirm)

- **TP-14 — incomplete distributions use the existing worst rule.** When the distribution is not exactly known — several branches before the throw, a cell-less (TP-9) throw, an arrival-rule landing, or a representative continuation without a single survivor — every component is still listed but the forecast is marked incomplete, so player risk takes the worst component (`PlayerRisk`'s rule for incomplete placements). Before, the TL-a placeholder had no components and gave 0.
- **TP-15** — the T5 change above.
- A throw with no landing cell (full board, rare) keeps the unit at its standing cell but still counts as "position affected" (next-turn strike 0).

#### 8.2.4 Full run

Core + CoreIntegration (Unity batch, editor closed): 8271 tests (TL-a's 8265 + 6 new TL-b tests), 8244 passed, 26 skipped, 1 failed. The failure is the same pre-existing one as T0 and TL-a — `DataBaseAssetTests.Chapter2TailBossDraftPreparesThroughTheDatabaseAdapterWithoutReplacingTheLiveStage` (`KeyNotFoundException: Stage data not found. StageKey: 2299.`), unrelated to this work. The FMOD catalog, FMOD cache and font assets that Unity rewrites were restored byte-for-byte after the run.

Not done yet (TL-c): the two corpus settings, the acceptance criteria (largest structural step ≤ 0.1 ms on TN8 and the atoms, allocations and decision time not above the T0 baseline) and the final record. Nothing is committed.

### 8.3 TL-c (24 November, user "Accept, start TL-c"; Claude, not committed)

TP-14 and TP-15 accepted by the same message. **Result: T17 and T19 pass; T18 fails on decision time, preparation frames and GC.** The fallbacks in design §5 do not cover the cause (§8.3.4), so the work stops here for a decision.

#### 8.3.1 T17 corpus behavior (same subset and harness as T0)

| Setting | Attacks | Moves | Ends | Idle / reachable |
| --- | --- | --- | --- | --- |
| default, T0 → TL-c | 319 → 316 | 654 → 643 | 96 → 93 | 136/518 → 130/505 |
| production, T0 → TL-c | 319 → 321 | 627 → 624 | 94 → 94 | 134/507 → 136/508 |

- **Other stages: identical.** All 56 non-tornado runs have the same decisions and the same work units, in both settings.
- **Tornado stages: 4 of 12 runs changed, the same four in both settings.** Each run is identical up to one first changed decision; later decisions follow from it.

| Run | First change (T0 → TL-c) | Main killed in round (production; default) |
| --- | --- | --- |
| 1124 Advance | decision 1: Demon at (3,5) moved away to (6,5) → **attacks in place** (the 1124 escape) | 4 → 3; 5 → 3 |
| 1123 HoldBack | decision 12: Gravekeeper (4,7) → (4,3) vs (4,9). The two settings swap: production now picks what default picked before, and the other way round | 2 → 3; 3 → 2 |
| 1124 HoldBack | decision 14: Demon_SoloAction (8,6) → (9,4) becomes → (6,5), onto the sweep path | 3 → 3; 3 → 3 |
| 1131 HoldBack | decision 5: Demon (9,6) → (9,4) becomes → (9,3), onto the sweep path, then attacks | 2 → 2; 2 → 2 |

- Players do not attack in the corpus, so a run ends when the main dies. "Round" above is that round.
- **Units thrown between sides** (proxy: a unit's next-side anchor differs from where it ended): production 3 → 6, default 2 → 5. The new ones are attacks on the sweep path (1124 Advance, 1123 HoldBack, 1131 HoldBack) and moves onto it (1124 HoldBack, 1131 HoldBack cannon cart). Both are what TL3–TL5 allow: a safe random landing is no longer scored as unbounded loss; the thrown unit loses its next-turn strike instead.
- Pre-measurement bounds (design §1.2) counted changed choices on the same states; the corpus can only show trace divergence. Four diverging runs out of twelve sits between *half* (0–1 changes) and *stay* (15–20).

#### 8.3.2 T19 full regression

- Full Core + CoreIntegration on the final TL-b code: §8.2.4 (8271 tests, the one pre-existing failure). No code changed after it apart from §8.3.3's harness columns.
- Corpus with `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`: 3/3 passed.
  - `EveryEnemyKindAttacksWhenItCan`: Chapter 2 numbers unchanged from design A (DemonAxe 68/82, DemonGauntlet 19/24, DemonCannon 12/8, DemonScythe 4/21).
  - `CacheOnOffIdenticalTracesOnProductionStages`: 1239 decisions, identical traces; forecast hits 741, threat hits 30.
  - `MeasureProductionStages` (all scripts and loadouts, 306 runs): no errors.

#### 8.3.3 T18 acceptance

| Metric | T0 | TL-c | Criterion |
| --- | --- | --- | --- |
| Largest structural step, atoms, minimum over repeats (TN8; N8) | 0.0680; 0.0684 ms | 0.0970 ms (TN8, `UtilityCandidates`); `UtilityLanding` max 0.020 ms | ≤ 0.1 ms: **pass, barely** |
| Tornado-stage decision latency, production, minimum of 3 runs | mean 13.69, max 83.89 ms | mean 24.61, max 114.80 ms | not above T0: **fail** |
| Same, only the 8 unchanged runs (identical decisions) | mean 15.35 ms | mean 30.39 ms | **fail** (×2.0) |
| Non-tornado stages (noise check, one run) | 14.00 ms | 15.03 ms | — |
| Prepared service TN8: frames per decision | 6.88 | 9.62 | not above T0: **fail** |
| Prepared service TN8: GC collections per 100 decisions | 0.83 | 1.67 | not above T0: **fail** |
| Allocated bytes per decision | not available in this runtime | — | — |
| `UnpreparedLandings` (corpus, new columns) | — | 0 in all 174 tornado-stage decisions; base passes 1 per decision | **pass** |

The corpus per-decision largest step (with GC noise, partition 1) on tornado stages moved from median 0.19 / p95 0.45 ms to 0.60 / 1.27 ms.

Harness change kept: `corpus-decisions.tsv` gains `unpreparedLandings` and `landingBasePasses` (test code, last two columns, earlier columns unchanged).

#### 8.3.4 Cause (temporary timing probe, removed afterwards; files restored byte-for-byte)

On the 1129 HoldBack run (32 decisions, 1262 ms):

- Landing outcomes computed: 11,023 (9,151 ordinary cells at about 0.05 ms, 1,872 quicksand-pit cells at about 0.24 ms), about 934 ms in total.
- Outcomes read by an evaluation: 487 distinct (80 on pits).
- Of the 11,023, 8,018 are computed directly by `PrepareUnitSteps` (half of them for the "world unresolved" variant). The other 3,005 are continuations that meet a later throw.

So the preparation (TP-2) computes about 16 times more than the evaluations read. Every acting unit near a sweep cell gets both variants, every throw order and every risk cell prepared, every decision. The design estimated "0–8 cells per unit, at most three orders", but did not count the two variants, the nested continuations, or that most of it is never read.

The design §5 fallbacks do not fit:
1. **Finer steps** shrink the largest step, not the total. The total is the failing number.
2. **No pit expansion** changes behavior, and only removes the pit share (about 35% on 1129, none on 1123, 1124 or 1142). The 16× waste stays.

Options for the user:

| Option | Behavior | Expected effect |
| --- | --- | --- |
| **A. Prepare on demand** (recommended). Drop the per-unit eager preparation; keep the per-decision base set. Before an evaluation that can meet a throw (the existing gate), a probe runs it against the memo. If an outcome is missing, one step computes that one outcome, then the probe runs again. Readers still never compute (TL8). | Identical decisions (same values, computed fewer times) | Landing work on 1129 HoldBack: ~670 outcomes instead of 11,023 (est. 934 ms → ~60 ms for 32 decisions). Decision time back near T0. Largest step unchanged (one outcome; a pit outcome is ~0.24 ms on real stages). |
| B. Trim the eager preparation: prepare the unresolved variant only for units that will be evaluated with it, and no nested continuations | Identical decisions | About half the waste removed; still well above T0 |
| C. Design fallback 2 (no pit expansion) | Pit landings become incomplete and are scored at their worst | Only the pit share; does not meet the criterion alone |

#### 8.3.5 Fix A: prepare on demand (TP-16; user, 24 November, "A: prepare on demand")

**TP-16 (replaces TP-2's per-unit preparation).** Landing outcomes are computed only when an evaluation reads them.
- The session still prepares the base set once per decision (`PrepareBaseSteps`). `PrepareTerminalSteps`, `PrepareUnitSteps`, `HasOutcome`, `NearRelocation` and the preparation-only `TerminalCutoffs` overload are removed.
- `HazardLandingMemo.ProbeSteps(landings, evaluate)` runs one evaluation block against the memo. On a missing outcome, `StageHazardForecast.Outcome` hands back how to compute it (`Miss`) and the run stops. The probe then computes that one outcome in its own step and runs the block again. An outcome that itself misses a nested one computes the nested one first. A block that finds everything runs once, with no extra step.
- The block must keep its results in locals only, so a stopped run leaves no trace. The relocation memo is written only at the end of a complete `Relocate`, and `_holdExposure` only after `Evaluate` returns.
- Wrapped blocks (every forecast `Evaluate` in a decision):
  - session: Hold arrival + Hold position facts; per option, position facts + lethality;
  - candidates: taunt-route lethality, Hold exposure, each beam cell, the two safe-route checks.
- The beam cell runs per reachable cell. It uses one cached delegate and field arguments, and skips the probe when the forecast has no relocation, so stages without a tornado allocate nothing new.
- `Unprepared` keeps its meaning: a computation by an evaluation outside a probe. It stays 0 in the corpus and in the decision test.

**Tests.** `ProjectL.Tests.Core` focused (same filter as TL-b): 1319 tests, 0 failed, 12 skipped.
- Rewritten (mine, TL-a): `PreparedAndUnpreparedGiveTheSameExposure` → `ProbedAndInlineGiveTheSameExposure`; `HoldAttacksAndLethalityShareOneLandingPass` and `SecondEndpointCostsOnlyAnAdjustment` probe instead of preparing. The second-endpoint bound is now ≤ 2 new outcomes: the first endpoint's standing cell becomes a landing cell, plus the representative.
- New: `ProbeLeavesNoTraceWhenItStopsEarly`.
- `ActorOnSweepPathStillAttacksWhenItsActionIsEstimated` now also asserts `UnpreparedLandings == 0` for a real session.
- Full Core + CoreIntegration: 8272 tests, 8245 passed, 26 skipped, 1 failed (the pre-existing 2299 case).

**Behavior: identical to TL-b.** All 68 corpus runs in both settings have the same decisions. §8.3.1 stands.

**Regression:** 3/3 (`EveryEnemyKindAttacksWhenItCan` same numbers, `CacheOnOffIdenticalTracesOnProductionStages` identical traces, `MeasureProductionStages` 306 runs without errors).

**T18 again**

| Metric | T0 | TL-b (eager) | On demand | Criterion |
| --- | --- | --- | --- | --- |
| Largest structural step, atoms (TN8; N8) | 0.068 ms | 0.097 ms | 0.081 ms | ≤ 0.1 ms: pass |
| Tornado-stage latency, production, min of 3: mean / max | 13.69 / 83.89 ms | 24.61 / 114.80 ms | 15.84 / 98.07 ms | not above T0: **fail, by +16% / +17%** |
| Same, the 8 unchanged runs only | 15.35 ms | 30.39 ms | 17.93 ms | **+17%** |
| Corpus per-decision largest step on tornado stages (median / p95) | 0.189 / 0.447 ms | 0.601 / 1.265 ms | 0.191 / 0.445 ms | back to T0 |
| Prepared service TN8: frames per decision | 6.88 | 9.62 | 8.68 | **above T0** |
| Prepared service TN8: GC collections per 100 decisions | 0.83 (1 in 120) | 1.67 (2) | 1.67 (2) | one collection more; at noise level |
| `UnpreparedLandings` | — | 0 | 0 | pass |

**Where the remaining time goes** (temporary probe, removed; 1129 HoldBack, 32 decisions, one run 600 ms):
- complete block runs: 782, 46.5 ms. This is the evaluation itself, including assembling the landing distribution.
- stopped block runs: 467, 37.5 ms. This is the waste of re-running a block after each miss.
- outcome computations: 516, 43.0 ms. These are needed.
- stopped nested computations: 49, 1.3 ms.

Over the eight unchanged runs the gap to T0 is about 258 ms. Stopped runs are about 69 ms of it and needed computations about 67 ms. The rest, about 120 ms, is the heavier evaluation itself: assembling the distribution, the group threat histograms and player risk. That part is the price of evaluating the landing set instead of a constant.

**Options for the user**

| Option | Effect (estimate) |
| --- | --- |
| **Accept as is** | Tornado stages think about 2 ms (about 2 frames at 1 ms per frame) longer per decision than T0. Other stages are unchanged. |
| **Batch the misses of one throw.** Before assembling a throw, `Relocate` would report all missing outcomes of that throw at once instead of stopping at the first. | Fewer stopped runs: of the ~69 ms waste, most could go. The gap would be about +12% instead of +17%. Same decisions. |

#### 8.3.6 Batched misses (user, 25 November, "Batch the misses")

**Change.** Before assembling a throw, `Relocate` lists every landing outcome it will read and reports all missing ones at once with `HazardLandingMemo.Miss(list)`. Before, the run stopped at the first missing cell, so a block was re-run once per missing cell.
- The cells read per throw are now one list, `RiskLandings` (board order). The pre-check and the summing loop use the same list and the same three flags: `stays` (no landing cell, or unpublished direction), `safe` and `groupsSafe` (the representative cell stands for the rest).
- The per-branch `excluded` list stays a separate copy, because `AddGroup` sorts it in place.
- `Outcome`'s own miss report remains as a safety net for anything not on the list. The probe stack takes a list (cap 4096).

**Tests.** Focused Core 1319, 0 failed. Full Core + CoreIntegration 8272, 8245 passed, 26 skipped, 1 failed (pre-existing 2299).
- One run of the batch hit a compile error. Another session was mid-edit on `FieldRailwayPresenter` / `CombatSceneDisplayFactory`, not this work. The three affected runs were repeated after their fix at 00:02.

**Behavior: identical** to TL-b and fix A (all 68 corpus runs, both settings). **Regression** 3/3, same numbers.

| Metric | T0 | TL-b (eager) | Fix A | Fix A + batched | Criterion |
| --- | --- | --- | --- | --- | --- |
| Tornado-stage latency, production, min of 3: mean / max | 13.69 / 83.89 ms | 24.61 / 114.80 | 15.84 / 98.07 | **15.34 / 88.83** (+12% / +6%) | not above T0: **fail, narrowly** |
| Same, unchanged runs only | 15.35 ms | 30.39 | 17.93 | **17.27** (+12.5%) | — |
| Corpus largest step on tornado stages (median / p95) | 0.189 / 0.447 ms | 0.601 / 1.265 | 0.191 / 0.445 | 0.189 / 0.449 | back to T0 |
| Largest structural step, atoms | 0.068 ms | 0.097 | 0.081 | 0.0895 | ≤ 0.1 ms: pass |
| Prepared service TN8: frames per decision | 6.88 | 9.62 | 8.68 | **7.77** (+13%) | above T0 |
| Prepared service TN8: GC collections (of 120 decisions) | 1 | 2 | 2 | 2 | one more |

**What is left.** About 1.6 ms per decision on the six tornado stages, about 1–2 frames at the 1 ms per-frame budget. No stage without a tornado changes.

From §8.3.5, roughly half of the gap is the evaluation itself being heavier: assembling the landing distribution, group threat histograms and player risk. Most of the rest is outcomes that are actually needed. Closing it fully would need work across decisions, such as keeping outcomes from one decision for the next in the same side. Units move between decisions, so the memo keys would have to stop depending on object identity. That is a larger change with its own correctness risk.

#### 8.3.7 Accepted; records (T20)

The user accepted the +12% (25 November, "Accept, finish TL-c").
- Design: header, §5 result and §9 measured effect.
- This plan: header and this record.
- CLAUDE.md status line.
- Session note in the shared notes folder: `2026-11-25-enemy-ai-tornado-landing-forecast.md`, a pointer to this plan.

**Commit split (made by the user).** Leave out the other sessions' files in the same working tree:
- the railway Core and View work: `RailwayGimmickRule.cs`, `RailwayGimmickSpec.cs`, `FieldRailwayPresenter.cs`, `RailwayVisualDataSO.cs`, `RailwayVisual_Default.asset`, `CombatSceneDisplayFactory.cs`;
- the other View and Buffer files, `CombatLavaEruptionHoverFact.cs`, the data-boundary handoff;
- Unity's FMOD catalog, FMOD cache and font assets.

`CLAUDE.md` mixes lines from several sessions; stage only this work's line if needed.

1. **Rename (T1), mechanical:** the `QuicksandForecast` → `FirstPlacementForecast` and `Quicksand` → `FirstPlacement` hunks in `TurnEndTerrainForecast.cs` and its readers. These hunks are mixed with later changes in the same files. If splitting them out is not worth it, fold this into commit 2.
2. **Core and tests:**
   - Core, under `Application/Combat/`:
     - `TornadoCalculator.cs`, `TurnEndTerrainOccupancy.cs`, `TurnEndTerrainForecast.cs`
     - `StageGimmicks/HazardImpact.cs`, `TornadoGimmickRule.cs`, `StageHazardForecast.cs`, `StageHazardForecast.Verification.cs`
     - new `StageGimmicks/StageHazardForecast.Landing.cs` and `StageGimmicks/HazardLandingMemo.cs`, each with its `.meta`
     - `EnemyAi/EnemyDecisionContext.cs`, `EnemyDecisionDiagnostics.cs`, `EnemyDecisionSession.cs`, `EnemyActionCandidates.cs`, `EnemyThreatField.cs`, `EnemyUtilityScorer.cs`, `EnemySelfDestructPosition.cs`
   - Tests, under `Assets/Tests/EditMode/`:
     - new `TornadoLandingForecastTests.cs` with its `.meta`
     - `EnemyCombinedHazardAssessmentTests.cs`, `EnemyFollowupEstimateTests.cs`, `EnemyForecastBindDecisionTests.cs`, `TurnEndTerrainForecastTests.cs`, `EnemyDecisionSideCacheTests.cs`, `EnemyHazardForecastTests.cs`, `EnemyUtilityDecisionTests.cs`
     - harness: `CoreIntegration/EnemyStageBehaviorCorpus.cs`, `CoreIntegration/EnemyAdvancePreparationMeasurements.cs`, `CoreIntegration/EnemyAiPreparationTestData.cs`
   - `docs/superpowers/reports/2026-11-17-hazard-forecast-d2-evidence/forecast-baseline.txt`: the nine updated lines go with the code that changes them.
3. **Docs:** the design, this plan, and this work's `CLAUDE.md` line.
