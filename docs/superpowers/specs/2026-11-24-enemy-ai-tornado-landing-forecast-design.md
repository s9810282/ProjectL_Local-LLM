# Enemy AI: score a tornado throw by its landing set (design B, tornado only)

**24 November 2026 · Core design · decided (Q-TL1–Q-TL4 all A, user "권장안대로 계획") · implemented and measured (TL-a–TL-c, plan §8); +12% thinking time on tornado stages accepted by the user (25 November) · not committed · task plan: [2026-11-24-enemy-ai-tornado-landing-forecast-plan.md](../plans/2026-11-24-enemy-ai-tornado-landing-forecast-plan.md)**

**Problem.** When the hazard forecast sees that a tornado will throw a unit, it treats the unit's position as unbounded and charges its whole current health as possible loss: −4000 points at full health. A tornado throw deals no damage. The runtime lands the unit on a uniformly random free cell of the board. The penalty is 8–20 times the score of being killed by the player (death trade 200 in production, 500 at defaults). The position-dependent score terms are also computed at the endpoint, where the unit will no longer stand.

**Decision proposed.** Model the throw as what the runtime does: a relocation to a known landing set with equal probabilities. Losses after the throw are evaluated per landing cell. The score charges the expected landing loss. The unit's first placement for the player turn becomes that distribution, the same way quicksand exits already work. The landing work is computed once per decision and in small steps, so tornado stages decide no slower than today and no step grows (TL8, §5). Lava eruption and lava chain keep today's behavior (§8).

Follow-up to [design A](2026-11-24-enemy-ai-action-placement-uncertainty-design.md) §8 ("B: real displacement"). The user restricted B to the tornado after the pre-measurement (§1).

## 1. Evidence (pre-measurement, 24 November)

Code with design A applied (committed as `412be96f4`; the Core files measured were identical to that commit). Corpus harness `EnemyStageBehaviorCorpus`: 20 Chapter 1 and 14 Chapter 2 stages × {Advance, HoldBack} × no loadout, five rounds. Settings: defaults (50/50/50, partition 0) and production (20/20/200, partition 1). The baselines match design A §1.2. Temporary diagnostics in `StageHazardForecast` recorded, for every Hold and final candidate evaluation, why the possible loss was inflated. Corpus players never attack, so these runs say nothing about difficulty. All temporary code was removed. Full notes: session notes `2026-11-24-enemy-ai-b-plan-premeasure.md`.

### 1.1 Frequency

| | Evaluations | Inflated by a real displacement | Source | Decisions with any inflated evaluation |
| --- | --- | --- | --- | --- |
| Chapter 2, defaults | 3,302 | 13 | lava eruption, lava chain | 10 / 445 |
| Chapter 2, production | 3,303 | 7 | same | 5 / 443 |
| Chapter 1, defaults | 4,521 | 50 | **tornado only** (1123, 1124, 1129, 1130, 1131) | 27 / 624 |
| Chapter 1, production | 4,275 | 57 | tornado only | 25 / 597 |

- An inflated evaluation loses on average 3,300–4,000 points in Chapter 1.
- Enemy-end pushes (stage 1 boss sound wave and roar) were never hit, boss stage 2135 included. A quicksand transport was never the only source. The quicksand flag appeared only on tornado-and-pit stages (1129, 1130).
- Beam-pruned moves are not in these counts.

### 1.2 Effect on choices (same input, counterfactual)

Each production decision was re-decided on the same input under two temporary rules:
- **half:** possible loss := known + (possible − known) / 2 when inflated;
- **stay:** ignore the displacement; the unit stays on its endpoint. This is an upper bound for B.

| | half | stay |
| --- | --- | --- |
| Chapter 2, defaults / production | 0 / 1 | 1 / 1 |
| Chapter 1, defaults / production | 0 / 1 | 20 / 15 (mostly a different move; 2–3 Move→Attack, 2 End→Move, 2 Attack→Move) |

