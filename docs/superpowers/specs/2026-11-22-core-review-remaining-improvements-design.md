# Core Improvement Backlog after the 2026-11-22 Review

- Date: 2026-11-22
- Status: **non-AI items applied on 2026-11-22 (see §11); AI items (§3) are still proposals.** Applied: E1, D1, D2, C4 (coordinator direct-write entries), B1 (per user decision), B3, B4, C3 (route predicates), C1. Kept as is after review: C2. Decided "no change": B2. On hold: E2. The defects fixed earlier are listed in §1.4 so nobody redoes them.
- Code baseline: commit `2841205f7` on `feature/Cheon/Core/NewCombatSytem`. Line numbers below are at that commit. Re-grep before editing.
- Audience: any Claude session or other AI agent. The document is self-contained; it does not assume the conversation that produced it.

## 0. How to use this document

Each item has an ID (`A1`, `B3`, …) and the same fields:

| Field | Meaning |
|---|---|
| Problem | What is wrong or costly today. |
| Evidence | Files and lines. "Verified" = the author re-read the code. "Reported" = an independent reviewer traced it; re-read before acting. |
| Why it exists | The design pressure that produced the current shape. Read this before "fixing" it. |
| Proposal | The recommended change, with alternatives where they matter. |
| Change scope | What a maintainer must edit, understand and re-verify (see §1.3). |
| Verification | The tests to add or run. |
| Decision | Questions only the user can answer. Do not implement items with an open decision. |

Pick one item, check §2 for dependencies and §1.6 for files touched by parallel work, then follow the repository rules in §1.1.

## 1. Context

### 1.1 Project, ownership and rules

- Unity 6000.0.73f1 tactics game. The Core is a pure C# calculator under `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/` (`Contracts`, `Domain`, `Application` assemblies, no Unity types). Core services live in `.../InGameSystem/CoreSystem/`. The Buffer (published state and evidence validators) lives in `.../RuntimeSystem/BufferSystems/`. The View (`.../InGameSystem/ViewSystem/`) and editor tools (`Assets/ProjectL/Script/Tool/`) belong to other workers.
- This backlog is owned by the Core worker (천명). Items marked **handoff** touch View or tool files: write a note for the owner instead of editing their code.
- The user commits and pushes unless they explicitly ask the agent to.
- Code comments are Korean. Design/plan documents may be English.
- Tests: only `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration` matter for Core work. Framework tests are abandoned; do not edit them. Do not write View tests.
- Every Core rule that changes execution must also keep **preview/execution parity** (the same function answers both) and the **Buffer evidence validators** in agreement. A one-sided change throws during Core settlement or Buffer publication.

### 1.2 How to verify

- **Unity editor open:** ask the user to run Test Runner (EditMode, the two assemblies). The result is written to `C:\Users\hyeon2-400\AppData\LocalLow\DefaultCompany\Project_L_v2\TestResults.xml`; parse it with PowerShell `[xml]` and `SelectNodes("//test-case[@result='Failed']")`.
- **Unity editor closed** (check that no `Unity` process exists), run in the background:

  ```text
  "C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Unity.exe" -batchmode -projectPath D:\Github_LocalFile\Project_L
    -runTests -testPlatform EditMode -assemblyNames "ProjectL.Tests.Core;ProjectL.Tests.CoreIntegration"
    -testResults <scratch>\core-results.xml -logFile <scratch>\unity-test.log
  ```

  Add `-testFilter "ProjectL.Tests.Core.<ClassName>"` for one class. Exit code 2 means some tests failed. The run overwrites the LocalLow `TestResults.xml`; copy it first if you need it as a baseline.
- Before a batch run, back up the files Unity may rewrite and restore them afterwards if their hash changed: `Assets/Audio/FMODplus/New Fmod Event Catalog.asset`, `Assets/Plugins/FMOD/Cache/Editor/FMODStudioCache.asset`, `Assets/ProjectL/Resources/Font/SCDream7 SDF.asset`, `Assets/ProjectL/Script/Render/RendererFeatures/Systems/Stencil/TargetRenderTexture.renderTexture`. Do not edit DB `.asset` files while a run is in progress (CoreIntegration re-reads them).
- The production-stage AI corpus (`Assets/Tests/EditMode/CoreIntegration/EnemyStageBehaviorCorpus.cs`: `MeasureProductionStages`, `CacheOnOffIdenticalTracesOnProductionStages`, …) is ignored unless the environment variable `PROJECTL_ENEMY_AI_FULL_REGRESSION=1` is set (`RequireFullRegression`, line 338). Set it for any AI work in §3.

### 1.3 Review principle: change locality

The user's standing guideline (summarized here because the source file is local to one PC):

- For a representative change, evaluate three scopes: what must be **edited**, what must be **understood**, and what must be **re-verified**. The goal is to remove knowledge a change should not need, not to minimize file counts.
- Distinguish **necessary coupling** (a real shared game rule, state or execution order) from **accidental coupling** (the current code forces reading unrelated internals). Only the second is a defect.
- Do not introduce new layers, generic interfaces, auto-registration or event buses by default. Prefer clarifying a contract, moving a responsibility, or a limited split/merge. Keeping the current structure is an acceptable conclusion.
- Keep SSOT and existing ownership (Core/View, Buffer, Framework). Reducing "understanding scope" never means skipping investigation or verification.
- Report: change case → current burden and evidence → judgment (necessary / accidental / insufficient evidence) → action (keep / clarify / split / merge / out of scope) → before/after → preserved contracts and verification → confidence (proposal / code-verified / run-verified / unverified).

