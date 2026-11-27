# Enemy AI action placement uncertainty — task plan

**24 November 2026 · Core plan · AU-a and AU-b done (§6), not committed**

Design: [2026-11-24-enemy-ai-action-placement-uncertainty-design.md](../specs/2026-11-24-enemy-ai-action-placement-uncertainty-design.md) (AU1–AU5). Decisions: Q-AU1–Q-AU3 all A (user, 24 November: "권장안대로 계획"). This adds the AU5 guard, rewrites the old-assumption test to the new rule, and adds a decision-level Core test.

Scope: `ProjectL.Core.Application` (three files) and `ProjectL.Tests.Core`. There are no Buffer, View, DB, Factory or public contract changes, and no new files besides this plan.

## 0. Starting point

| Item | State |
| --- | --- |
| Branch | `feature/Cheon/Core/NewCombatSytem`. Chapter 2 stage data committed in `4934c732f`. |
| Known failing test on HEAD | `EnemyStageBehaviorCorpus.EveryEnemyKindAttacksWhenItCan` with `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`: DemonAxe 98/1, DemonGauntlet 34/0, DemonScythe 10/0. This plan makes it pass. |
| Filtered Core baseline (24 Nov, current tree) | `ProjectL.Tests.Core` filter `Enemy\|TurnEndTerrain\|Hazard\|Fumarole\|Quicksand`: 1054 cases, 1042 passed, 12 skipped, 0 failed. |
| Working tree | Other sessions' uncommitted View files are present. Do not touch them. `EnemyStageBehaviorCorpus.cs` has an uncommitted harness fix (end-of-battle checks): keep it. |
| Unity editor | Must be closed for batch runs. After each batch run, restore the FMOD catalog/cache and font assets if they changed. |

## 1. Phases

| Phase | Content | Stop point |
| --- | --- | --- |
| AU-a | Tests first (T1–T4), then the code (T5–T8). Start the full Core and CoreIntegration runs in the background. | Report: code complete, focused tests, background runs started |
| AU-b | Read the background results against the baseline, run the full-regression corpus, record the numbers, update the docs. | Report: verification complete, ready to commit |

## 2. AU-a tasks

### T1 — Rewrite the old-assumption test (Q-AU2 A)

`Assets/Tests/EditMode/TurnEndTerrainForecastTests.cs`, around L415–424: replace `UnresolvedActionConsidersOnePossibleVentEvenWhenTheInitialFootprintMissesIt` with:

```csharp
[TestCase(false, 0, 0)]
[TestCase(true, 10, 30)]
public void UnresolvedWorldKeepsTheActorOnItsOwnVent(bool onVent, int known, int possible)
    // Board: Vent(41, ActorCell, 10, 20, 30), Vent(42, EmptyExit, 17, 29, 43)
    // Evaluate(actor, [], onVent ? ActorCell : (6, 6), worldUnresolved: true)
    // Assert (KnownHpLoss, PossibleHpLoss) == (known, possible)
    // Assert Gaps has no UnknownPosition
```

The expected values were measured with the temporary implementation: off-vent `(0, 0)`, on-vent `(10, 30)`. The test fails on the current code, which gives `(0, 43)`.

Also rename the named arguments at L388 and the parameter of `MissingStaticSourceUnderAnotherFootprintCellKeepsVentLossConditional` from `uncertainAction` to `worldUnresolved`. Its expectation `(0, 100)` stays, and it passed with the temporary implementation.

### T2 — Off-pit quicksand keeps the next strike

Same file. New test:

```csharp
[Test]
public void UnresolvedWorldDoesNotPutAnOffPitActorOnAPit()
    // Board: PitBoard(Board(), EmptyExit, (1, 3)). The actor's cell ActorCell is not a pit.
    // Evaluate(actor, [], ActorCell, worldUnresolved: true)
    // Assert Quicksand.AffectsPosition == false and AllowsNextStrikeEstimate == true
    // Assert Gaps has no UnknownPosition
```

On the current code this fails. Today the L394 branch marks the forecast position-uncertain.