- **half does nothing.** −2000 still dominates an attack worth 400–800. The magnitude has to drop, not only shrink by half.
- End to end, stay changes Chapter 1 tornado stages. Attacks fell 184 → 171. Main kills came earlier: 1124 Advance ended in round 2 instead of 5. Published actions that end in a tornado throw went 1 → 16 (defaults) and 4 → 21 (production). Chapter 2 did not change.

### 1.3 Cases

| Case | Today | Without the inflation |
| --- | --- | --- |
| 1124 round 1, undead miner on the next sweep path | Hold, three in-place attacks and most moves all −4000. The only off-path move (total 140) wins. | In-place attack +800 wins (950). |
| 1129 round 1, cannon cart, production | Attacks (4880). | *stay* walks into the sweep path for next-turn strike 5500. |

The second case shows why removing the penalty alone is wrong. Next-turn strike is computed at a cell the unit will be thrown from. Design B fixes both terms.

## 2. Current structure

| Step | Code | Effect |
| --- | --- | --- |
| Forecast facts | `TornadoGimmickRule.EnumerateForecast`: current footprint at the current boundary (entry contact), published sweep cells at the next scheduled boundary, unpublished future cycles without cells | Each cell fact has `TornadoThrowGaps` and `ThrowImpact` |
| Impact | `ThrowImpact.Evaluate` → `HazardImpactOutcome.Displacement` (no health loss, `Displaces = true`) | — |
| Entry contact on a route | `StageHazardForecast.Evaluate` path loop folds the fact gaps (`UnknownPosition`) into `entryGaps` | `uncertainPosition` in `EvaluateFixed` |
| Sweep contact | `EvaluateFixed`: `outcome.Displaces` sets `uncertainPosition` and `unboundedPositionLoss` | `possible = health` |
| After the throw | `uncertainPosition` lets every `_unknown` fact apply. In `AssessTerrain`, `placementUnknown` adds the worst vent of the whole board and makes an off-pit unit quicksand position-uncertain. | Worst values of the whole board |
| Score | `PositionFacts` / `EnemyActionCandidates.CheapScore`: hazard = −4 × `PossibleHpLoss` ‰. Player risk and next-turn strike at the endpoint. | −4000 at full health; position terms at a cell the unit leaves |
| Runtime | `TornadoCalculator.ThrowSteps`: `LandingSteps` lists every cell where `MovementRouteValidator.CanOccupy` holds, minus the unit's anchor and gimmick reservations, then `ChooseRandom`. After landing: cliff fall check (no cliff is occupiable), weak ground entry, arrival rules (mines, badges, flags), forced arrival, deaths. Single-cell units only (`NotSupportedException` otherwise). | Uniform landing over free cells |

## 3. Decisions

**TL1 — One landing rule.** The runtime landing candidate rule (`TornadoCalculator.LandingSteps`, already exposed to tests as `GroupedLandingCandidates`) becomes the only source. The forecast calls it on the projected world, with the evaluated unit at its endpoint. It does not copy `CanOccupy`.

**TL2 — A throw is a relocation with a landing distribution.**
- Add a third impact kind next to `Displacement`: **relocation over a landing set**. `ThrowImpact` returns it. Each landing cell has probability 1/|L|.
- `Displacement` (unbounded) stays for lava eruption and lava chain.
- Approximations, all explicit:
  - other units stand where the projected world has them;
  - gimmick reservations made during the boundary are not known;
  - a multi-cell unit keeps today's unbounded rule, since the runtime does not throw multi-cell units.

**TL3 — Losses after the landing come from the same evaluation.**
- `EvaluateFixed` continues from the throw's position in the fact order, once per landing cell, with the unit translated there. One continuation function serves both the normal path and each landing. No second copy of the hazard rules.
- It covers:
  - facts after the throw at that cell, within the existing horizon (next two side ends);
  - the first boundary's vent and quicksand at that cell, only if the throw happens before them;
  - weak ground that collapses on the next entry: lethal;
  - arrival-rule tiles (mines, badges, flags): bounded at current health and flagged `UnsupportedEffect`. Today's forecast does not evaluate arrival rules either.
