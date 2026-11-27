# Chapter 2 Tail Boss — Pattern UI Facts Plan

**Design:** [pattern UI facts design](../specs/2026-11-22-chapter2-tail-boss-pattern-ui-facts-design.md) (BP1–BP5; Q-BP1–Q-BP6 all A, user 2026-11-22).

**Rules:** One Phase at a time; stop and report at each Phase end. The user commits. Core tests only in `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration`. No View, UI, Factory or asset changes.

**Status:** done (2026-11-22). BP-a: Core + CoreIntegration batch run, only the two baseline failures. BP-b: documents updated; the contract update is not yet sent to the View worker.

## 0. Baseline (2026-11-22, before any change)

Batch run with the editor closed, on the working tree that includes the uncommitted lava chain View changes:

| Assembly | Total | Passed | Failed |
|---|---|---|---|
| ProjectL.Tests.Core | 6,740 | 6,725 | 1 |
| ProjectL.Tests.CoreIntegration | 1,376 | 1,366 | 1 |

Known failures, also failing in the 2026-11-21 23:41 run and outside this work:

- `GimmickSelectionOptimizationTests.SelectionsAndRandomStateMatchOriginalBaseline` — `selection-baseline.txt` reads with CRLF, the output uses LF.
- `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` — a player loadout contains `Unit_SoulEater`.

Compile: no errors.

## 1. Decisions made in this plan (TP)