### T3 — Terminal units keep the unresolved world (AU3)

Same file. New test, which must pass **before and after** the change:

```csharp
[TestCase(false)]
[TestCase(true)]
public void UnresolvedWorldStillLetsTheMainEndTheBattleOnAnyVent(bool worldUnresolved)
    // Board: Vent(41, ActorCell, 10, 20, 30) under the actor (id 2), Vent(42, EmptyExit, 10, 20, 30) away from the main.
    // The main (id 1) is not on a vent, and its HP is below every roll cost.
    // Evaluate(actor, [], ActorCell, worldUnresolved: worldUnresolved)
```

| Case | Expected |
| --- | --- |
| Resolved | `KnownHpLoss == 10`, no `RandomOutcome` from the cutoff |
| Unresolved | `KnownHpLoss == 0`: the branch where the main died first on some vent ends the battle before the actor's vent. `RandomOutcome` is present. |

Confirm the exact values on the current code first, then keep them. If the fixture's main id is not lower than the actor's, the main's vent does not come first. In that case put the main on an id lower than the actor's or adjust the expectation, and record which.

### T4 — Decision-level regression (Q-AU3 A)

`Assets/Tests/EditMode/EnemyUtilityDecisionTests.cs`. New test:

```csharp
[TestCase(false)]
[TestCase(true)]
public void EstimatedAttackIsNotChargedForDistantVents(bool killChainHolder)
    // world = EnemyExchangeModelTests.Arena(actor: (3, 2), target: (4, 2)); // adjacent, attack 40 vs 100 HP: not lethal
    // add a visible fumarole far from both units, e.g. (7, 4), rolls 10/20/30, with the environment bindings set
    //   (same pattern as TurnEndTerrainForecastTests.OnTiles)
    // if killChainHolder: world = TraitCombatFixtures.Equip(world, EntityKey.Unit_MainCharacter, new KillChainAttackTraitSpec())
    // session = new EnemyDecisionSession(world, Rules, EnemyDecisionSettings.Default, diagnostics(captureAlternatives: true)); Drain
    // Assert Decision.Kind == Attack
    // Assert: the attack candidate's Terms.Hazard == the actor record's HoldTerms.Hazard (both 0)
    // Assert: AdvancePrepared(world, decision, Rules).Accepted
```

| Case | Today | After the change |
| --- | --- | --- |
| `killChainHolder: false` | Passes. The attack is precise, so the flag is false. | Passes |
| `killChainHolder: true` | Fails: EndEnemyPhase, hazard −1200 | Passes |

If the fixture needs a helper for the vent board, add it in this test file. Do not widen another test file's private helper.

### T5 — `StageHazardForecast` split (AU1, AU3, AU4)

`Assets/ProjectL/Script/.../Application/Combat/StageGimmicks/StageHazardForecast.cs`:

1. `Evaluate(...)` L155–157: rename the parameter `uncertainAction` to `worldUnresolved`. Same position and default. Update its doc comment: "other units' post-action placement or health is not projected (an estimated action). The actor's own end cells are `endpoint` unless `entryGaps` has `UnknownPosition`."
2. L182, the actor: `EvaluateFixed(actor, …, QuicksandWorld, unitMovedByAction: false, worldUnresolved, out _, out _, captureOccupants)`.
3. L194–195, `ConsiderTerminal`: `EvaluateFixed(unit, …, QuicksandWorld, unitMovedByAction: worldUnresolved, worldUnresolved, out end, out possibleEnd)`.
4. `EvaluateFixed` L237–239: replace `bool uncertainAction` with `bool unitMovedByAction, bool worldUnresolved`.
5. `AssessTerrain`, L362: `bool placementUnknown = uncertainPosition || unitMovedByAction || CombatTurnCalculator.HasEnemyEndImpact(terrainWorld.State);`. L365, L371, L394 and the `unknownStart` argument at L407 keep using `placementUnknown`.
6. L407, the `unresolved` argument: `placementUnknown || worldUnresolved || priorImpact || possibleCutoff <= GimmickOrder(_nextSideFact - 1)`.
7. Add a short comment at L362. It says which unit's placement this is, and why exit competition also needs the world flag.