- A second throw inside the horizon adds no loss and makes the placement incomplete.
- Only landing cells in the risk set (TL8) are evaluated. All others form one zero-loss group with their count. The continuation uses `EvaluateFixed`'s existing endpoint parameter, so no translated unit copy is made per landing cell.

**TL4 — Three loss numbers.**

| Number | Meaning | Readers |
| --- | --- | --- |
| `KnownHpLoss` | min over all outcomes (unchanged meaning) | certain-lethal filter (`IsCertainLethal`): a throw is certainly lethal only if every landing is |
| `PossibleHpLoss` | max over all outcomes. Unchanged meaning, now bounded: whole health only when some landing is lethal | `LethalRank`, `HazardRank`, beam escape reservation, cache verification |
| **`ScoredHpLoss` (new)** | worst over the branches before the throw, expected over the landing set after it (exact fraction, converted to ‰ once, rounded down). Equals `PossibleHpLoss` when no relocation occurred | `PositionFacts`, `CheapScore` |

Only the tornado changes the score. Vent rolls, rockfall and every other random outcome keep the worst-branch rule.

**TL5 — Position terms follow the landing distribution.**

| Term | Throw before the player turn (entry, or the enemy side end) | Throw at the player side end |
| --- | --- | --- |
| Player risk | Weighted mean over the landing placements. Existing path: `EnemyThreatField.PlacementThreats`, `EnemyUtilityScorer.PlayerRisk`. | At the endpoint (the throw comes after the player turn) |
| Next-turn strike | 0, the quicksand precedent (`AllowsNextStrikeEstimate`) | 0 |
| Attack, followup, engagement progress | Unchanged: they happen before the boundary or describe the action itself | Unchanged |

Expected next-turn strike over the landing cells is a later option for quicksand and tornado together (Q-TL2).

**TL6 — One first-placement contract.**
- Today `QuicksandForecast` already means "where the unit stands at the player's first opportunity, with probabilities". The design generalizes it, not adding a second type next to it.
- Rename to `FirstPlacementForecast`. `HazardExposure.Quicksand` becomes `HazardExposure.FirstPlacement`.
- A tornado landing is held as **one uniform cell set**: a reusable cell mask and its count, not one placement object per cell. The player-risk mean iterates the mask. Explicit placements exist only for pit expansions and for quicksand as today.
- A landing on a pit expands into that pit's quicksand exits, weighted. The quicksand computation is unchanged.

**TL7 — Every unit `EvaluateFixed` evaluates uses the rule.** This includes the terminal units (main, objective target) in `ConsiderTerminal`. A main on a sweep path is a "possible stage end" only if some landing is lethal for it.

**TL8 — Landing work is prepared once, in small steps, before anything reads it.** Goal: no frame hitch, and an enemy side on a tornado stage must not take longer to decide than it does today (§5).
- **Cheap gate.** `StageHazardForecast.MayRelocate(unit, path, endpoint)` checks the existing cell indexes (`_cells`, `_entries`) for a published tornado contact under the endpoint or on the path. When false, which covers every evaluation on stages without a tornado, nothing new runs.
- **Per forecast, once.** The forecast builder builds a risk-cell list: cells with later facts, vents, pits, arrival rules, collapse cells. The forecast is already reused by the side cache.
- **Per decision, once** (plan TP-1). A `HazardLandingMemo` owned by `EnemyDecisionContext`, which is built per decision, stores the shared work:
  - the base set B: one pass of the runtime's own landing iterator core, `TornadoCalculator.OccupiableCellSteps`, on the decision input with nothing excluded. It yields one cell per step. The free cells with every unit in place are shared by all units. There is no separate static mask and no copy of `CanOccupy`.
  - each risk cell's continuation outcome, keyed by (unit state at the throw, throw order, projected world, cell), one step per risk cell. A pit landing's continuation already contains that pit's quicksand exits.