| ID | Decision |
|---|---|
| TP-1 | Facts constructors are `internal`; `TailBossPresentation` builds the facts from the pinned spec. View cannot construct them. |
| TP-2 | `TailBossPresentation.Read` throws `ArgumentOutOfRangeException` when `maximumHealth <= 0`. |
| TP-3 | `TailSweepPatternFacts.Thresholds` keeps spec order (descending percent). |
| TP-4 | The new threshold test also compares `TailBossThresholds.IsCrossed` with the old inline formula over a value grid, so the refactor is proven identical. |
| TP-5 | The View handoff channel is the presentation contract document. CLAUDE.md (View worker's file) is not edited. |

## 2. Phase BP-a — Core facts

Core path prefix: `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/`.

| Task | File | Change |
|---|---|---|
| T1 | `Contracts/Combat/BossPatternKey.cs` (new) | `public enum BossPatternKey { None = 0, TerrainShatter = 10, TailSweep = 20 }`, numbers never reused. |
| T2 | `Application/Combat/BossPatternFacts.cs` (new) | Public abstract `BossPatternFacts` (`Key`); sealed `TerrainShatterPatternFacts` (`CenterDamage`, `SurroundingFireDamage`, `FriendlyFire`), `TailSweepPatternFacts` (`Damage`, `Radius`, `PushDistance`, `FriendlyFire`, `Thresholds`), `TailSweepThreshold` (`Percent`, `Health`, `Consumed`). Internal constructors from `TailBossPatternSpec` (+ maximum HP and consumed mask for the sweep). |
| T3 | `Application/Combat/TailBossThresholds.cs` (new, internal static) | `HealthAt(maximum, percent) = (int)((long)maximum * percent / 100)`; `IsCrossed(before, after, maximum, percent) = before > HealthAt && after <= HealthAt`. |
| T4 | `Application/Combat/TailBossPatternCalculator.cs:230-241` | `CrossedThresholds` loops the spec and calls `TailBossThresholds.IsCrossed`. Signature unchanged; callers `TailSweepEvidenceValidator.cs:61`, `TerrainShatterEvidenceValidator.cs:80,108` unchanged. Keep the "HP did not drop → unchanged mask" early return. |
| T5 | `Application/Combat/TailBossPresentation.cs` | Add `IReadOnlyList<BossPatternFacts> Patterns` (TerrainShatter, TailSweep). Remove `ConsumedThresholdPercents`. `Read(state, spec, boss, maximumHealth)` (TP-2). |
| T6 | `BufferSystems/Combat/CombatStateData.cs:34-40` | Pass `TailBossDefinition.MaxHealth`. The constructor at `:91-93` already guarantees a definition whenever a tail pattern exists. |
| T7 | `Tests/EditMode/CoreIntegration/TailBossPatternPublicationTests.cs:155` | Replace `armed.ConsumedThresholdPercents` with the 80% entry of the sweep facts' `Thresholds` and assert `Consumed`. Same meaning. |
| T8 | `Tests/EditMode/TailBossThresholdsTests.cs` (new, ProjectL.Tests.Core) | `HealthAt`: (1000, 80) → 800, (999, 50) → 499, (20, 10) → 2, (1, 99) → 0. `IsCrossed`: before = threshold → false; after = threshold → true; HP rising → false. TP-4 grid: max 1–60, percents 99/80/50/30/10/1, before/after 0–max, equal to `before*100 > max*p && after*100 <= max*p`. |
| T9 | `TailBossPatternPublicationTests.cs` (new case) | Open the existing fixture with `bossHealth: 20` and assert before any damage: `Patterns` order and keys; shatter 10/5/false; sweep 8/6/2/false; thresholds 80/50/30/10 with HP 16/10/6/2, none consumed. |

New `.cs` files get their `.meta` from Unity on the next import (the batch run does this). Commit each `.meta` with its file.

**Verify (batch, editor closed):** Core + CoreIntegration. Expected: the two baseline failures only. Watch `TailBoss*`, `TailSweep*`, `TerrainShatter*`, `TailBossThresholdsTests`. Revert FMOD catalog/cache and font side effects after the run.

## 3. Phase BP-b — Documents

| Task | File | Change |
|---|---|---|
| D1 | `docs/superpowers/handoffs/2026-11-18-chapter2-tail-boss-presentation-contract.md` | Replace the `PendingSweep, ConsumedThresholdPercents` row; add a "Pattern facts for UI" section (fields, base-damage note, threshold HP basis); add the design §5 View proposal. Not sent. |
| D2 | Design doc | §11 implementation note (what differs from the design, if anything). |
| D3 | This plan | Execution record per Phase. |

## 4. Change impact

| Change | Paths to recheck | Tests to rerun | Not affected |
|---|---|---|---|
| T1–T3 new types | none | T8, T9 | everything else |
| T4 threshold refactor | calculator crossing, both evidence validators | `TailBossPatternCalculatorTests`, `TailSweepTests`, `TerrainShatterTests`, `TailBossPatternPublicationTests`, `TerrainShatterLandingPublicationTests` | Chapter 1 boss, roar, other gimmicks |
| T5–T6 presentation | Buffer read call | `TailBossPatternPublicationTests` | field overlay fields, events, Buffer publication checks |

`ContractShapeGuardTests` lists `CombatCommandState` members only; `TailBossPresentation` is not guarded, so no guard change.

## 5. Execution record

### 5.1 BP-a — done (2026-11-22, user "BP-a 진행")

**Code (as planned, T1–T9):**

- New: `Contracts/Combat/BossPatternKey.cs`, `Application/Combat/BossPatternFacts.cs` (`BossPatternFacts` with a `private protected` constructor, `TerrainShatterPatternFacts`, `TailSweepPatternFacts`, `TailSweepThreshold`), `Application/Combat/TailBossThresholds.cs`.
- `TailBossPatternCalculator.CrossedThresholds` now reads `int` HP and calls `TailBossThresholds.IsCrossed`; the "HP did not drop" early return stays.
- `TailBossPresentation`: `Patterns` added, `ConsumedThresholdPercents` removed, `Read(…, maximumHealth)`. The `maximumHealth <= 0` check lives in the `TailSweepPatternFacts` constructor, which `Read` always builds, so TP-2 holds with one check.
- `CombatStateData.ReadTailBossPresentation` passes `TailBossDefinition.MaxHealth`.
- Tests: `TailBossPatternPublicationTests` line for the 80% threshold (same meaning) and new case `PresentationPublishesPatternFactsFromThePinnedSpecAndDefinitionMaximum` (boss max HP 15, so 50/30/10% check the floor: 12/7/4/1); new `Tests/EditMode/TailBossThresholdsTests.cs` (5 + 5 cases and the TP-4 grid). The grid reports only on mismatch to stay fast.
- New files are CRLF like their neighbours. Unity created the four `.meta` files in the batch run (`BossPatternKey`, `BossPatternFacts`, `TailBossThresholds`, `TailBossThresholdsTests`); commit them with their files.

**Differences from the plan:** T9 uses max HP 15 instead of 20 to cover non-integer shares.

**Verification (batch, editor closed):** compile OK.

| Assembly | Total | Passed | Failed |
|---|---|---|---|
| ProjectL.Tests.Core | 6,751 (+11) | 6,736 | 1 |
| ProjectL.Tests.CoreIntegration | 1,377 (+1) | 1,367 | 1 |

Failures are the two baseline ones (§0). All 199 `TailBoss*`/`TailSweep*`/`TerrainShatter*` cases pass, including the new ones. FMOD catalog/cache, font and render texture side effects were restored to their pre-run contents.

**Commit set (user):** the four new files with their four `.meta` files, plus the four changed files (calculator, presentation, `CombatStateData.cs`, publication test). The design and this plan can go in the same commit.

### 5.2 BP-b — done (2026-11-22, user "BP-b 진행")

- D1 `handoffs/2026-11-18-chapter2-tail-boss-presentation-contract.md`: top update note; read table row `PendingSweep, ConsumedThresholdPercents` split into `PendingSweep` and `Patterns`; new section "Pattern facts for UI" (types and fields, base damage, friendly fire, threshold HP rule, consumption, what is not published, the four-point UI proposal); one bullet under "View integration before activation"; one Unity acceptance check for UnitInfo. Not sent.
- D2 design: status line and §11 implementation notes.
- D3 this record.
- No code change in BP-b. Not edited: CLAUDE.md (TP-5), the 2026-11-18 tail boss plan. BP-b documents can follow separately.