### 1.4 Already fixed in `2841205f7` (do not redo)

- Trait rule instances are shared per registration (`TraitRegistry.CreateDefault`, from `9fcd30f4d`); reviewed, the 34 shared rule types have no instance state.
- Gimmicks: reinforcement, enemy redeploy and summon candidates exclude gimmick occupancy (lava chain head); Fumarole rechecks current contact before each activation (execution and `FumarolePublication`); tied platform order comes from `PlatformMotionRules.Order` (battle seed + boundary, PF-6), `CombatPlatformBoundaryEvent.OrderingDraws` removed; lava chain head stops before the living designated boss.
- Enemy AI: `GuaranteedTerminal` ignores only `HiddenEnvironment` (`EnemyScoreFacts.IsObservablyComplete`, rule 4-2 live); a certain-lethal taunt route counts as no route; a refined move rejected by the precise public projection is dropped; one self-destruct predicate `SelfDestructTraitRule.IsArmed`; follow-up estimation reuses the parent's observed geometry when only the actor moved (`EnemyDecisionContext.ForFollowup`).
- Map: unconfigured enhancement stages are never generated (`EnhancementStageDetail.OpensTraining`); non-combat bosses are rejected; boot validates every map with the generator's own conversion (`StageGeneratorSystem.ValidateMaps`, called from `InGameDataBaseFactory`).
- Run result at that commit: 8,159 tests, 3 failures, all pre-existing; one was then updated to match the new decision. Two pre-existing failures remain (E1, E2).

### 1.5 Remaining failing tests at the baseline

- `GimmickSelectionOptimizationTests.SelectionsAndRandomStateMatchOriginalBaseline` → E1.
- `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` → E2.

### 1.6 Parallel work in progress (coordinate before touching these files)

An uncommitted feature ("boss clear player skill upgrade chance", docs `docs/superpowers/specs/2026-11-22-boss-clear-player-skill-upgrade-chance-design.md` and the matching plan) edits `ChapterProgressionCoordinator.cs`, `ChapterContinuationPreparation.cs`, `RunProgressBuffer.cs`, `CharacterBuffer.cs`, `ProgressTransactions.cs`, `StageEntryAvailabilityBuffer.cs`, `ChapterProgressionResult.cs`, `PlayerSkillUpgradeResult.cs` and adds `PlayerSkillUpgradeChance*` files. Items C1 and C2 touch the same files: do them after that work is committed.

## 2. Overview

| ID | Title | Type | Value | Risk | Decision needed | Depends on |
|---|---|---|---|---|---|---|
| A1 | Enemy decisions re-evaluate every actor each decision | Performance | Medium (measure first) | Medium | A1-Q1 | A2, A3 |
| A2 | AI cache read sets are maintained by hand | Correctness safety | High | Low | — | — |
| A3 | Measurement baseline for enemy phases | Enabler | High | None | — | — |
| A4 | Minor AI items | Cleanup | Low | Low | — | — |
| B1 | Hazard target-cell rules differ in five gimmicks | SSOT / behavior | Medium | Medium | B1-Q1 | — |
| B2 | Boss HP threshold basis differs between chapters | SSOT / latent | Low–Medium | Low | B2-Q1 | — |
| B3 | A new turn-end gimmick edits unrelated lists | Change locality | Medium | Low | — | — |
| B4 | Unit placement cells are three separate lists | SSOT | Medium | Low | — | — |
| C1 | Chapter continuation rules exist twice | SSOT | Medium | Low | — | §1.6 |
| C2 | Enterable-node fingerprint copies the entry inputs | SSOT | Low–Medium | Low | — | §1.6 |
| C3 | Node kind has three criteria | Change locality | Medium | Medium | — | — |
| C4 | Unused direct-write entry points | Cleanup | Low | Low | — | — |
| C5 | Editor tool duplicates map rules | Handoff | Medium | — | — | — |
| D1 | Shared trait rules must stay stateless | Safety | Medium | None | — | — |
| D2 | Small trait allocations | Performance | Low | None | — | — |
| E1 | Baseline file line endings | Test hygiene | Low | None | — | — |
| E2 | SoulEater roster data vs test | Test/data | Low | None | E2-Q1 | — |

§8 lists product decisions; §9 lists areas no one has reviewed yet; §10 suggests batches.

## 3. Enemy AI

### 3.0 Optimization stance for the enemy AI (user direction, 2026-11-22)

These rules apply to every item in §3 and override older AI design notes where they conflict.