- **Per endpoint, constant cost.** Unit `u` thrown while standing on `e` lands in B − {e} ∪ {origin}. The origin counts only if `MovementRouteValidator.CanOccupy` allows it with `u` excluded. A new endpoint of the same unit therefore costs a count adjustment, not a new pass. This is what keeps the beam cheap: every beam destination on a sweep path, Hold, every in-place attack and the lethality check reuse the same entries.
- **Threat histogram on first use** (plan TP-3). Player risk over the landing set (TL5) is a histogram of per-cell threat. It is built the first time a unit needs it (at most 169 lookups, about 10 µs) and memoized per unit per decision, with the same endpoint and origin adjustment.
- **Changed in TL-c (plan TP-16, user "A: prepare on demand").** The per-actor preparation below computed about 16 times more outcomes than the evaluations read, and tornado decisions took twice as long. Now only the base set is prepared up front. Every forecast evaluation in a decision runs inside `HazardLandingMemo.ProbeSteps`: a missing outcome stops the run, is computed in its own step, and the run repeats. Readers still never compute, and `UnpreparedLandings` stays 0. The two bullets below describe the replaced version. Measurements are in plan §8.3.5; a throw reports all its missing outcomes at once (§8.3.6).
- **Two preparation points** (plan TP-2):
  - the base set, and the terminal units' outcomes, once per decision in `EnemyDecisionSession.SelectUtility` before the actor loop, only when the forecast has a relocating fact;
  - the risk-cell outcomes per actor, in a new phase `UtilityLanding` at the start of `EnemyActionCandidates`, before its first `Evaluate`.
- **Readers read the memo.** `Evaluate` reads the prepared keys: the unit's current state on the estimated world. Any other key still computes synchronously, so the result stays correct, and increments a new `EnemyDecisionDiagnostics.UnpreparedLandings`. Other keys mean a precise projected world, or damage taken before the throw. `UnpreparedLandings` must be 0 for the prepared keys; the other cases are reported. The hard criterion is step size (§5).

## 4. API and caller changes

| Change | Callers |
| --- | --- |
| `HazardImpactOutcome`: new relocation kind with a landing provider; `ThrowImpact` returns it | `TornadoGimmickRule` |
| `TornadoCalculator` landing rule shared (TL1) | runtime `ThrowSteps`, forecast; tests using `GroupedLandingCandidates` keep working |
| `StageHazardForecast.EvaluateFixed` split into a continuation (TL3); static landing mask and risk-cell set in the forecast, in a new partial file `StageHazardForecast.Landing.cs` so the 772-line main file does not grow | `Evaluate`, `ConsiderTerminal` |
| `HazardExposure`: `ScoredHpLoss`; `Quicksand` → `FirstPlacement` | `EnemyDecisionSession.PositionFacts`, `EnemyActionCandidates.CheapScore`, `StageHazardForecast.Verification`, `EnemyThreatField.AtFirstPlacement`. `EnemySelfDestructPosition` reads placements through `PlacementThreats`; a landing group has no per-cell world, so it keeps today's "unknown → 0" |
| `QuicksandForecast` → `FirstPlacementForecast` (TL6) | `TurnEndTerrainForecast`, `StageHazardForecast` (+ `.Verification`), `EnemyThreatField`, `EnemyUtilityScorer`, `EnemyDecisionSideCacheTests` (5 Core files + 1 test, about 24 references) |
| TL8: `StageHazardForecast.MayRelocate`, `PrepareBaseSteps`, `PrepareUnitSteps`; risk-cell list built in the forecast builder; `TornadoCalculator.OccupiableCellSteps` split out of `LandingSteps` | `EnemyDecisionSession.SelectUtility`, `EnemyActionCandidates` (`UtilityLanding`; the beam passes its first tornado contact as a one-cell path, plan TP-4) |
| TL8: `LandingMemo` (new, per decision) owned by `EnemyDecisionContext`; `Evaluate` gains a memo argument | Every `Evaluate` caller listed above, `ConsiderTerminal` |
| TL8: `EnemyDecisionDiagnostics.UnpreparedLandings` | Corpus harness, new tests |

