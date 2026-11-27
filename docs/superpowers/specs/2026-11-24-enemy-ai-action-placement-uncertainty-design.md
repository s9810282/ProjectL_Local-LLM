# Enemy AI: separate the actor's own placement from the unprojected world (design A)

**24 November 2026 · Core design · implemented on 24 November (§10), not committed**

**Problem.** In Chapter 2, enemies that can attack almost never do (`EveryEnemyKindAttacksWhenItCan`: DemonAxe 98 able sides / 1 attack). Every Chapter 2 stage has 3–9 fumaroles. For each enemy action that is only estimated, the hazard forecast assumes the actor might end on **any fumarole on the map** and charges the worst roll (30% of max HP). Hold is never charged. Hold therefore wins.

**Decision proposed.** One flag currently carries two facts. Split it. The actor's own end cells are known after any action, except where real displacement is already reported. Only *other* units' post-action state stays unresolved. This document is the design. The task plan is a separate review stage.

## 1. Evidence

Investigation and measurements: 24 November, branch `feature/Cheon/Core/NewCombatSytem` (working tree with the Level Design v0.2 stages). The corpus harness `EnemyStageBehaviorCorpus` was run with a temporary implementation of this design behind an environment switch. The temporary code and the diagnostic test were removed afterwards. All numbers are corpus runs: 14 Chapter 2 stages or 20 Chapter 1 stages × {Advance, HoldBack} × no loadout, five rounds. Corpus players never attack, so these runs say nothing about difficulty.

### 1.1 Mechanism

| Step | Code | Effect |
| --- | --- | --- |
| 1 | `CombatCommandEffects.AssessmentCoverageSteps` scans the effect rules of every field unit. | The player main Akimbo holds Kill Chain (`KillChainAttackEffectRule.AssessmentGaps = ActualOnlyReaction`). Every enemy action assessment gets that gap. |
| 2 | `CombatActionAssessment` L233–238: precise preview requires no gap except hidden environment. Kill Chain also blocks move projection (`moveProjectionBlocked`). | No enemy attack or move is precise. No move is an "ordinary move endpoint". This is the same in Chapter 1. |
| 3 | `EnemyDecisionSession` L323: `uncertainAction = !precise && postActionWorld == null && !OrdinaryMoveEndpoint`. | Always true for enemy attacks and moves. |
| 4 | `StageHazardForecast` L362: `placementUnknown = uncertainPosition \|\| uncertainAction \|\| HasEnemyEndImpact`. L365/L371 pass it to `TurnEndTerrainForecast.Fumarole`. | L100: with `placementUnknown`, every vent on the board is considered. Possible loss = the worst roll. |
| 5 | `EnemyUtilityScorer` L156/L172: hazard term = −4 × possible loss (‰). | DemonAxe 6/20 → −1200, DemonCannon 3/12 → −1000, DemonScythe 7/24 → −1164. Hold, evaluated without the flag, scores 0. |