1. **Human readability of AI internals is not a design constraint.** Caches, read sets, fingerprints and recording plumbing may be as intricate as the optimization requires.
2. **Correctness must be enforced mechanically, not by human review.** Every cache must have a verification path that recomputes the uncached result and compares (A2), plus parity tests that compare full decision traces with caching on and off (`CacheOnOffIdenticalTracesOnProductionStages`, `EnemyDecisionReuseParityTests.FrozenDecisionsAndResultsMatch`).
3. **No behavior change from optimization.** A cached decision must equal the fresh decision for the same input, including RNG consumption and preview/execution parity. Approximate heuristics ("dirty radius", "probably unaffected") are rejected unless proven exact. Behavior changes are product decisions (A1-Q1) and are tracked separately.
4. **Responsibility separation and SSOT still hold.** Each cached structure declares or records its own reads next to its builder. The side cache stores and compares; it does not know structure internals. No cache becomes a second source of combat facts.
5. **Measure first.** Since the 2026-11-03 profiling (one 697 ms frame, about 98.6 MB allocated at the enemy-turn boundary) the decision work was time-sliced and many allocations were removed; the user reports GC and waiting are much better. Optimization is therefore not urgent. Start only from A3 measurements, and stop when the measured gain is small.
6. The 2026-11-10 decision that removed goal-set reuse ("small effect, the most complex read set") may be revisited under rules 1–5. If complexity was the main objection, mechanical read sets (A2 option b) remove it; if the measured effect is still small, keep it removed.

### A1. Every enemy decision re-evaluates every actor

**Problem.** Each enemy action is chosen by a new `EnemyDecisionSession` built from scratch. Within a faction turn, actors that chose Hold are fully re-evaluated at every later decision, and the ordering pass runs for every actor every time. With N enemies and D decisions per phase, the ordering pass runs about N×D times. Example: 8 enemies and 12 decisions (move-then-attack counts twice) give about 96 actor passes where about 12 would suffice if nothing relevant changed.

**Evidence (verified).**
- `CombatSystem/CombatAdvanceService.cs` ~95–140: per frame slice, when no source exists it assembles a decision input and creates `new EnemyDecisionSession(input, _movementRules, _settings, SideCacheFor(input))` (line 127). The session is stepped until a frame budget is spent.
- `EnemyAi/EnemyDecisionSession.cs` `SelectUtility` (from line 125): builds an `EnemyDecisionContext`, forecast and threat (side-cached), geometry and targets. Pass 1 (~150–162) builds `EnemyActionCandidates` for every actor until `OrderReady` (attack candidates only) and sorts by `OrderKey`. Pass 2 walks actors in order: full candidates (engagement field, move search and beam), `OptionSteps` per candidate (`CombatActionAssessment`, precise previews capped at 8 per actor and 16 per decision by `EnemyDecisionContext.CanChargePreview`), refinement and ranking against Hold. The first chosen action is yielded (~255–266). Hold moves to the next actor; when all hold the session returns `EndEnemyPhase`.
- `EnemyAi/EnemyDecisionSideCache.cs` header: only the hazard forecast and the threat field are reused across decisions in one faction turn, keyed by `StageHazardForecast.ReadSet` and `EnemyThreatField.ReadSet`. Goal-set reuse was removed on 2026-11-10.

**Why it exists.**
1. One Core command per enemy action. Each action is calculated, validated, published to the Buffer and presented by the View before the next, so the AI is invoked per action.
2. One action changes the world broadly (positions, HP, deaths, gimmick reactions, thorn bombs), and each actor's evaluation reads broadly (other units, target HP, threat, hazards, occupancy). Proving that an action did not affect an actor needs per-actor read tracking.
3. "Who acts next" is decided by comparing every actor's current attack opportunity, so the ordering pass must rerun after each action.
4. Precise previews (`CombatCommandCalculator.BeginPreview` inside `CombatActionAssessment`) are Core simulations of the whole public input. Their read set is effectively the entire input, so a held actor's previews cannot be reused across an action without either recomputing or proving irrelevance.

**Proposal.**
- Step 0: A3 measurement. Record per phase: decisions, actor passes, pass-2 evaluations of actors that ended in Hold, precise previews, expanded nodes, managed allocations and wall time per decision. Decide from the numbers which sub-structure dominates.
- Step 1 (exact, recommended if measurements justify it): cache **bounded sub-structures** across decisions in the existing side cache, each with a mechanical read set (A2 option b) and the verification path (A2 option a):
  - engagement field per actor (`EnemyEngagementField.BuildSteps`),
  - attack reach / goal sets (`EnemyAttackReach`, `EnemyPursuitSearch`), the structure removed on 2026-11-10,
  - pass-1 attack candidate generation per actor (aims depend on geometry, the attacker and target facts).
  Precise previews stay uncached across decisions unless the full public input is identical.
- Step 2 (optional, exact): memoize precise previews within one decision by input identity if A3 shows duplicates. Check first whether `b47c54a1a` (decision dedupe) already covers it.
- Rejected: approximate reuse of a whole held actor's evaluation based on distance from the last action (violates §3.0 rule 3). This was the first recommendation given in chat on 2026-11-22 ("keep a held actor's Hold when the changed units and cells do not overlap its reach") and was withdrawn when §3.0 was set. A held actor's evaluation also reads facts outside its reach, for example the threat field built from all opposing units, the hazard forecast, taunt sources and pursuit goals that may be far away, so a far-away action can still change its decision.
- Not proposed: caching each actor's whole evaluation with a read set. Its precise previews read the whole public input, so such a key would almost never hit; Step 1 caches the parts below the previews instead.
- Behavior alternative (needs A1-Q1): make Hold final for the rest of the faction turn. This removes most re-evaluation but changes AI behavior (for example an enemy waiting behind another would no longer advance after the front one moves).

**Change scope.** Edit: `EnemyDecisionSideCache`, the builders listed above, `EnemyDecisionContext`. Understand: each builder's inputs. Verify: corpus traces cache on/off, reuse parity tests, the A2 verification mode in a full corpus run.