There are no Buffer, View, DB or public contract changes. The runtime tornado resolution does not change, apart from calling the shared landing function.

## 5. Performance and thinking time

**How enemy decisions use frames today.**
- `CombatAdvanceService.Prepare` spends at most 1 ms per frame on the decision session (`BudgetSpent`). It runs small session steps until the budget is used, and the rest continues next frame.
- A longer decision therefore does not drop frames by itself. It adds frames in which the enemy is still thinking: mean decision 13.5 ms on Chapter 1 after design A, which is about 14 frames.
- The 10 November investigation (enemy AI foundation plan, "Long preparation updates investigation") found:
  - no structural step longer than 0.06 ms;
  - every update over 4 ms was a GC pause.

So design B has three risks, and TL8 answers each:

| Risk | Without TL8 | With TL8 |
| --- | --- | --- |
| One step grows (frame hitch) | Up to 169 landing cells, risk-cell continuations and pit exits inside one `Evaluate`, twice per step (score and lethality) | Landing work runs in its own steps (one landing cell or one risk cell per step). Readers only look up the memo. The threat histogram (≤ 169 lookups, about 10 µs) is the one piece computed on first use. |
| More allocation (GC pauses) | One placement object or unit copy per landing cell, per evaluation | One base set per decision, a count and a histogram. No unit copies (TL3). Explicit placements only for pit exits. |
| Longer thinking | The same landing set recomputed for Hold, each in-place attack, the lethality check and every beam destination | One base set per decision shared by all units; risk outcomes once per unit; a new endpoint is a count adjustment (TL8). |

**Where the new work happens, and what it replaces.**
- Only on stages whose forecast has a relocating fact: the six Chapter 1 tornado stages (1123, 1124, 1129, 1130, 1131, 1142). Chapter 2 and every other stage run nothing new, apart from the gate lookup.
- Per decision on a tornado stage:
  - one base set pass (≤ 169 cells, shared by all units);
  - per unit that is not forced-movement immune: one continuation per risk cell and throw order (typically 0–8 cells, at most three orders);
  - per unit that needs player risk over the landing set: one threat histogram.
- It replaces today's thrown-evaluation work: every `_unknown` fact as a conditional branch, the whole-board vent loop on fumarole maps, and the off-pit quicksand forecast. That work currently runs per evaluation and is not shared.
- Behavior should also cut work, as design A did (54 → 13.6 ms in Chapter 2): enemies that act instead of holding are not re-evaluated in later decisions of the same side.

**Cache.** The risk-cell list reads only state that the forecast read set already covers: environment, gimmicks. The plan verifies this and reruns `CacheOnOffIdenticalTracesOnProductionStages`. The memo lives only for one decision, and the base set comes from the decision input, not from the cached forecast's input. So the memo needs no read set.

**Acceptance criteria (measured in TL-c).** Compare against the current code (`412be96f4`) on the six tornado stages, with both settings:

| Metric | Harness | Criterion |
| --- | --- | --- |
| Largest structural step (minimum over repeats) | `EnemyAdvancePreparationMeasurements` with a tornado stage fixture added (today it has N5, N6, N8, G16), or a temporary atom probe like the 10 November one | ≤ 0.1 ms |
| Allocated bytes per decision, gen-0 collections | the same harness; corpus with cost measurement | not above the current code |
| Decision latency (mean, max), preparation frames per decision, complete side time | corpus `MeasureProductionStages` subset as in §1, plus the harness | not above the current code. **Result:** +12% mean, +6% max, +13% frames; accepted by the user (§9) |
| Other stages | corpus | identical decisions and work units |
| `UnpreparedLandings` | corpus, new tests | 0 for the prepared keys; other keys reported (plan TP-2) |

If a criterion fails, fall back in this order, and record which one was used:
1. finer steps;
2. no pit expansion: pit landings become an incomplete placement and are scored at their worst;
3. ask the user before anything that changes behavior beyond this design.