### T6 — `EnemyDecisionSession` renames

`.../Application/Combat/EnemyAi/EnemyDecisionSession.cs`:

- `OptionSteps`: rename the local `uncertainAction` (L308, L323, L363, L365) to `worldUnresolved`. The computation at L323 stays exactly as it is.
- `CandidateLethality` (L403, L411) and `PositionFacts` (L499, L520, L528): rename the parameter to `worldUnresolved`. Types and order stay, so the reflection delegates in the tests keep binding.
- No behavior change in this file except T7.

### T7 — AU5 guard (Q-AU1 A)

- `CombatActionAssessment.cs`: after `ForcedReachSteps` (around L144–146), record `_actorForcedMover = forcedMovers.Any(m => m.EntityId == actor.EntityId)`. Expose it as `internal bool ActorForcedMover { get { RequireComplete(); return _actorForcedMover; } }`, next to `OrdinaryMoveEndpoint`. Its doc says it is always false for current attacks: pull, sweep and knockback move targets only.
- `EnemyDecisionSession.OptionSteps`: read it inside the `using` block. Before `PositionFacts` and `CandidateLethality`: `if (!moving && !facts.IsPrecise && actorForcedMover) entryGaps |= CombatAssessmentGap.UnknownPosition;`. A precise attack already carries the projected actor, so this does not apply to it.
- No test, because no current attack moves its attacker. The doc comment states the contract.

### T8 — Test call sites

- `TurnEndTerrainForecastTests`: named arguments, done in T1.
- `EnemyFollowupEstimateTests` L34 and `EnemyForecastBindDecisionTests` L27: rename the delegate parameter `uncertainAction` to `worldUnresolved`. This is for readability only; binding uses type and order.

### AU-a checks before reporting

1. A focused batch run of `ProjectL.Tests.Core`, filter `Enemy|TurnEndTerrain|Hazard|Fumarole|Quicksand`. Expect 1054 + 5 new cases, all passing (12 skipped as before). New cases: T2 ×1, T3 ×2, T4 ×2. T1 replaces two cases with two.
2. Start in the background, without waiting: the full `ProjectL.Tests.Core` and the full `ProjectL.Tests.CoreIntegration` (memory: background tests between phases).
3. Restore side files (FMOD and fonts) if a batch run changed them.

## 3. AU-b tasks

1. **Background results.** Compare with the baseline. New failures must be explained. Known: Allocation measurement tests fail without their environment variables, and `DataBaseAssetTests.Chapter2TailBossDraft…` already fails.
2. **Full-regression corpus** (`PROJECTL_ENEMY_AI_FULL_REGRESSION=1`): `EveryEnemyKindAttacksWhenItCan` must pass. `CacheOnOffIdenticalTracesOnProductionStages` must pass. `MeasureProductionStages` should run with `PROJECTL_ENEMY_AI_RAW` set and record the summary.
3. **Numbers to record** (design §1.2 comparison):

   | Number | Temporary implementation (default tuning) | Source |
   | --- | --- | --- |
   | Chapter 2 attacks | 135 | Corpus |
   | Chapter 1 attacks | 184 | Corpus |
   | Mean / max ms per decision, Chapter 2 | 14.2 / 113.7 | Corpus |
   | Chapter 1 stages without quicksand | Unchanged per stage | Corpus |

   The corpus harness uses the default tuning (50/50/50). The production-tuning numbers in the design came from the temporary session-path hook and are not reproduced here. Record a large difference from the temporary numbers and explain it.
4. **Docs.**
   - Design: mark Q-AU1–Q-AU3 decided and add an implementation note.
   - This plan: execution record.
   - CLAUDE.md status line.
   - Shared notes pointer.

## 4. Change impact