**Verification.** `CacheOnOffIdenticalTracesOnProductionStages` (with the environment variable), `EnemyDecisionReuseParityTests`, all `Enemy*` tests, plus the A2 verification mode enabled for the whole Core and CoreIntegration run.

**Decision.** A1-Q1: is Hold-finality per faction turn an acceptable behavior change? (Recommendation: no, unless A3 shows held actors dominate the cost.)

### A2. AI cache read sets are maintained by hand

**Problem.** The forecast and threat caches are keyed by hand-written read sets in three places: `StageHazardForecast.ReadSet`, `EnemyThreatField.ReadSet`, and each gimmick rule's `CaptureForecastReads`. A builder that starts reading a new fact (a new trait, status or gimmick value) without the read set being updated produces no compile error and no immediate failure; the cache silently serves a stale structure and the AI makes a stale decision. Parity tests cover only their fixtures and the production stages they replay.

**Evidence.**
- Verified: `StageGimmicks/StageHazardForecast.cs` `ReadSet` (class at line 478, `Capture` at 554); `EnemyAi/EnemyThreatField.cs` `ReadSet` (118, `Capture` at 181); per-gimmick forecast reads through `IStageGimmickRule.CaptureForecastReads` (`IStageGimmickRule.cs:29`; implementations such as `LavaChainGimmickRule.cs:253`, which captures `HardBlockers` and therefore depends on the boss rule added in `2841205f7`).
- Reported: the threat field's gap marking reads the enemy trait linkage, which `EnemyThreatField.ReadSet` does not include. No score effect was found.

**Why it exists.** Read sets were written next to each builder to keep the side cache ignorant of internals (good ownership), but the builder and its read set are two hand-synchronized lists.

**Proposal.**
- (a) **Verification mode (do first).** A flag on `EnemyDecisionSettings` or a compile symbol (`UNITY_EDITOR || DEVELOPMENT_BUILD`) that, on every side-cache hit in `EnemyDecisionContext.ForecastSteps` / `ThreatSteps`, also builds the structure fresh and compares. On mismatch, throw with the structure name and the first differing element. This needs a structural equality or canonical encoding for `StageHazardForecast` and `EnemyThreatField` (none exists today; an encoding similar to the test helper `EnemyActionAssessmentTests.Encode` is enough). Turn it on in the corpus run and in all AI tests.
- (b) **Recorded read sets (optional, after a).** Pass a read recorder into each builder. Every fact the builder reads goes through the recorder, and the read set is the recorded facts and their values. Builder and read set can then no longer drift. Per §3.0 rule 1 the extra plumbing is acceptable. Gate on whether (a) ever catches a real miss; if not, (a) alone may be enough.
- Fix the reported threat-field gap read when (a) or (b) is in place.

**Change scope.** Edit: `EnemyDecisionContext`, the two builders, a canonical encoder. Understand: what each builder reads. Verify: cache on/off parity and a full run with the mode on.

**Verification.** New tests: a deliberately incomplete read set must make the verification mode throw; the full Core and CoreIntegration run and the corpus pass with the mode on.

### A3. Measurement baseline for enemy phases

**Problem.** A1 should not start without numbers. The tools exist but are not combined into one report.

**Evidence (verified).** `CoreProfiling.Sample(CoreProfileSection.…)` markers (for example `EnemyPreparation`, `AttackEffectBinding`, `TraitRegistryBuild`); `EnemyDecisionDiagnostics` counters (`ExpandedNodes`, `PreviewCalls`, `CapHits`, `RefinedMoves`, `FollowupPreviewCalls`, `GeneratedAttacks`, `GeneratedMoves`); `CombatAdvanceService` slice counters (`PreparationSliceCount`, `LastPreparationLargestAtomTicks`); the corpus `MeasureProductionStages`; existing measurement harnesses `Assets/Tests/EditMode/CoreIntegration/EnemyAdvancePreparationMeasurements.cs` and `Assets/Tests/EditMode/EnemyAiReuseMeasurements.cs` (read these first and extend them rather than writing a new harness).

**Proposal.** Extend `MeasureProductionStages` (or add a sibling) to report, per production stage and faction turn: decisions, actor passes, held-actor re-evaluations, previews, expanded nodes, allocated bytes (`GC.GetAllocatedBytesForCurrentThread`) and elapsed ticks. Write the result to a report file under `docs/superpowers/reports/` so later changes can be compared. Optionally capture one Unity Profiler session on the heaviest stage.

**Verification.** The report itself; no behavior change.

### A4. Minor AI items

- Tuning values live in three places: `EnemyUtilityScorer` constants, `EnemyAiTuning`, `Contracts/Combat/EnemyAi/EnemyDecisionSettings`. They sit close to the scorer, so this is acceptable; consolidate only if a tuning change ever needs edits in two places.
- `EnemySpawnCalculator` and the immediate decision path `EnemyAiPolicy` (used by the first-use rehearsal) have not been reviewed (§9).

## 4. Stage gimmicks

### B1. Hazard target-cell rules differ in five gimmicks

**Problem.** "Which cells a hazard may target or land on" is written separately in five places with different contents, so a cross-cutting rule ("does a platform shield a cell from hazards?") requires reading all five.

**Evidence (reported; re-read before acting).**