Example (1155, round 1, DemonAxe #3): Hold total 150. Attacking in place from the same cell: attack +800, hazard −1200, total −250. No candidate was lethal. The hold reasons were `Pruned` and `ExchangeLoss` only.

The same flag also hits quicksand maps (L394). An actor not standing on a pit is treated as possibly standing on one. Its `QuicksandForecast` becomes position-uncertain, and `AllowsNextStrikeEstimate` turns false (`EnemyDecisionSession` L523). The next-turn term of every action drops to 0 while Hold keeps it, about 1100–1280 points at the default weights. Chapter 1 quicksand stages (1129–1134, 1139, 1145) lose part of their attacks this way.

### 1.2 Measured effect of this design (temporary implementation)

Production tuning (`EnemyAiTuning_Default`: death trade 20%, threat aversion 20%, next turn 200%), session path with partition 1:

| | Able sides / attacks | Able sides that acted | Decisions: attack / move / end | Main killed (runs) | Mean / max ms per decision |
| --- | --- | --- | --- | --- | --- |
| Chapter 2 now | 189 / 5 | 14% | 5 / 106 / 130 | 5 / 28 | 54.0 / 191.5 |
| Chapter 2 design | 103 / 139 | 87% | 139 / 263 / 41 | 28 / 28 | 13.6 / 85.6 |
| Chapter 1 now | 117 / 141 | 63% | 141 / 369 / 82 | 32 / 40 | 22.9 / 292.6 |
| Chapter 1 design | 112 / 180 | 90% | 180 / 364 / 53 | 40 / 40 | 13.5 / 134.8 |

Attacks can exceed able sides because "able" is counted at side start, while attacks after a move are counted separately.

At the default weights the design gives exactly the same numbers as the earlier fumarole-only experiment ("A"). In that experiment every Chapter 1 stage without quicksand matched the current code stage by stage. Only 1129–1134, 1139 and 1145 changed.

Tests with the temporary implementation:
- `ProjectL.Tests.Core` filtered to enemy AI, hazard and terrain tests (1054 cases): 1040 passed, 12 skipped. The 2 failures are the two cases of the test that encodes the old assumption (§6).
- `EnemyStageBehaviorCorpus.EveryEnemyKindAttacksWhenItCan`: passed.
- `CacheOnOffIdenticalTracesOnProductionStages`: passed with the fumarole-only variant. The plan reruns it with the final code.

## 2. Current structure: one flag, two meanings

`uncertainAction` means "this action's outcome was not projected". Its consumers need two different facts:

| Consumer | What it needs | Today |
| --- | --- | --- |
| Fumarole cost of the evaluated unit (L365, L371) | Could **this unit's** end cells differ from the endpoint? | Unknown for every estimated action |
| Quicksand when the unit is not on a pit (L394) | Same | Same |
| `Quicksand(... unknownStart)` (L407, 2nd) | Same | Same |
| `Quicksand(... unresolved)` (L407, 1st): exit competition | Could **other units'** placement or health after the action differ (occupied exits, vents)? | Same flag |
| Terminal units (main, objective) inside `Evaluate` (`ConsiderTerminal`, L195) | Could the action have moved **that** unit (e.g. knockback)? | Same flag |
| Self-destruct blast receivers (`EnemySelfDestructPosition.MoveDelta`, `unknown`) | Other units' placement | Same flag |

Three evaluations of the same actor already disagree:

| Evaluation | Rule used |
| --- | --- |
| Hold (`EnemyDecisionSession` L181) | Actor at its origin, flag false |
| Move beam (`EnemyActionCandidates` L126, L137, L422) | Actor at the landing cell, flag false |
| Comparison with Hold (`PositionFacts`, `CandidateLethality`) | Flag true |

The beam ranks a landing above Hold, the comparison charges −1200, and the option is dropped. This is the `Pruned` reason seen in 99 of 148 idle able sides.

## 3. Decisions

**AU1 — Two facts.**
- (a) *Unit moved by the action*: the evaluated unit's own end cells may differ from the given endpoint because of this action.
- (b) *Unresolved world*: other units' post-action placement or health is not projected.

(b) keeps today's computation exactly. Only its name changes: `uncertainAction` becomes `worldUnresolved`.

**AU2 — The actor is never "moved by its own action" by default.**
- *Attack:* the attacker stays on its origin. `CombatActionAssessment.ForcedReachSteps` lists the pull target, sweep targets and knockback targets as forced movers. It never lists the attacker.
- *Move:* the actor lands on the path endpoint. Real displacement on the route already reaches the forecast as `UnknownPosition` in the entry gaps: `EnemyActionCandidates.EntryEstimateSteps` for arrival-rule cells, and the tornado entry facts in `Evaluate`'s path loop. Inside `EvaluateFixed` that becomes `uncertainPosition`.
- This is the rule Hold and the beam already use. After the change the three evaluations agree.

**AU3 — Terminal units keep today's behavior.** In `ConsiderTerminal`, (a) = (b). An estimated enemy attack may knock the player main onto a vent or a pit, so the main's placement stays unknown when the world is unresolved.

**AU4 — Mapping inside `AssessTerrain`.**

```
unitPlacementUnknown = uncertainPosition || unitMovedByAction || HasEnemyEndImpact(state)
  fumarole loop gate and Fumarole(..., placementUnknown)  ← unitPlacementUnknown
  off-pit quicksand branch                                ← unitPlacementUnknown
  Quicksand(..., unresolved, ...)                         ← unitPlacementUnknown || worldUnresolved || priorImpact || cutoff
  Quicksand(..., unknownStart, ...)                       ← unitPlacementUnknown
blast MoveDelta(unknown)                                  ← worldUnresolved (unchanged)
```

`unitMovedByAction` is false for the actor and equals `worldUnresolved` for terminal units.

**AU5 — Guard for a future self-moving attack (Q-AU1).** If an attack ever moves its own attacker, the assessment must say so. If the attacker is among the forced movers, `CombatActionAssessment` adds `UnknownPosition` to the actor's entry gaps. This uses the same channel as route displacement. It is always false today.

## 4. API and caller changes

| Change | Callers |
| --- | --- |
| `StageHazardForecast.Evaluate(..., bool uncertainAction, ...)` → `worldUnresolved`. Same position and type. | `EnemyDecisionSession` (`PositionFacts`, `CandidateLethality`). `TurnEndTerrainForecastTests` named arguments ×2. |
| `EvaluateFixed(..., bool uncertainAction, ...)` → `bool unitMovedByAction, bool worldUnresolved`. Private. | `Evaluate`, `ConsiderTerminal` |
| `EnemyDecisionSession`: local and parameter rename in `OptionSteps`, `PositionFacts`, `CandidateLethality`. Types and order unchanged. | The reflection delegates in `EnemyFollowupEstimateTests` and `EnemyForecastBindDecisionTests` bind by type and order. Their parameter names may be renamed for readability only. |
| AU5: `CombatActionAssessment` exposes whether the attacker is a forced mover. Optional (Q-AU1). | `EnemyDecisionSession.OptionSteps` folds it into `entryGaps` |

There are no Buffer, View, DB or public contract changes, and no new types. The production enemy path (`CombatAdvanceService`) and the immediate-compatibility path do not change their call shapes.

## 5. Performance

- **Per candidate it gets cheaper.** With the flag set, `AssessTerrain` iterated every vent on the board for every estimated action and created up to four cost branches. These were later merged in `FinishImpact`. Afterwards only the vent under the unit's own cells is read, and off-vent cells create no branch.
- **No new work.** There are no additional passes, previews, allocations or cache entries. The side cache (hazard forecast and threat field) stores per-side structures. The flag is a per-call argument and is not part of any read set, so cache keys and hit behavior are unchanged. `CacheOnOffIdenticalTracesOnProductionStages` reverifies this.
- **Less wasted beam work.** The beam and the comparison now use one placement rule. Moves the beam selects are no longer discarded by a contradicting rule.
- **Measured (§1.2, production tuning):** mean decision time fell from 54.0 ms to 13.6 ms in Chapter 2 and from 22.9 ms to 13.5 ms in Chapter 1. Max fell from 192 ms to 86 ms and from 293 ms to 135 ms. Part of the drop comes from fewer actors being re-evaluated each decision, because enemies now act instead of holding.
- **C stays out.** Making enemy actions precise (option C) adds previews: 642 in the Chapter 2 corpus, 1082 in Chapter 1. It is a separate change.

## 6. Tests

**Changes an existing test (Q-AU2).** `TurnEndTerrainForecastTests.UnresolvedActionConsidersOnePossibleVentEvenWhenTheInitialFootprintMissesIt` encodes the old assumption. It expects possible loss 43 from a vent the actor does not stand on. With the design:
- the off-vent case gives `(0, 0)`;
- the on-vent case gives `(10, 30)`, which is the actor's own vent.

Proposed replacement: `UnresolvedWorldKeepsTheActorOnItsOwnVent`. It asserts these values and that no `UnknownPosition` gap is added.

**New Core tests (`ProjectL.Tests.Core`):**
1. `UnresolvedWorldDoesNotPutAnOffPitActorOnAPit`. Quicksand board, actor off pit, `worldUnresolved: true`. Expect `Quicksand.AffectsPosition == false` and `AllowsNextStrikeEstimate == true`.
2. `UnresolvedWorldStillConsidersEveryVentForTheMain` (AU3). An estimated enemy action next to the player main. The main's vent cutoff still uses every vent.
3. Decision level (Q-AU3). Fumarole board with a Kill Chain holder on the player side, so assessments are estimated. The enemy is adjacent to a player and not on a vent. Expect Attack, not EndEnemyPhase. Also expect the in-place attack's hazard term to equal Hold's.

**Regression.**
- `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration` in full.
- With `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`: `EnemyStageBehaviorCorpus`, i.e. `EveryEnemyKindAttacksWhenItCan`, `CacheOnOffIdenticalTracesOnProductionStages` and `MeasureProductionStages`.

## 7. Change impact

| Changed | Check together | Tests to rerun | No need to recheck |
| --- | --- | --- | --- |
| `StageHazardForecast.Evaluate` / `EvaluateFixed` / `AssessTerrain` split | Fumarole and quicksand forecasts for the actor and for terminal units; self-destruct receivers | `TurnEndTerrainForecastTests`, `EnemyHazardForecastTests`, `EnemySelfDestructPositionTests` | Other gimmick facts (meteor, lava, railway, rockfall, haboob, white flame): their impacts come from `Facts`, not this flag |
| `EnemyDecisionSession` renames | `PositionFacts` and `CandidateLethality` callers | `EnemyFollowupEstimateTests`, `EnemyForecastBindDecisionTests`, `EnemyExchangeModelTests` | Hold, beam, threat field and scorer weights: unchanged |
| (AU5) `CombatActionAssessment` forced-mover check | Pull, sweep and knockback assessments | Enemy assessment tests that involve forced movement | Precise preview path |
| Behavior | Chapter 2 stages and Chapter 1 quicksand stages | Corpus (§6) | Chapter 1 stages without quicksand and the Chapter 1 boss: measured unchanged |

## 8. Out of scope

- **B: real displacement.** Lava eruption launches, tornado throws and enemy-end impacts still use every vent and the worst loss. Bounding this by the landing set and scoring the expected loss is a later refinement. It is not needed for this bug: under the design only 127 Chapter 2 move candidates differ from Hold, and those moves enter dangerous cells.
- **C: precise enemy assessments.** Other units' own-attack-only rules should not count as gaps. This is a separate design with a balance impact. Measured: it changes almost every Chapter 1 stage, and enemies start recognizing winning attacks.
- **Chapter 2 difficulty.** Once enemies attack, the meteor combination stages (1164, 1166, 1168) and the others become much more dangerous. This is a planning check, not part of this design.
- **Commit state.** The Chapter 2 stage data was committed first (`4934c732f`, 24 November 19:37). Until this fix lands, `EveryEnemyKindAttacksWhenItCan` fails on HEAD with the full-regression variable set.
- **Planner explainer for C.** A plain-language Korean doc for planners, using production-tuning measurements of A versus A+C: https://claude.ai/artifact/B9dXT1oh1VgmsLWjx9aoNd (private until shared).

## 9. Questions

**Decided 24 November (user: "권장안대로 계획"): Q-AU1–Q-AU3 all A.** Task plan: [2026-11-24-enemy-ai-action-placement-uncertainty-plan.md](../plans/2026-11-24-enemy-ai-action-placement-uncertainty-plan.md).

| ID | Question | Recommendation |
| --- | --- | --- |
| Q-AU1 | Add the AU5 guard (forced mover = attacker → `UnknownPosition` in the actor's entry gaps)? | **A: add.** One check, keeps the AU2 assumption enforced. B: comment only. |
| Q-AU2 | How to handle `UnresolvedActionConsidersOnePossibleVent…`? | **A: rewrite it to the new rule (§6)** and add the off-pit quicksand test. B: delete it. |
| Q-AU3 | Add the decision-level Core regression test (§6, 3)? | **A: add.** The corpus check runs only with the full-regression variable. |

Proposed phases: AU-a code and tests → AU-b regression (full Core and CoreIntegration in the background, the corpus) and records.

## 10. Implementation note (24 November, plan §6)

Implemented as designed: AU1–AU5, with the AU5 guard and the rewritten test. There were no structural deviations. T3 needed a fixture with the main at id 1 and got a third case.

- The new tests failed on the old code exactly where expected.
- Full `ProjectL.Tests.Core`: 6838 cases, 0 failed.
- `ProjectL.Tests.CoreIntegration`: 1416 cases. The 4 failures all predate this change: the 2299 tail boss draft, and three trait growth `Description` cases after Hojin's `e68e12d37`.
- The full-regression corpus passed 7/7, including `EveryEnemyKindAttacksWhenItCan` and the cache on/off trace test.
- The final code makes exactly the same decisions with the same work units as the measured temporary implementation (§1.2).
- Work per decision fell by 80% in Chapter 2 and 38% in Chapter 1 against the code before the fix.