| Changed | Check together | Tests to rerun | No need to recheck |
| --- | --- | --- | --- |
| `StageHazardForecast` split (T5) | Fumarole and quicksand forecasts for the actor and for terminal units; self-destruct receivers | `TurnEndTerrainForecastTests`, `EnemyHazardForecastTests`, `EnemySelfDestructPositionTests`, `Chapter2TerrainOccupancyTests`, `EnemyUtilityDecisionTests` | Other gimmick facts: their impacts come from `Facts`, not this flag |
| `EnemyDecisionSession` renames (T6) | `PositionFacts` and `CandidateLethality` callers | `EnemyFollowupEstimateTests`, `EnemyForecastBindDecisionTests`, `EnemyExchangeModelTests` | Hold, beam, threat field and scorer: untouched |
| AU5 (T7) | Pull, sweep and knockback assessment | `EnemyAlliedExposureTests`, enemy knockback tests, via the filtered run | Precise preview path |
| Behavior | Chapter 2 stages and Chapter 1 quicksand stages | Full-regression corpus | Chapter 1 stages without quicksand, Chapter 1 boss (measured unchanged) |
| Side cache | Forecast and threat reuse | `CacheOnOffIdenticalTracesOnProductionStages`, `EnemyDecisionSideCacheTests`, `EnemyDecisionReuseParityTests` | Cache read sets: the flag is a per-call argument |

## 5. Commit

One commit, made by the user:

| Kind | Files |
| --- | --- |
| Code | `StageHazardForecast.cs`, `EnemyDecisionSession.cs`, `CombatActionAssessment.cs` |
| Tests | `TurnEndTerrainForecastTests.cs`, `EnemyUtilityDecisionTests.cs`, `EnemyFollowupEstimateTests.cs`, `EnemyForecastBindDecisionTests.cs` |
| Docs | Design, this plan, the CLAUDE.md line |

Leave out the uncommitted harness fix in `EnemyStageBehaviorCorpus.cs` (Level Design session). Commit it separately or together, as the user decides; it is independent of this change. Also leave out other sessions' View files.

## 6. Execution record

### 6.1 AU-a (24 November, user "AU-a 진행")

**Tests first.** T1–T4 were written with the old named argument (`uncertainAction:`) and run on the unchanged code (`ProjectL.Tests.Core`, filter on the new and touched tests). 10 cases, 5 passed and 5 failed, exactly as planned:

| Case | Current code | Meaning |
| --- | --- | --- |
| T1 off-vent / on-vent | Failed: `(0, 43)` | Every vent's worst roll is charged |
| T2 | Failed: `AffectsPosition` true | Off-pit actor treated as possibly on a pit |
| T3 `(false, fragile)` → 10, `(true, fragile)` → 0 | Passed | AU3 pinned |
| T3 `(true, sturdy)` → 10 | Failed: 0 | Actor's own vent was replaced by the all-vent worst case |
| T4 `killChainHolder: false` | Passed | |
| T4 `killChainHolder: true` | Failed: EndEnemyPhase | The bug |
| `MissingStaticSource…` ×2 | Passed | Unchanged |

T3 needed a fixture adjustment, as the plan anticipated. The default fixture's main is id 10, which is above the actor's id 2. The test replaces the main with id 1 at (6, 6) and drops the old main and the sub at id 1. It got a third case, `(true, sturdy)`, which separates AU2 from AU3.

**Code (T5–T8), as planned.**
- `StageHazardForecast`: `worldUnresolved` parameter. `EvaluateFixed(unitMovedByAction, worldUnresolved)`: false for the actor, `worldUnresolved` for terminal units. `placementUnknown` no longer includes the world flag. The quicksand `unresolved` argument adds it.
- `EnemyDecisionSession`: the renames, plus the AU5 fold (`ActorForcedMover` → `UnknownPosition` in the entry gaps of an estimated attack).
- `CombatActionAssessment`: `ActorForcedMover`.
- Test call sites renamed.

No deviation from the plan in code. `sed` turned three test files from CRLF to LF during the rename. They were converted back; byte counts and diff stats were checked.

**Focused run** (`ProjectL.Tests.Core`, filter `Enemy|TurnEndTerrain|Hazard|Fumarole|Quicksand`): 1060 cases, 1048 passed, 0 failed, 12 skipped (baseline 1054/1042/0/12). The total is 1060, not the planned 1059, because T3 has three cases. All 10 new and touched cases passed.