| Location | Structures | Walls | Gimmick occupancy | Platforms | Cliffs |
|---|---|---|---|---|---|
| Meteor `MeteorGimmickRule.BlockedCells` (~161–169) | excluded | excluded (entry blocked) | excluded | **not excluded** | — |
| Lava eruption `LavaEruptionGimmickRule` (~55–63) | excluded | excluded (entry blocked) | excluded | excluded | — |
| Lava chain `LavaChainGimmickRule.HardBlockers` (~50–70) | excluded | walls only | excluded (+ designated boss since `2841205f7`) | — | — |
| Rockfall candidates `RockfallGimmickRule` (~107–116, verified) | excluded | excluded (entry blocked) | **not excluded** | not excluded | — |
| White flame `WhiteFlameMovement` `Board` (~289–313) | excluded | own wall check | — | excluded | own check |

**Why it exists.** Each gimmick was designed separately with its own authored behavior; some differences may be intentional.

**Proposal.** First decide the intended policy per column (B1-Q1). Then add one shared predicate module (for example `StageGimmicks/HazardCellRules`) with explicit per-gimmick switches that each rule declares, and route the five sites and their evidence validators through it. Do not unify differences the user wants to keep.

**Change scope.** Edit: five rules and their validators and forecasts. Verify: each gimmick's tests, its publication tests and hazard forecast tests.

**Decision.** B1-Q1: for each column, should all hazards share one behavior? (In particular: may meteors warn on platform cells; may rockfall target gimmick-occupied cells.)
**Answered 2026-11-22:** meteors keep warning on platform cells; rockfall excludes gimmick-occupied cells but still targets platform cells. Applied in §11.

### B2. Boss HP threshold basis differs between chapters

**Problem.** Chapter 1 thresholds use the current `MaxHealth` and hard-coded 70% and 30% (`Stage1BossSchedule.Crossings`, `Stage1BossSchedule.cs:29–36`, verified). Chapter 2 thresholds use the definition's maximum fixed at battle entry and configurable percents (`TailBossThresholds`, `TailBossThresholds.cs:7–13`). If maximum health is ever modified in battle, only chapter 1 thresholds move.

**Proposal.** Decide the basis (B2-Q1), then share one helper (for example extend `TailBossThresholds` into a common `BossHealthThresholds`) and move the chapter 1 percents into its spec.

**Decision.** B2-Q1: should thresholds follow the current maximum or the maximum fixed at battle entry?
**Answered 2026-11-22:** keep both as they are. B2 is not implemented. (Note: the integer formulas are equivalent; only the maximum-health basis differs, and it matters only if maximum health changes during battle.)

### B3. A new turn-end gimmick edits unrelated lists

**Problem.** Adding a gimmick requires edits outside its rule class and registration.

**Evidence (verified).**
- `BufferSystems/Combat/CombatStateBuffer.cs:271–276` (and 281, 309, 513–516) calls each gimmick's evidence validator by name.
- `StageGimmicks/EnvironmentRandomTrace.cs:72–77` `ConsumesUndeclaredRandom` lists gimmick events by type.
- `NexusReinforcementCalculator.AddGimmickCells` (~146–170) names haboob and tornado to keep reinforcements off them.

**Why it exists.** Validators and RNG declarations were added per gimmick as they were built; there was no registration point for them.

**Proposal.** Let each `IStageGimmickRule` (or its registration in `StageGimmickComposition.Create`) declare: its evidence validator, whether and how it consumes environment RNG, and the cells reinforcements must avoid. The Buffer, the RNG trace and the reinforcement calculator iterate the declarations. Keep validators as separate classes (the rule only points to them).

**Change scope.** Edit: the interface, the composition, the three consumers, every rule (one declaration each). Verify: all gimmick publication tests, `EnvironmentRandomTraceTests`, nexus reinforcement tests.

### B4. Unit placement cells are three separate lists

**Problem.** "May a unit be placed on this cell?" is computed separately for reinforcements (`NexusReinforcementCalculator.Candidates`, line 100), summons (`CombatSummonCalculator.Candidates`, line 45) and enemy redeploy (`CombatPlacementCalculator.RedeployEnemies` local `Available`, line 163). `2841205f7` made all three exclude gimmick occupancy, but the shared physical part (board bounds, tail, living units, structures, gimmick occupancy, voluntary-entry terrain) is still copied.

**Proposal.** One predicate for the shared physical occupancy (for example `Domain/Movement/UnitPlacementCells`), with each path adding its own extras explicitly (deployment zones, player adjacency, rails, environment sources, haboob/tornado areas). Player placement preview (`CombatPlacementCalculator` ~25–35) should use it too.

**Verification.** `GimmickOccupancyTests`, nexus reinforcement tests, `CombatCommonCommandTests` redeploy tests, placement tests.

## 5. Stage map and chapter progression

### C1. Chapter continuation rules exist twice (after §1.6)

**Problem.** `ChapterProgressionCoordinator.ContinuationAdmission` (line 294) checks Run state, battle retention, chapter match, selection, boss node, clear and victory directly from the Buffer. `EvaluateContinuation` (252) then calls the pure `ChapterContinuationRules.Evaluate` (`Domain/StageMap/ChapterContinuationRules.cs:11`) with those facts fixed to `true` or equal values. The pure rule's first checks therefore never reject on the real path; only its tests exercise them. Adding a condition in one place does not change the other.