## 6. Tests (`ProjectL.Tests.Core`, `ProjectL.Tests.CoreIntegration`)

**Change.** These encode "a throw costs the whole health"; all are the user's tests:
- `EnemyCombinedHazardAssessmentTests.RandomLandingIsNotKnownSafe`
- `TornadoBeforeRailMakesRailContactUncertain`
- `TwoHazardsCannotOvercountLife` (recheck: a 100% rockfall landing keeps whole health as possible)
- `HazardForecastCharacterizationTests` T05–T07 golden lines
- any other test that pins `PossibleHpLoss == CurrentHealth` for a tornado contact. The plan greps them.

**New:**
1. Safe board, sweep path → `Known 0, Possible 0, Scored 0`. The first placement covers exactly the runtime landing set.
2. One warned rockfall cell in the landing set → `Possible` = rock loss, `Scored` = rock loss × 1/|L| (rounded down in ‰).
3. Throw at the enemy side end → player risk is the weighted mean, next-turn strike 0. Throw at the player side end → player risk at the endpoint, next-turn strike 0.
4. A pit inside the landing set expands to its exits.
5. Entry contact on a route uses the same distribution.
6. Decision level: defaults, an enemy on a sweep path next to a player → Attack, not the escape move (case 1124 in §1.3).
7. Lava eruption and lava chain still give whole health as possible (unchanged).
8. TL8 sharing: Hold, two in-place attacks and the lethality check on the same sweep cell compute the base landing set and each risk-cell outcome once (memo counters). A second beam endpoint of the same unit costs only the count and sum adjustment.
9. TL8 equality: a prepared and an unprepared evaluation give the same exposure. The unprepared one raises `UnpreparedLandings`.
10. TL8 gate: on a board without a tornado, `MayRelocate` is false for every evaluation and the memo stays empty.

**Regression:** full Core and CoreIntegration. With `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`, run the corpus: `EveryEnemyKindAttacksWhenItCan`, `CacheOnOffIdenticalTracesOnProductionStages`, `MeasureProductionStages`.

## 7. Change impact

| Changed | Check together | Tests to rerun | No need to recheck |
| --- | --- | --- | --- |
| Throw outcome and continuation in `StageHazardForecast` | Tornado entry and sweep, terminal units on sweep paths, quicksand after landing | `EnemyCombinedHazardAssessmentTests`, `EnemyHazardForecastTests`, `HazardForecastCharacterizationTests`, `TurnEndTerrainForecastTests` | Lava eruption and lava chain (they keep `Displacement`), meteor, rockfall, railway, haboob, white flame |
| `ScoredHpLoss` in the two scorer callers | Hold and candidate scores, beam cheap score | `EnemyFollowupEstimateTests`, `EnemyForecastBindDecisionTests`, `EnemyUtilityDecisionTests` | Lethal filter and ranks (they keep `Known` and `Possible`) |
| First-placement rename | Quicksand forecast, threat placements, self-destruct position | `EnemyDecisionSideCacheTests`, `TurnEndTerrainForecastTests`, `EnemySelfDestructPositionTests` | Quicksand runtime (`QuicksandSettlement`, publication) |
| Shared landing rule | Runtime tornado throw | `TornadoGimmickResolutionTests`, `GimmickOccupancyTests`, `TailBossOccupancyTests`, `TornadoRuntimeIntegrationTests` | View (no contract change) |
| TL8 preparation steps and memo | Step order of `OptionSteps`, the Hold evaluation and the beam on tornado stages; the per-frame budget | `EnemyAdvancePreparationMeasurements` (acceptance, §5), `EnemyAiBaselineTests` (work units = expanded nodes + previews, unchanged by steps), corpus latency | Work units and decisions on stages without a tornado |
| Behavior | Chapter 1 tornado stages (1123, 1124, 1129, 1130, 1131, 1142) | Corpus | Chapter 2 (no tornado), Chapter 1 stages without a tornado |