**Background.** The full `ProjectL.Tests.Core` and then the full `ProjectL.Tests.CoreIntegration` were started after the focused run. FMOD and font side files were unchanged after the batch runs.

| Assembly | Total | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| `ProjectL.Tests.Core` | 6838 | 6824 | 0 | 14 |
| `ProjectL.Tests.CoreIntegration` | 1416 | 1400 | 4 | 12 |

The CoreIntegration skips include the full-regression corpus, which is ignored without its variable. All 4 failures predate this change and are unrelated:
- `DataBaseAssetTests.Chapter2TailBossDraftPreparesThroughTheDatabaseAdapterWithoutReplacingTheLiveStage`: known, looks for the old key 2299.
- `NewTraitAuthoringTests.DormantAssetsDoNotEnterLivePools` for Rampage, LavaCannon and Bleeding: expects a non-empty `Description` (L130). Hojin's `e68e12d37` (23 November, "특성 SO 수정…") removed the `description` field from the trait growth assets. Not part of this work; reported only.

### 6.2 AU-b (24 November, user "AU-b 진행")

**Full-regression corpus.** One batch run with `PROJECTL_ENEMY_AI_FULL_REGRESSION=1` and `PROJECTL_ENEMY_AI_RAW` set: 7/7 passed.

| Test | Result |
| --- | --- |
| `EveryEnemyKindAttacksWhenItCan` | Passed. Was failing on HEAD since `4934c732f`. |
| `CacheOnOffIdenticalTracesOnProductionStages` | Passed: 1272 decisions; forecast hits/misses 771/501, threat 51/1221 |
| `MeasureProductionStages` | Passed: 34 stages, 306 runs, no errors |
| Three `Stage1127…` tests and `HoldReevaluation…` | Passed |

`EveryEnemyKindAttacksWhenItCan` output (able sides / attacks), identical to the temporary implementation:

| Unit | Before | After |
| --- | --- | --- |
| DemonAxe | 98 / 1 | 68 / 82 |
| DemonGauntlet | 34 / 0 | 19 / 24 |
| DemonCannon | 25 / 3 | 12 / 8 |
| DemonScythe | 10 / 0 | 4 / 21 |
| Demon (Chapter 1) | 82 / 69 | 58 / 71 |
| Gravekeeper | — | 14 / 53 |
| UndeadCannonCart | — | 26 / 27 |
| UndeadHeavy | — | 18 / 29 |

"Able sides" drops because battles end sooner: corpus players do not attack.

**Comparison with the temporary implementation.** The same subset of the `MeasureProductionStages` raw data: Advance and HoldBack, no loadout, default tuning.

| | Able / attacks | Decisions | Work units | Expanded nodes |
| --- | --- | --- | --- | --- |
| Chapter 2 final | 103 / 135 | 445 | 7,668,843 | 102,045 |
| Chapter 2 temporary | 103 / 135 | 445 | 7,668,843 | 102,045 |
| Chapter 2 before | 167 / 4 | 198 | 17,114,956 | 293,185 |
| Chapter 1 final | 118 / 184 | 624 | 10,776,700 | 144,392 |
| Chapter 1 temporary | 118 / 184 | 624 | 10,776,700 | 144,392 |
| Chapter 1 before | 154 / 177 | 638 | 17,842,971 | 243,900 |

The final code makes exactly the same decisions with exactly the same work as the temporary implementation.

Wall-clock means differ: Chapter 2 is 16.6 ms here against 14.2 ms in the separate temporary run, and Chapter 1 is 21.9 ms against 16.4 ms. With identical work, this is measurement context. This run measured inside the 306-run batch.

The deterministic cost change against the code before the fix:
- Chapter 2: total work −55%; work per decision 86.4k → 17.2k (−80%).
- Chapter 1: total work −40%; work per decision 28.0k → 17.3k (−38%).

FMOD and font side files were unchanged.