**Proposal.** Make the pure rule the single owner: the coordinator reads the facts and passes their real values; delete the duplicated checks from `ContinuationAdmission` (keep only reading and error mapping). Keep failure reasons identical.

**Verification.** Continuation tests in Core and CoreIntegration; dev chapter navigation tests.

### C2. Enterable-node fingerprint copies the entry inputs (after §1.6)

**Problem.** `StageEntryAvailabilitySource` (`BufferSystems/Stage/StageEntryAvailabilityBuffer.cs`, class at line 54) re-lists the Buffer facts that `ChapterProgressionCoordinator.EvaluateStageEntry` (431) reads. It matches today. A new entry condition must be added in both places; if it is missed, a stale "enterable" list is judged current. Impact is display only (clicks re-evaluate).

**Proposal.** Derive both from one fact-reading function: `EvaluateStageEntry` consumes a facts record, and the fingerprint is that record's equality. Alternatively add a test that fails when the coordinator reads a Buffer member the fingerprint does not include.

### C3. Node kind has three criteria

**Problem.** A node's kind is decided by the detail type (`StageGeneratorSystem.KindOf` → `ChapterStageKind`), the root's `StageType` field, and the `StageType` recorded in `StageProgressData`. In addition, `StageCommandProcessingService.IsRecoveryNode` (line 86) and `EvaluateNodeEntry` (152) hard-code kinds, and `StageMapData.ValidateStageDistribution` (`StageMapData.cs:135`) requires exactly four kinds. Adding a node kind requires understanding all of them.

**Proposal.** One mapping owner from detail type to node kind and entry route; the generator, command processing and validation ask it. Keep `StageType` for View presentation only, derived from the same mapping.

**Verification.** Chapter distribution, stage command and shop/recovery entry tests.

### C4. Unused direct-write entry points

**Problem (reported; verify usages first).** `ChapterProgressionCoordinator.ConfirmStageEntry` (420) writes `SelectStage` directly and `ResolveStage` (455) writes node and map clear directly, bypassing the Buffer prepare→install checks. No production caller was found. `StageStartCatalog`, `GameFlowSnapshot` and `StageMapSnapshot` appear unused.

**Proposal.** Grep the whole repository including `Assets/Tests` and the View. Delete or make internal what is unused; move test callers to the production path.

### C5. Editor tool duplicates map rules (handoff)

**Problem.** The SO-mode stage editor (`Tool/Editor/CombatStageSoChapter.cs`, owned by the View workers) re-implements part of the map generation rules (boss count, kind selection). After `2841205f7` boot also rejects non-combat bosses and maps whose active enhancement rule has only unconfigured stages, so the tool can register maps that boot rejects.

**Proposal.** Handoff note to the tool owners: call the same validation (`StageGeneratorSystem.ValidateMaps` is internal; expose a tool-facing wrapper if needed) instead of copying rules.

## 6. Traits

### D1. Shared trait rules must stay stateless

**Problem.** `TraitRegistry.CreateDefault` shares one rule instance per registration, and `CombatCommandEffects` keeps the registry in a static field for every battle. Today no `ICombatTraitRule` implementation has instance state, but the contract is only stated in a comment in `CombatCommandEffects`; a maintainer editing a rule would not see it.

**Proposal.** State the contract on `Domain/Traits/Rules/ICombatTraitRule.cs` and add a Core test that reflects over every `ICombatTraitRule` implementation and asserts it has no instance fields (including auto-property backing fields). The test fails the moment someone adds state.

### D2. Small trait allocations

- `CombatEffectiveStatsCalculator.CohesionDefenseBonus` creates `new CohesionTraitRule()` on each call (line 99). Use the static/shared rule.
- `CombatCommandEffects.CaptureSteps` builds each trait definition before checking `DeferredCombatFeatures.IsTraitAvailable`. Swap the order.
- Measure with A3-style counters before and after; these are small.

## 7. Test hygiene

### E1. Baseline file line endings

**Problem.** `GimmickSelectionOptimizationTests.SelectionsAndRandomStateMatchOriginalBaseline` compares generated text (LF) with `docs/superpowers/reports/2026-11-18-gimmick-local-optimization-evidence/selection-baseline.txt`, which is checked out with CRLF because `core.autocrlf=true` and `.gitattributes` has no rule for it.

**Proposal.** Add a `.gitattributes` rule (`docs/superpowers/reports/**/*.txt text eol=lf`) and renormalize that file, or normalize line endings inside the test before comparing. Prefer the attribute rule (the data is the issue, not the test).

### E2. SoulEater roster data vs test