## 8. Out of scope

- **Lava eruption launch and lava chain.** They stay unbounded. Each needs its own landing rule (eruption: radius 3; chain: drag along the chain). They were 7–13 evaluations and 0–1 choices in Chapter 2 (§1.1).
- **Route assessment coverage.** A route through a tornado still blocks precise assessment (`MovementEnvironmentCalculator.RouteAssessmentCoverageSteps`). The beam still ranks routes that touch the current footprint as riskier (`EntryRisk`).
- **Expected next-turn strike** for quicksand and tornado placements (Q-TL2 B).
- **Worst-branch scoring of other random outcomes** (vent rolls 10/20/30%). That is a separate scorer policy.

## 9. Expected effect and questions

**Measured effect (TL-c, 24–25 November; plan §8.3).** Corpus subset as in §1 (Advance and HoldBack, no loadout, 34 stages), both settings, against the code before this design (plan T0).
- **Stages without a tornado: unchanged.** All 56 runs have the same decisions and the same work units.
- **Tornado stages: 4 of 12 runs changed, the same four in both settings.**
  - 1124 Advance: the Demon on the sweep path attacks in place instead of fleeing (the §1.3 case). The main dies in round 3 instead of 4 (production) or 5 (default).
  - 1123 HoldBack: one Gravekeeper move flips between two cells. The two settings swap, and the main dies a round earlier or later.
  - 1124 HoldBack and 1131 HoldBack: one unit moves onto the sweep path. In 1131 it then attacks.
  - Units thrown between sides: production 3 → 6, default 2 → 5. The new ones are attacks on the sweep path and moves onto it. A safe random landing is no longer an unbounded loss; the thrown unit loses its next-turn strike instead.
- The change falls between *half* and *stay*, as expected.
- **Thinking time: about 12% longer on the six tornado stages.** Production mean 13.7 → 15.3 ms per decision (max 83.9 → 88.8 ms), about 1.6 ms or 1–2 frames at the 1 ms budget. Prepared-service frames per decision on the TN8 fixture: 6.88 → 7.77.
  - The step size is back at the old distribution (corpus median 0.19 ms, structural maximum 0.09 ms).
  - The first implementation prepared every actor's landing outcomes and doubled the thinking time (24.6 ms). TL8 now prepares only the base set; the outcomes are computed when an evaluation reads them (plan TP-16), and a throw reports all its missing outcomes at once.
  - The remaining cost is mostly the evaluation of the landing set itself. The user accepted it (25 November, "Accept, finish TL-c"), so the §5 criterion "not above the current code" is met only for step size.
- Chapter 2 is unchanged: `EveryEnemyKindAttacksWhenItCan` gives the same numbers as design A.

**Decided 24 November (user: "권장안대로 계획"): Q-TL1–Q-TL4 all A.**

| ID | Question | Recommendation |
| --- | --- | --- |
| Q-TL1 | How does the score charge the landing? | **A: expected over the landing set (TL4).** B: worst over the landing set. Bounded, but a single lethal or mined cell out of ~150 brings back whole health. |
| Q-TL2 | Next-turn strike for a thrown unit? | **A: 0, same as quicksand (TL5).** B: expected over the landing cells, for quicksand and tornado together, as a later step. |
| Q-TL3 | Placement contract? | **A: generalize `QuicksandForecast` into `FirstPlacementForecast` (TL6).** B: a separate tornado field, combined at each consumer. Two sources for one fact. |
| Q-TL4 | Terminal units (main, objective) on a sweep path? | **A: same rule (TL7).** B: keep today's unbounded rule for them. |

Proposed phases (for the task plan):
- TL-a: the `FirstPlacementForecast` rename first (plan TP-7), then the landing rule, relocation kind, continuation and three numbers, with tests first. The TL8 gate, memo and preparation steps belong here;
- TL-b: first-placement contract, player risk, next-turn strike;
- TL-c: corpus measurement on both settings and the §5 acceptance table (step size, allocation, thinking time), regression and records.