**Problem.** `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` expects SoulEater to be obtainable only through acquisition, but `UnitRoster_1` now contains `Unit_SoulEater` (added on the View side for testing, see the View worker's 2026-11-16 notes).

**Decision.** E2-Q1: was SoulEater added to the roster temporarily? If yes, remove it from the asset; if it is intended, update the test.
**Answered 2026-11-22:** on hold until the View worker confirms. The test keeps failing until then.

## 8. Product decisions pending

- P1: Meteor damage is a percentage of maximum health (asset value 60%), so a boss would lose 60% per hit. No boss stage uses meteors today. Decide before enabling meteors on a boss stage.
- P2: Steadfast Will and Stationary Fire status rows (optional, `docs/superpowers/specs/2026-11-21-trait-status-review-design.md`). Armor Breaker direct append stays held per that document.
- P3: B1-Q1, B2-Q1, E2-Q1, A1-Q1 above.

## 9. Areas not yet reviewed

- Gimmicks: bodies of the lava chain, lava eruption, white flame, tail sweep and terrain shatter evidence validators; `TornadoCalculator`, `TornadoGimmickRule`, `RailwayGimmickRule`; `HazardImpact`; `SoundWaveWarning`, `SoundWavePublicationPolicy`; `Stage1Debris*` details. `StageHazardForecast` (761 lines) was only partly read.
- Enemy AI: `EnemySpawnCalculator`, `EnemyAiPolicy`.
- Map/run: shop purchase internals, recovery selection internals, `RunAbandonService`, dev chapter navigation transactions, View click paths.

## 10. Suggested batches

1. **Safe, no decisions:** E1, D1, D2, C4 (after the usage check). Each is a single small change.
2. **SSOT refactors without behavior change:** B3, B4, C3, then C1 and C2 after the parallel work in §1.6 lands.
3. **Decisions first, then implement:** B1, B2, E2, P1.
4. **Enemy AI optimization (follow §3.0):** A2 (a) verification mode → A3 measurement → decide whether A1 is worth doing → A1 step 1 per dominant structure → A2 (b) only if (a) catches real misses or recorded read sets are needed for A1.

Each batch ends with the full Core and CoreIntegration run (§1.2); AI batches also run the corpus with `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`.

## 11. Implementation log: non-AI batch (2026-11-22)

User direction: "do everything except the AI items". Decisions asked first: B1 (meteor keeps platform cells; rockfall excludes gimmick occupancy, keeps platform cells), B2 (keep both, no change), E2 (hold). Confidence for every item below is **code-verified**; run results are in §11.11.

### 11.1 E1 — baseline line endings
- `.gitattributes`: `docs/superpowers/reports/**/*.txt text eol=lf`. Both report baselines (`forecast-baseline.txt`, `selection-baseline.txt`) re-checked out as LF (the index was already LF, so there is no content diff).

### 11.2 D1 — shared trait rules stay stateless
- Contract stated on `Domain/Traits/Rules/ICombatTraitRule.cs`.
- New Core test `Assets/Tests/EditMode/TraitRegistrySharingTests.cs` (+ `.meta`): every concrete `ICombatTraitRule`, `ITraitDefinitionFactory` and `ITraitRuntimeStateFactory` in the Domain and Application assemblies has no instance fields (base types included), and the default registry shares only such instances.

### 11.3 D2 — small trait allocations
- `CombatEffectiveStatsCalculator`: one static `CohesionTraitRule` instead of `new` per call.
- `CombatCommandEffects.CaptureSteps`: availability check before `BuildDefinition` (the registration lookup still comes first, so retired keys still throw).

### 11.4 C4 — direct-write entry points
- Removed `ChapterProgressionCoordinator.ConfirmStageEntry` and `ResolveStage` (interface and class) and the write sinks only they used. No production caller existed; production entries (battle, shop, recovery) record the selection through their own prepare→install transactions. The pure `ChapterProgressionCommands.ResolveStage` used by `PlanStageResolution` stays.
- Test callers: rejection checks now use `PrepareStageEntry` (it was already called inside `ConfirmStageEntry`, so the asserted gate is the same). Setup selections use the new helper `CoreIntegrationTestData.SelectStageForTest` (rules through `PrepareStageEntry`, then a direct test write). Files: `CombatTransitionPublisherTests` (fake), `DevelopmentChapterNavigationTests`, `PlayerSkillUpgradeChanceTests`, `SubTraitShopRetirementTests`, `TraitGrowthStageGateTests`. Asserts that repeated the same `PrepareStageEntry` check were removed.
- Buffer write-sink comments (`CurrentProgressBuffer`, `MapProgressBuffer`, `StageProgressBuffer`) no longer name those entries.
- **Not done (needs its own pass):** unreferenced contract types. `StageStartCatalog`, `GameFlowSnapshot` and `StageMapSnapshot` belong to a larger set of early (2026-09) game-flow contracts referenced only by tests. A grep scan listed about 60 candidates, many of them false positives (nested private types, test-only helpers). Deleting them means deleting or trimming `GameFlowContractTests` and `StageStartCatalogTests`; do it as a separate item with a per-type check.

### 11.5 B1 — hazard target cells (per decision)
- New `StageGimmicks/HazardCellRules.cs` (+ `.meta`): flags `HazardCellBlockers` (living structures, voluntary-blocked terrain, gimmick occupancy, moving platforms) and one `BlockedCells` builder.
- Each hazard declares its combination as a constant next to its rule: meteor = structures + terrain + gimmick (platforms allowed, user decision); lava eruption = all four; rockfall = structures + terrain + gimmick. **Behavior change by decision:** gimmick-occupied cells such as the lava chain head are no longer rockfall candidates. `MeteorGimmickRule.BlockedCells` and `LavaEruptionGimmickRule.BlockedCells` keep their signatures, so their validators and tests are unchanged.
- Lava chain head stops (`HardBlockers`) and white flame movement (`Board`) are movement rules, not target selection, so they stay outside the shared rule (documented on `HazardCellRules`).
- Rockfall warnings are not re-validated against a candidate rule in the Buffer (`CombatChangeEvidenceReader` checks recipients, not candidates), and the forecast reads only warned cells, so no validator change was needed.
- New test `RockfallGimmickTests.GimmickOccupiedCellsAreExcluded` (64 rocks on 8×8 with a chain head → 63 cells, head excluded).

### 11.6 B3 — a new gimmick no longer edits unrelated lists
- New optional declarations in `IStageGimmickRule.cs`: `IStageGimmickPublicationRule` (evidence validator) and `IStageGimmickReinforcementRule` (cells reinforcements avoid). They follow the existing optional-interface pattern (`IStageGimmickEntryRule`, `IAssembledBoardGimmickRule`).
- `StageGimmickComposition.ValidatePublication` and `AddReinforcementAvoidCells` iterate the registered rules. New public entry `StageGimmicks/StageGimmickPublication.cs` (+ `.meta`) for the Buffer.
- The meteor, lava chain, lava eruption and white flame rules point to their existing validators. The haboob and tornado rules own their reinforcement-avoid cells (code moved from `NexusReinforcementCalculator`; tornado keeps its combat-phase check and definition lookup).
- `CombatStateBuffer.PrepareCommand` calls `StageGimmickPublication.Validate` instead of four named validators. The validators now run in registration order (meteor, lava eruption, lava chain, white flame) instead of the old hand order. They are pure checks, so only the first error reported on an invalid transition can differ.
- Kept: `EnvironmentRandomTrace.ConsumesUndeclaredRandom`. It is event-based, its comment already makes it the single source, and new gimmicks are told to declare RNG values in events instead of adding to it. Non-gimmick Buffer validators (fumarole, quicksand, debris, platform, pillar, terrain shatter, tail sweep, sound wave) are not `IStageGimmickRule`s and stay named.

### 11.7 B4 — unit placement cells
- New `Domain/Movement/UnitPlacementCells.cs` (+ `.meta`): `IsPhysicallyOpen` = inside the board, no living structure, not the exposed tail, no gimmick occupancy, no voluntary-blocked terrain. Sources are passed separately because enemy redeploy reads projected structures and environment mid-calculation.
- Callers: player placement preview, enemy redeploy (`Available`), summon candidates, Nexus reinforcement candidates. Each keeps its own unit-occupancy rule and extras: the preview excludes only the actor and does not filter dead units; redeploy and summon use living units; Nexus adds player adjacency, rails, environment sources and avoid cells.
- Behavior is unchanged. For Nexus, voluntary-blocked terrain is a subset of the existing active-terrain-source exclusion (`IsTerrain` requires `Active` and a bound terrain source, and every `StaticTerrainFact` is an excluded initial terrain source).

### 11.8 C3 — node entry routes
- New `CoreSystem/StageSystem/StageNodeRoutes.cs` (+ `.meta`): `IsShop`, `IsRecovery`, `IsRegularCombat` and `IsBossCombat`, for (StageType, map role) and for generated nodes. The node overloads reject key 0, because the start node has no stage and its `StageType` defaults to `Event` (the trap the old `IsRecoveryNode` guarded locally).
- Callers: `StageCommandProcessingService` (recovery dispatch, shop entry), `ShopService` (definition and node checks; the private `ShopMapRole` constant is gone), `RecoveryStageService`, `RecoveryStateProjection`, `DevelopmentNavigationActions` and `ChapterProgressionCoordinator` (boss checks).
- Not changed: generation kinds (`StageGeneratorSystem.KindOf` → `ChapterStageKind`, which separates ordinary and enhancement shops) and `StageMapData.ValidateStageDistribution`.
- Finding: `StageRootData.StageType` is derived from the detail (`StageData.StageType`), not stored separately. The "three criteria" in C3's problem statement are therefore two derivations from the same detail plus the node copy. Duplicate enums `StageType`/`StageMapRole` exist under `DataBaseSystem/Data/InGame/Table/Stage/Enum/` and appear unused (not deleted; report only).

### 11.9 C1 — chapter continuation rules (§1.6 landed in `a53a8c461`)
- `ChapterContinuationRules.Admit(facts)` returns the first admission failure; `Evaluate` calls it first. `ChapterContinuationCommands.Admit` is the Application entry.
- `ChapterProgressionCoordinator.ReadContinuationFacts` reads the real Buffer facts (no more fixed `true` values); `ContinuationAdmission` and `EvaluateContinuation` both use it. Map and node facts are read only when the rule can reach them (current chapter, a selection, the requested boss node), which matches the old read order. Failure order and reasons are unchanged.

### 11.10 C2 — kept as is
- `StageEntryAvailabilitySource` and `EvaluateStageEntry` already point at each other in comments. A shared facts record would have to cross the trait-growth and skill-upgrade availability services, which compute their results from Buffer reads. That is a larger restructuring than the display-only risk justifies. Revisit if a new entry condition is added.

### 11.11 Verification
- First batch run: production code compiled; one test-only compile error (`Does.Not.Contain` on a cell list) fixed.
- Second batch run (Core + CoreIntegration, 2026-11-22): 8,172 tests, 8,148 passed, 23 skipped, **1 failed**: `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` (E2, on hold). E1's `GimmickSelectionOptimizationTests.SelectionsAndRandomStateMatchOriginalBaseline` now passes; the new D1 and B1 tests pass. Unity side files were unchanged after the run. Confidence: **run-verified** for §11.1–§11.9.
