# D2 Hazard Forecast Rule Impact — Task Plan

> **For agentic workers:** this plan is written for a different session than the one that wrote it. Read the whole plan and the [design](../specs/2026-11-17-hazard-forecast-rule-impact-design.md) before editing. Steps use checkboxes (`- [ ]`). **Stop and report at the end of every Phase.** A Phase report is not permission to start the next Phase.

**Goal:** Remove every gimmick-specific field and branch from the enemy AI hazard forecast (`StageHazardForecast`). Each gimmick rule supplies its forecast meaning through one small impact contract. AI behavior must stay identical.

**Architecture:** Gimmick rules keep enumerating `HazardCellFact` values. Each fact carries an optional `IHazardImpact` (what happens to an occupant) and an optional `HazardDesignation` (targeting constraint). The builder routes facts by timing and contract only. The evaluator keeps the shared accumulation policy (order, cutoffs, known versus possible, binds, position loss).

**Tech stack:** Unity 6000.0.73f1, C#, NUnit EditMode, assemblies `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration`. No new dependencies.

**Decisions (2026-11-17, user: "권장안대로"):** Q-D2-1 A (all six gimmicks), Q-D2-2 A (behavior object per rule), Q-D2-3 A (designation channel; delete unused Haboob fields), Q-D2-4 A (per-rule freshness tokens), Q-D2-5 A (frozen characterization plus decision parity), Q-D2-6 A (before Phase 4 Eruption, after the precondition).

**Baseline when this plan was written:** HEAD `0ee403e44` (after `c4f607b84` code-review follow-ups and `753299ef9` Thorn Bomb, which also contain today's enemy AI fixes: the chain `Cell.HasValue` guard and the engagement-field gimmick occupancy). Working tree clean except an unrelated FMOD catalog asset. The last verified run (2026-11-17 19:04, batch) was on the same content before those commits: `ProjectL.Tests.Core` 6,131 total / 6,120 passed / 0 failed / 11 skipped; `ProjectL.Tests.CoreIntegration` 1,192 / 1,184 / 0 / 8. Phase D2-0 re-measures on the tree you start from.

## Global constraints

- **The user commits and pushes.** Never commit, push, stash, reset, or check out files. Ask before any git operation that changes the working tree.
- **Other sessions may have uncommitted work in the tree** (for example FMOD and asset changes). Do not edit, format, or revert any file outside the file map below.
- **Identical behavior.** No change to any `HazardExposure` value, `EntryGaps` answer, `CanDesignateAt` answer, or enemy decision for a valid input, and every input that throws today must still throw (design section 1). If an existing test's expected value would have to change, stop and ask. The only allowed edits to existing tests are the three helper edits in Task B6, the visibility change in Task A1, and the compile-only interface member added to two test fakes in Task C1.1. New tests: the characterization file (A1) and the two guard cases (A2).
- Core files only. No View, Buffer, Framework, Factory, scene, prefab, or asset change. No View tests.
- Code style: block namespaces, Allman braces, 4 spaces, LF, UTF-8, `sealed` by default, explicit access modifiers, `_camelCase` private fields. **Code comments and XML docs in Korean.** This plan and the design stay English.
- New `.cs` files need a `.meta`. Use the two-line form already used in this folder, with a fresh GUID from `[guid]::NewGuid().ToString('N')`. Before saving, check that the GUID does not already appear under `Assets/`:

  ```text
  fileFormatVersion: 2
  guid: <32 lowercase hex>
  ```

- Inside `ProjectL.Systems.DataBaseSystem.Data.InGame` code, use `System.Enum.IsDefined` (namespace clash). This does not apply to the CoreCaculator files edited here.
- **How to run tests.** Check that no Unity process is running (`Get-Process -Name Unity`). If none, run in the background and wait for completion:

  ```powershell
  & "C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Unity.exe" -batchmode -projectPath D:\Github_LocalFile\Project_L -runTests -testPlatform EditMode -assemblyNames "ProjectL.Tests.Core;ProjectL.Tests.CoreIntegration" -testResults <scratch>\d2-results.xml -logFile <scratch>\d2-log.txt
  ```

  Exit code 0 means all passed, and 2 means some failed. Parse with PowerShell `[xml]` and `SelectNodes("//test-case[@result='Failed']")`. The batch run also overwrites `C:\Users\hyeon2-400\AppData\LocalLow\DefaultCompany\Project_L_v2\TestResults.xml`, so copy that file aside first if it is needed. If Unity is open, ask the user to run the two assemblies in the Test Runner and then read that `TestResults.xml` (check its write time). To pass an environment variable to a batch run, set it in the same PowerShell session before starting Unity (`$env:NAME = 'value'`).
- Do not run MSBuild. Compile checks come from the Unity run.

## File map

| Prefix | Directory |
|---|---|
| `C/` | `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/` |
| `G/` | `C/Application/Combat/StageGimmicks/` |
| `T/` | `Assets/Tests/EditMode/` |
| `R/` | `docs/superpowers/reports/2026-11-17-hazard-forecast-d2-evidence/` (new) |

| File | Phase | Change |
|---|---|---|
| `T/HazardForecastCharacterizationTests.cs` (+ `.meta`) | A | New characterization capture and compare |
| `T/EnemyCombinedHazardAssessmentTests.cs` | A | `private` → `internal` on `Tornado()`, `Haboob()`, `Input(...)`, `WithStorm(...)` only |
| `R/forecast-baseline.txt` | A | Created by the capture run |
| `G/HazardImpact.cs` (+ `.meta`) | B | New contract types |
| `G/StageHazardForecast.cs` | B, C | Fact shape, builder, evaluator, `CanDesignateAt`, `EntryGaps`; `ReadSet` in C |
| `G/TornadoGimmickRule.cs`, `RailwayGimmickRule.cs`, `HaboobGimmickRule.cs`, `RockfallGimmickRule.cs`, `MeteorGimmickRule.cs`, `LavaChainGimmickRule.cs` | B, C | Fact construction and nested impacts; `CaptureForecastReads` in C |
| `G/IStageGimmickRule.cs`, `G/StageGimmickComposition.cs` | C | Freshness token member and collection |
| `T/NewGimmickBoundaryTests.cs` (`BoundaryProbe`), `T/StageGimmickProgressionTests.cs` (`ObservingRule`) | C | Add `CaptureForecastReads` returning `null` (compile only; both fakes implement `IStageGimmickRule`) |
| `T/EnemyHazardForecastTests.cs` | A, B | Two guard cases (Task A2); `EncodeFacts` edit (Task B6) |
| `T/MeteorGimmickTests.cs`, `T/CoreIntegration/EnemyStageBehaviorCorpus.cs` | B | Field-reading helper edits (Task B6) |
| Design, review document, gimmicks plan | C | Execution records |

## Change impact

| What changes | Paths to re-check | Tests to run | No need to re-check |
|---|---|---|---|
| Fact shape, builder, evaluator (B) | All `StageHazardForecast` consumers: `EnemyActionCandidates`, `EnemyDecisionSession`, `EnemyDecisionContext`, side cache | Characterization compare, `EnemyDecisionReuseParityTests`, `EnemyHazardForecastTests`, `EnemyCombinedHazardAssessmentTests`, `EnemyForecastBindDecisionTests`, `EnemyDecisionSideCacheTests`, `EnemyActionCandidateTests`, `EnemyExchangeModelTests`, `EnemyEngagementFieldTests`, full Core and CoreIntegration | Gimmick runtime (`TryAdvance`), evidence validators, Buffer, View: `EnumerateForecast` is their only edited member and runtime never calls it |
| Six rules' `EnumerateForecast` (B) | The same as above | Each gimmick's tests (`LavaChainGimmickTests`, `MeteorGimmickTests`, `RockfallPublicationTests`, `TornadoGimmick*Tests`, `StageGimmickProgressionTests`, `NewGimmickBoundaryTests`) | Rule boundary behavior, RNG, state |
| `ReadSet` tokens (C) | `EnemyDecisionSideCache` hit and miss behavior | `EnemyDecisionSideCacheTests`, `LavaChainGimmickTests.ForecastPreservesPathOrderAndInvalidatesAfterNewBlocker`, corpus cached runs, decision parity | Forecast contents |

## Phase D2-0 — Preconditions (no edits)

- [ ] **0.1** Run `git status --short` and `git log --oneline -5` and record both in the Phase report. Confirm that no file in the file map has uncommitted edits (`git diff --stat -- <paths>`). If one does, it belongs to another session: stop and ask. `G/StageHazardForecast.cs` at `0ee403e44` already contains the chain branch guard `fact.Key == StageGimmickKey.LavaChain && fact.Cell.HasValue`. Phase B replaces that whole branch.
- [ ] **0.2** Confirm that the frozen decision references `docs/superpowers/reports/2026-11-13-enemy-ai-reuse-evidence/baseline-default.json` and `baseline-current-tuning.json` have no uncommitted edits. If they do, **ask the user** which version is the reference. Do not touch them yourself. Phase B relies on `EnemyDecisionReuseParityTests.FrozenDecisionsAndResultsMatch` passing on the pre-D2 code against that reference.
- [ ] **0.3** Run both assemblies on the current tree. Record the totals. They must have 0 failures, including `EnemyDecisionReuseParityTests`. If anything fails, stop and report. Do not start D2 on a red baseline.
- [ ] **0.4 Gate:** report git status, the reference decision, and the counts. Stop.

## Phase D2-a — Characterization capture (test code only)

### Task A1 — Write `T/HazardForecastCharacterizationTests.cs`

**Purpose:** record the forecast's observable answers on the current code in a form that does not depend on `HazardCellFact`'s fields. After Phase B, the same test proves equality.

**Class:** `public sealed class HazardForecastCharacterizationTests` in namespace `ProjectL.Tests.Core`. Use the same `using` set as `EnemyHazardForecastTests.cs`, plus `System.IO`, `System.Text`, and `System.Collections.Generic`.

**Constants:**

```csharp
private const string CaptureVariable = "PROJECTL_HAZARD_FORECAST_CAPTURE";
private const string CaptureMode = "d2-baseline";
private const string ReferencePath = "docs/superpowers/reports/2026-11-17-hazard-forecast-d2-evidence/forecast-baseline.txt";
private static string DumpDirectory(string mode) => Path.Combine(Path.GetTempPath(), "ProjectL-D2-Forecast", mode);
```

The relative path works because Unity runs EditMode tests with the project root as the working directory. `EnemyDecisionReuseParityTests` uses the same convention.

**Tests:**

1. `[Test, Explicit("Creates the frozen D2 forecast reference.")] public void CaptureBaseline()`:
   - If `Environment.GetEnvironmentVariable(CaptureVariable) != CaptureMode`, call `Assert.Ignore(...)`.
   - `Assert.That(File.Exists(ReferencePath), Is.False, "기존 동결 기준을 덮어쓰지 않습니다.")`.
   - Create the folders first: `Directory.CreateDirectory(Path.GetDirectoryName(ReferencePath))` and `Directory.CreateDirectory(DumpDirectory("baseline"))`. `ForecastMatchesFrozenBaseline` likewise creates `DumpDirectory("current")` before writing.
   - For each scenario, build its text with `Record(scenario)` (below), write the dump to `DumpDirectory("baseline")/<id>.txt`, and append `id\tlineCount\tsha256` to the reference.
   - Create the reference with `FileMode.CreateNew`, UTF-8 without BOM, `\n` newlines. The first line is `schema 1`.
2. `[Test] public void ForecastMatchesFrozenBaseline()`:
   - If the reference is missing, fail with "D2-a capture has not been run."
   - Compute `var actual = Scenarios().Select(s => (s.Id, Record(s))).ToArray()`, writing each dump to `DumpDirectory("current")/<id>.txt`.
   - Call `var mismatches = Compare(File.ReadAllLines(ReferencePath), actual)`, then `Assert.That(mismatches, Is.Empty, Describe(mismatches))`.
3. `[Test] public void ComparisonReportsChangedScenario()`. This proves the comparison can fail without touching the frozen file. Build an in-memory reference from two tiny synthetic serializations (for example `("X1", "L 1")` and `("X2", "L 2")`). Change the hash of `X2`, call `Compare`, and assert that the result contains exactly `X2`. Also assert that a reference whose ids are in a different order is reported as an order mismatch.

Helpers (private static):
- `IReadOnlyList<string> Compare(string[] reference, IReadOnlyList<(string Id, string Text)> actual)`. The first reference line must be `schema 1`, and the remaining lines are `id\tlineCount\tsha256`. Report a scenario-list or order difference as the single entry `"<order>"`. Otherwise report the ids whose line count or hash differ.
- `string Describe(IReadOnlyList<string> mismatches)`. Names the ids. For the first id, if `DumpDirectory("baseline")/<id>.txt` and `DumpDirectory("current")/<id>.txt` both exist, it also prints the first differing line number and both lines.
- Hash with `EnemyAiBenchmarkFixtures.Hash`. Count lines as the number of `\n`-separated lines.

**`Record(scenario)`** returns one string per scenario, with lines joined by `\n`. This is plain text written by this test. Do not use the reflective `AttackPreviewParityTests.Serialize`.

Let `forecast` be the result of building `new StageHazardForecast.Builder(input)` with `EnemyHazardForecastTests.Finish`. Let `current = input.State.Turn.CompletedControllerTurnCount`. Format cells as `x:y`, and absent values as `-`. Gaps are written as `(int)gaps`.

1. `L <LastBoundaryCount>`
2. For each fact in order, `F <index> <Id.Value> <Key> <BoundaryCount> <cell> <gaps>`. Do not write any other fact field.
3. Let `units` be the living field characters (`Area == Field && !Health.IsDead`), ordered by `EntityId`. Let `cells` be `CellsFor(scenario, input, forecast)`, defined below, in row-major order (y, then x).
4. For each unit and each cell: `E <unit> <cell> <exposure>`, where exposure is `forecast.Evaluate(unit, Array.Empty<CellCoord>(), cell)` written as `known possible bind possibleBind additional(0|1) gaps [evidence]`. Evidence is `id/key/boundary/cell` items joined by `;`, in the returned order.
5. For each unit with an anchor, each direction in Right, Up, Left, Down, and each length 1-3 whose cells all stay inside the board: build the path `anchor, anchor+d, ..., anchor+k*d`. Write `P <unit> <direction> <k> <exposure>` from `forecast.Evaluate(unit, path, path[^1])`.
6. For each unit and each cell: `G <unit> <cell> <(int)forecast.EntryGaps(unit, cell)>`.
7. Let attackers be the enemy units' anchors and primaries the player units' occupied cells. For each attacker, primary, and boundary `b` from `current` to `LastBoundaryCount`: `D <attacker> <primary> <b> <null|true|false>` from `forecast.CanDesignateAt(attacker, primary, b)`.

`CellsFor`: the full board for every targeted scenario and for benchmark seed 1. For other benchmark seeds, use the cells within Chebyshev distance 2 of any unit's occupied cell, plus every fact cell inside the board. These rules are fixed in the test so that capture and compare use the same cells.

**Scenarios** (ids are stable; the list order is the file order):

Benchmark: for each `id` in `EnemyAiBenchmarkFixtures.Ids` and each `seed` in `Seeds`: id `B-<id>-<seed>`, input `EnemyAiBenchmarkFixtures.Build(id, seed)`. These cover Railway, Rockfall, Tornado, and Haboob.

Targeted (8x8 board, enemy controller turn, completed count 4, from `EnemyHazardForecastTests.Input`). Write each builder as a private static method in the new file. Copy the construction from the named existing test exactly.

| Id | Construction |
|---|---|
| `T01-legacy-registry` | The input from `EnemyHazardForecastTests.ForecastUsesRegistryOrderAndKeepsUnpublishedHazardsUncertain`: Rockfall, Haboob (anchor 3,3), Railway(5,2), Tornado (member 71, center 2,2, side 1), `warning: true` |
| `T02-main-death-cutoff` | The input from `MainDeathElsewhereStopsLaterActorHazards`, up to the `boundary` line (the forecast input, not `boundary`) |
| `T03-railway-batch` | The input from `SameRailwayBatchKeepsActorDeathBeforeTerminalStop` |
| `T04-rockfall-bind-disarm` | The input from `PredictedBindCombinesWithDisarmToMarkUncoveredHorizon` |
| `T05-tornado-railway` | `EnemyCombinedHazardAssessmentTests.Input(Tornado(), new RailwayGimmickSpec(5, 2))` |
| `T06-tornado-railway-immune` | T05 with the immune `Unit_Demon` profile copied from `EnemyCombinedHazardAssessmentTests.ImmuneActorDoesNotReceiveThrowRisk` (`behavior: new UnitBehaviorSpec(true, true, true)`) |
| `T07-tornado-haboob` | `EnemyCombinedHazardAssessmentTests.Input(Tornado(), Haboob())` |
| `T08-meteor` | Definitions `{ new MeteorGimmickSpec(4, 2, 2, 4, 3, 60, 3, 4) }`. Replace state `Id 1` with `new MeteorGimmickState(id, 6, new[] { new MeteorFootprint(6, 1, Square(0, 0)), new MeteorFootprint(6, 2, Square(5, 5)) }, new[] { new MeteorFlameArea(new MeteorFootprint(4, 1, Square(0, 5)), 8) })`, where `Square(x, y)` is the 3x3 block at that origin, row-major |
| `T09-chain-unwarned` | Definitions `{ new LavaChainGimmickSpec(new CellCoord(6, 0), 3, 1, 1) }`. Keep the initialized state (next warning at 6, not warning) |
| `T10-chain-warned` | T09 with state `new LavaChainGimmickState(new StageGimmickId(1), new CellCoord(6, 0), 5, true, new CellCoord(0, 1))` |
| `T11-chain-warned-wall` | T10 passed through `LavaChainGimmickTests.Walls(input, new CellCoord(6, 3))` |
| `T12-rockfall-meteor-chain` | Definitions `{ new RockfallGimmickSpec(), <T08 spec>, <T09 spec> }`, `warning: true`. Replace state `Id 2` with T08's meteor state (using `new StageGimmickId(2)`). Keep the chain state initialized (Id 3) |

For every targeted scenario, call `input.State.Gimmicks.ValidateDefinitions(input.Battle.GimmickDefinitions, width, height)` after the state replacement. If it throws, the fixture is wrong: fix the fixture, never the production code.

- [ ] **A1.1** Make the four helpers in `EnemyCombinedHazardAssessmentTests` `internal` (visibility only).
- [ ] **A1.2** Write the test file and its `.meta`.
- [ ] **A1.3** Run once without the capture variable. Expect `ForecastMatchesFrozenBaseline` to fail with "capture has not been run", `CaptureBaseline` to be ignored, and `ComparisonReportsChangedScenario` to pass. Everything else must stay green.
- [ ] **A1.4** Capture: set `$env:PROJECTL_HAZARD_FORECAST_CAPTURE = 'd2-baseline'` in the PowerShell session, then run the batch command with `-assemblyNames "ProjectL.Tests.Core"` and an added `-testFilter "ProjectL.Tests.Core.HazardForecastCharacterizationTests.CaptureBaseline"` (the full test name, so the explicit test is selected). If the result XML shows the test as skipped or explicit-not-run, ask the user to open the Test Runner, select only `CaptureBaseline`, and run it with the variable set for the editor process. Do not remove `Explicit` to work around it. Confirm that `R/forecast-baseline.txt` exists with `schema 1` plus 67 scenario lines (55 benchmark + 12 targeted), and that the dumps exist in `%TEMP%\ProjectL-D2-Forecast\baseline\`.
- [ ] **A1.5** Clear the variable and run both assemblies. `ForecastMatchesFrozenBaseline` must pass. Record its duration from the XML. If it exceeds 120 s, report it, and do not change `CellsFor` without asking.
- [ ] **A1.6** Sanity check that the dumps carry meaning: open `%TEMP%\ProjectL-D2-Forecast\baseline\T12-rockfall-meteor-chain.txt`. Confirm that, for the same unit, an `E` line on a Meteor footprint cell (for example `0:0`) shows a larger `possible` than one on a safe cell (for example `3:1`), and that the Rockfall cell `1:3` shows a positive `known`. Quote the three lines in the report. If the safe cell shows `possible` equal to full health, the earlier chain fix is missing from the tree: stop and report.

### Task A2 — Guard cases that must hold before and after D2

Add two tests to `T/EnemyHazardForecastTests.cs`. They pass on today's code, because the builder whitelist throws. After Phase B they must still pass, because the Meteor and Chain rules throw instead (design section 5.4).

- `MeteorScheduleAtCurrentBoundaryIsRejected`: use T08's definitions (`Input(new StageGimmickSpec[] { new MeteorGimmickSpec(4, 2, 2, 4, 3, 60, 3, 4) })`). Replace the state with `new MeteorGimmickState(new StageGimmickId(1), 4, new[] { new MeteorFootprint(4, 1, <3x3 at 0,0>), new MeteorFootprint(4, 2, <3x3 at 5,5>) }, Array.Empty<MeteorFlameArea>())`. It is valid for the definition except for its timing. The completed count is 4. Assert that finishing `new StageHazardForecast.Builder(input)` with `Finish` throws `InvalidOperationException`.
- `WarnedChainAtCurrentBoundaryIsRejected`: use T09's definitions and replace the state with `new LavaChainGimmickState(new StageGimmickId(1), new CellCoord(6, 0), 4, true, new CellCoord(0, 1))`. Assert the same throw.
- Do not assert the message text. The thrower moves from the builder to the rule.

- [ ] **A2.1** Write the two tests.
- [ ] **A2.2** Run both assemblies. Both new tests must pass on the unchanged production code.

- [ ] **Phase A gate:** report the new files, the counts, and the test duration. Ask the user to commit Phase A (characterization test file and `.meta`, `R/forecast-baseline.txt`, the visibility edit, the two guard cases) before Phase B. The pre-D2 code must stay reachable for diagnosing mismatches. Stop.

## Phase D2-b — Contract and migration

### Task B1 — Create `G/HazardImpact.cs`

All types `internal`. Write Korean XML docs that state each member's meaning, as in the design section 5.2.

```csharp
internal interface IHazardImpact
{
    bool AppliesWhenPositionUnknown { get; }
    HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor);
}

internal readonly struct HazardImpactContext
{
    internal CombatCommandInput Input { get; }
    internal Owner EndedSide { get; }
    internal HazardImpactContext(CombatCommandInput input, Owner endedSide) { Input = input ?? throw new ArgumentNullException(nameof(input)); EndedSide = endedSide; }
}

internal enum HazardHealthLossKind { None = 0, Remaining = 1, Amount = 2 }

internal readonly struct HazardHealthLoss
{
    internal HazardHealthLossKind Kind { get; }
    internal int Amount { get; }
    private HazardHealthLoss(HazardHealthLossKind kind, int amount) { Kind = kind; Amount = amount; }
    internal static HazardHealthLoss None => default;
    internal static HazardHealthLoss Remaining => new HazardHealthLoss(HazardHealthLossKind.Remaining, 0);
    internal static HazardHealthLoss Of(int amount) => amount >= 0
        ? new HazardHealthLoss(HazardHealthLossKind.Amount, amount) : throw new ArgumentOutOfRangeException(nameof(amount));
}

internal readonly struct HazardImpactOutcome
{
    internal bool Applies { get; }
    internal bool Displaces { get; }
    internal HazardHealthLoss Loss { get; }
    internal bool LossCanBeKnown { get; }
    internal int BindEndCount { get; }
    private HazardImpactOutcome(bool applies, bool displaces, HazardHealthLoss loss, bool known, int bind) { ... }
    internal static HazardImpactOutcome Ignored => default;                                   // Applies false
    internal static HazardImpactOutcome Observed => new HazardImpactOutcome(true, false, HazardHealthLoss.None, false, 0);
    internal static HazardImpactOutcome Displacement => new HazardImpactOutcome(true, true, HazardHealthLoss.None, false, 0);
    internal static HazardImpactOutcome Damage(HazardHealthLoss loss, bool lossCanBeKnown, int bindEndCount = 0) =>
        loss.Kind == HazardHealthLossKind.None || bindEndCount < 0 ? throw new ArgumentException(nameof(loss))
            : new HazardImpactOutcome(true, false, loss, lossCanBeKnown, bindEndCount);
}

internal abstract class HazardDesignation
{
    internal static HazardDesignation Unknown { get; } = new UnknownDesignation();
    internal abstract bool CanDesignate(CellCoord attacker, CellCoord primary);
    private sealed class UnknownDesignation : HazardDesignation
    {
        internal override bool CanDesignate(CellCoord attacker, CellCoord primary) =>
            throw new InvalidOperationException("알 수 없는 지정 제약은 판정하지 않습니다.");
    }
}
```

**Important:** `HazardHealthLoss.Of(0)` is not `None`. A zero-percent Rockfall still applies its bind, and a zero-percent Meteor still goes through the damage path. This preserves the current behavior, where any Rockfall or Meteor fact enters the damage branch regardless of amount.

- [ ] **B1.1** Write the file and its `.meta`.

### Task B2 — Change `HazardCellFact` (`G/StageHazardForecast.cs`)

Replace the struct with:

```csharp
internal readonly struct HazardCellFact
{
    public StageGimmickId Id { get; }
    public StageGimmickKey Key { get; }
    public long BoundaryCount { get; }
    public CellCoord? Cell { get; }
    public CombatAssessmentGap Gaps { get; }
    public int Site { get; }
    public IHazardImpact Impact { get; }
    public HazardDesignation Designation { get; }
    internal HazardCellFact(StageGimmickId id, StageGimmickKey key, long boundaryCount, CellCoord? cell,
        CombatAssessmentGap gaps = CombatAssessmentGap.None, int site = 0, IHazardImpact impact = null,
        HazardDesignation designation = null)
    { if (site < 0) throw new ArgumentOutOfRangeException(nameof(site)); ... }
}
```

The removed members are `InstantDefeat`, `Rockfall`, `Meteor`, `MeteorFootprint`, `MeteorFlame`, `TornadoSourceId`, `HaboobRegion`, `HaboobPhase`, and `HaboobNextBoundaryCount`.

- [ ] **B2.1** Edit the struct. Expect compile errors in the builder, the evaluator, the six rules, and three tests until B3-B6 finish.

### Task B3 — Builder (`Builder.Prepare`)

Rename the fields `_haboobRegion` → `_designation` (`HazardDesignation`) and `_haboobUnknownAt` → `_designationUnknownAt` (`long?`), together with the constructor parameters and locals.

Validation (replaces the `currentObservation` block):

```csharp
bool atCurrent = fact.BoundaryCount == current;
bool unknownDesignation = ReferenceEquals(fact.Designation, HazardDesignation.Unknown);
if (fact.BoundaryCount < current || atCurrent && !fact.Cell.HasValue || fact.BoundaryCount > last ||
    fact.Cell.HasValue && !input.State.IsInside(fact.Cell.Value) ||
    !fact.Cell.HasValue && fact.Gaps == CombatAssessmentGap.None ||
    fact.Designation != null && (unknownDesignation ? fact.Cell.HasValue : !(atCurrent && fact.Cell.HasValue)))
    throw new InvalidOperationException("예측의 시간·칸·불확실성 근거가 잘못되었습니다.");
```

Routing (replaces the loop body that fills `damageGroups`, `groupEnds`, `entries`, `cells`, and `unknown`):

```csharp
var represented = new HashSet<(StageGimmickId Id, long Boundary, int Site)>();   // declared before the loop
...
var fact = pair.Value;
int index = facts.Count;
facts.Add(fact);
if (fact.Cell.HasValue && fact.Impact != null && fact.Impact.AppliesWhenPositionUnknown &&
    represented.Add((fact.Id, fact.BoundaryCount, fact.Site)))
    damageGroups.Add(index);
groupEnds[(fact.Id, fact.BoundaryCount)] = index;
if (fact.BoundaryCount == current)
{
    if (fact.Impact != null) entries.Add(fact.Cell.Value, index);
    if (fact.Designation != null) designation = fact.Designation;
}
else if (fact.Cell is CellCoord cell)
{
    if (!cells.TryGetValue(cell, out var indices)) cells.Add(cell, indices = new List<int>());
    indices.Add(index);
}
else
{
    if (ReferenceEquals(fact.Designation, HazardDesignation.Unknown)) designationUnknownAt ??= fact.BoundaryCount;
    unknown.Add(index);
}
```

Equivalence notes, which must hold after the rule migration in B5:
- Today the representative is "the first fact of the (Id, Boundary) group, if that fact has a cell" for Railway, Rockfall, and Chain, and the "first footprint cell" for Meteor. Railway, Rockfall, and Chain never emit a no-cell fact before a cell fact in the same (Id, Boundary): Rockfall's cooldown and warning lengths are at least 1 (`RockfallGimmickSpec.cs:21-22`), so its no-cell facts fall on other boundaries. Meteor's footprint cells are distinct and each footprint is emitted with `Cells[0]` first. So the first cell fact per (Id, Boundary, Site) is the same fact. Multi-member Tornado can emit a no-cell fact before cell facts in the same group, but Tornado is never a representative (`AppliesWhenPositionUnknown` false).
- `designationUnknownAt ??=` keeps the earliest boundary. Today's code keeps the last one, but Haboob emits at most one unknown fact (`yield break` follows it), so the two are equal.

- [ ] **B3.1** Apply the validation and routing changes.

### Task B4 — Evaluator, entry, designation

`EntryGaps`:

```csharp
internal CombatAssessmentGap EntryGaps(CharacterCombatFacts actor, CellCoord reachedCell) =>
    TryGetEntry(actor, reachedCell, out int index) && Facts[index].Impact
        .Evaluate(new HazardImpactContext(_input, EndedSideAt(Facts[index].BoundaryCount)), actor).Applies
        ? Facts[index].Gaps : CombatAssessmentGap.None;
```

The path loop in `Evaluate` (`:149-158`):

```csharp
if (!TryGetEntry(actor, path[i], out int index)) continue;
if (Facts[index].Impact.Evaluate(new HazardImpactContext(_input, EndedSideAt(Facts[index].BoundaryCount)), actor).Applies)
{
    entryGaps |= Facts[index].Gaps;
    entry = index;
}
break;
```

Today's code adds the constant `TornadoThrowGaps`. Tornado current facts carry exactly `TornadoThrowGaps`, so `Facts[index].Gaps` is the same value.

`EvaluateFixed` (`:201-250`): remove the local `bool? immune`. Use the loop from design section 5.3 exactly:

```csharp
foreach (var (index, direct) in selected)
{
    if (index > cutoff) break;
    if (!direct && !uncertainPosition) continue;
    var fact = Facts[index];
    var outcome = fact.Impact == null ? HazardImpactOutcome.Observed
        : fact.Impact.Evaluate(new HazardImpactContext(_input, EndedSideAt(fact.BoundaryCount)), actor);
    if (!outcome.Applies) continue;
    gaps |= fact.Gaps;
    evidence.Add(fact);
    if (outcome.Displaces)
    {
        uncertainPosition = true;
        possible = health;
        possibleDeathEnd = Math.Min(possibleDeathEnd, _groupEnds[(fact.Id, fact.BoundaryCount)]);
    }
    if (outcome.Loss.Kind == HazardHealthLossKind.None) continue;
    if (!impacts.Add((fact.Id, fact.BoundaryCount, fact.Site))) continue;
    int loss = outcome.Loss.Kind == HazardHealthLossKind.Remaining ? health - known : outcome.Loss.Amount;
    int duration = outcome.BindEndCount;
    possible = (int)Math.Min(health, (long)possible + loss);
    if (possible == health)
        possibleDeathEnd = Math.Min(possibleDeathEnd, _groupEnds[(fact.Id, fact.BoundaryCount)]);
    if (index > possibleCutoff) gaps |= CombatAssessmentGap.RandomOutcome;
    if (!outcome.LossCanBeKnown || uncertainPosition || index > possibleCutoff || fact.Cell == null ||
        (fact.Gaps & CombatAssessmentGap.RandomOutcome) != 0)
    {
        if (loss < health - known) possibleBind = Math.Max(possibleBind, duration);
        continue;
    }
    known = checked(known + Math.Min(health - known, loss));
    if (known == health)
    {
        deathEnd = _groupEnds[(fact.Id, fact.BoundaryCount)];
        break;
    }
    bind = Math.Max(bind, duration);
}
```

Keep the existing comments that describe the accumulation policy (Korean), and move the per-gimmick comments into the rules. Keep everything else in `EvaluateFixed` (the early returns, entry evidence, `laterOpportunity`, the result construction) unchanged.

`CanDesignateAt`:

```csharp
if (_designationUnknownAt.HasValue && boundaryCount >= _designationUnknownAt.Value) return null;
return _designation == null || _designation.CanDesignate(attacker, primary);
```

`StageHazardForecast.cs` must no longer reference `MeteorGimmickRule`, `RockfallGimmickRule`, `HaboobTargetingRules`, `UnitBehaviorRules`, or `StageGimmickKey.LavaChain`/`Haboob`. Search the file after editing to confirm.

- [ ] **B4.1** Apply the edits. Delete the now-unused `using` lines only if nothing else in the file needs them.

### Task B5 — Migrate the six rules

Implement each impact as a `private sealed class` nested in its rule. Use a shared static instance when the impact has no data, and one instance per enumeration when it captures the spec.

**Railway** (`EnumerateForecast`): `new HazardCellFact(id, Key, count, cell, impact: RailwayImpact.Instance)`.

```csharp
private sealed class RailwayImpact : IHazardImpact
{
    internal static readonly RailwayImpact Instance = new RailwayImpact();
    public bool AppliesWhenPositionUnknown => true;
    public HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor) =>
        HazardImpactOutcome.Damage(HazardHealthLoss.Remaining, lossCanBeKnown: true);
}
```

**Rockfall:** the existing local `long impact = checked(warning + spec.WarningControllerTurns);` is a boundary count. Rename it to `impactBoundary`. Create the impact object once at the top as `var effect = new RockfallImpact(spec);`. Then:
- warned cells: `new HazardCellFact(id, Key, state.NextBoundaryCount, cell, impact: effect)`;
- future warning: unchanged (no impact);
- unknown impact: `new HazardCellFact(id, Key, impactBoundary, null, CombatAssessmentGap.FutureWarning | CombatAssessmentGap.RandomOutcome, impact: effect)`.

The existing guard at the top (`NextBoundaryCount <= current` throws) stays.

```csharp
private sealed class RockfallImpact : IHazardImpact
{
    private readonly RockfallGimmickSpec _spec;
    internal RockfallImpact(RockfallGimmickSpec spec) { _spec = spec ?? throw new ArgumentNullException(nameof(spec)); }
    public bool AppliesWhenPositionUnknown => true;
    public HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor) =>
        HazardImpactOutcome.Damage(HazardHealthLoss.Of(HealthLoss(actor.Health.MaxHealth, _spec)), lossCanBeKnown: true,
            bindEndCount: BindEndCount(actor.Owner, context.EndedSide, _spec));
}
```

**Meteor:** first add the schedule guard at the top of `EnumerateForecast`, before anything is yielded (design section 5.4):

```csharp
if (state.NextBoundaryCount <= input.State.Turn.CompletedControllerTurnCount)
    throw new InvalidOperationException("운석의 예정 경계가 현재 종료 누계보다 뒤여야 합니다.");
```

Then create `var impact = new MeteorImpact(spec);` once. Warned footprint cells: `new HazardCellFact(id, Key, next, cell, CombatAssessmentGap.UnsupportedEffect, site: footprint.Ordinal, impact: impact)`. Flames: `new HazardCellFact(id, Key, input.State.Turn.CompletedControllerTurnCount, cell)` (inert current observation). Future warnings: unchanged.

```csharp
private sealed class MeteorImpact : IHazardImpact
{
    private readonly MeteorGimmickSpec _spec;
    internal MeteorImpact(MeteorGimmickSpec spec) { _spec = spec ?? throw new ArgumentNullException(nameof(spec)); }
    public bool AppliesWhenPositionUnknown => true;
    // 수치 피해 보호와 경고 뒤 지형 변화는 정적 판독으로 확정하지 않으므로 늘 가능한 손실이다.
    public HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor) =>
        HazardImpactOutcome.Damage(HazardHealthLoss.Of(HealthDamage(actor.Health.MaxHealth, _spec)), lossCanBeKnown: false);
}
```

**Lava Chain:** first add the same guard at the top of `EnumerateForecast`, before the `lastBoundaryCount` check:

```csharp
if (state.NextBoundaryCount <= input.State.Turn.CompletedControllerTurnCount)
    throw new InvalidOperationException("사슬의 예정 경계가 현재 종료 누계보다 뒤여야 합니다.");
```

Then the warned path cells: `new HazardCellFact(id, Key, state.NextBoundaryCount, cell, CombatAssessmentGap.UnknownPosition, impact: ContactImpact.Instance)`. The unwarned next-warning fact stays without an impact.

```csharp
private sealed class ContactImpact : IHazardImpact
{
    internal static readonly ContactImpact Instance = new ContactImpact();
    public bool AppliesWhenPositionUnknown => true;
    // 경고 방향만 확정이다. 밀림·지형·재구성은 발동 시점의 위치와 보호 상태에 달린다.
    public HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor) => HazardImpactOutcome.Displacement;
}
```

**Tornado:** `Contact(...)` returns `new HazardCellFact(id, Key, boundary, cell, StageHazardForecast.TornadoThrowGaps, impact: ThrowImpact.Instance)`. `Unpublished(boundary, contact, source)` returns `new HazardCellFact(id, Key, boundary, null, CombatAssessmentGap.FutureWarning | (contact ? StageHazardForecast.TornadoThrowGaps : CombatAssessmentGap.None), impact: contact ? ThrowImpact.Instance : null)`. Drop the now-unused `source` parameters only if nothing else uses them, and keep the `seen`/`unknown` dedup sets as they are.

```csharp
private sealed class ThrowImpact : IHazardImpact
{
    internal static readonly ThrowImpact Instance = new ThrowImpact();
    public bool AppliesWhenPositionUnknown => false;
    public HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor) =>
        UnitBehaviorRules.IsForcedMovementImmune(context.Input, actor) ? HazardImpactOutcome.Ignored : HazardImpactOutcome.Displacement;
}
```

**Haboob:** create `var designation = new RegionDesignation(state.Cells);` once. In `Region(cell)`, set `designation:` only when `boundary == input.State.Turn.CompletedControllerTurnCount`, and drop the removed fields. Use the unknown relocation fact `new HazardCellFact(id, Key, boundary, null, CombatAssessmentGap.FutureWarning, designation: HazardDesignation.Unknown)`.

```csharp
private sealed class RegionDesignation : HazardDesignation
{
    private readonly IReadOnlyList<CellCoord> _region;
    internal RegionDesignation(IReadOnlyList<CellCoord> region) { _region = region ?? throw new ArgumentNullException(nameof(region)); }
    internal override bool CanDesignate(CellCoord attacker, CellCoord primary) => HaboobTargetingRules.CanDesignate(_region, attacker, primary);
}
```

`Region(cell)` uses the loop variable `boundary`. The first loop runs with `boundary == current`, and later loops run at future boundaries. Only the first loop's facts get the designation, which matches today's builder (it read the region only from current facts).

- [ ] **B5.1-B5.6** Migrate the rules in this order: Railway, Rockfall, Meteor, Lava Chain, Tornado, Haboob.

### Task B6 — Test helpers that read removed fields (the only allowed test edits)

- [ ] **B6.1** `T/EnemyHazardForecastTests.cs` `EncodeFacts`: replace the object array with `new object[] { f.Id, f.Key, f.BoundaryCount, f.Cell, f.Gaps, f.Site, f.Impact?.GetType().FullName, f.Designation?.GetType().FullName }`. Its callers all compare two forecasts built by the same code, or only print: `EnemyHazardForecastTests` lines 155, 266, and 294; `EnemyCombinedHazardAssessmentTests.cs:112-113`; and `EnemyAssessmentMeasurements.cs:115`. Encode `Impact` and `Designation` as type-name strings, not as objects. The shared reflective serializer (`AttackPreviewParityTests.Serialize`) throws "공개 사실이 없는 형식" for types without public members, which includes `HazardDesignation` and its subclasses. The forecast's meaning is checked by the characterization test, not by `EncodeFacts`.
- [ ] **B6.2** `T/MeteorGimmickTests.cs:41`: replace the single assertion with:

  ```csharp
  var unit = current.Characters.First(c => c.Health.MaxHealth == 100);
  Assert.That(forecast.All(f => f.BoundaryCount == 4 && f.Impact != null && f.Site >= 1), Is.True);
  var outcome = forecast[0].Impact.Evaluate(new HazardImpactContext(current, Owner.Enemy), unit);
  Assert.That(outcome.Loss.Kind, Is.EqualTo(HazardHealthLossKind.Amount));
  Assert.That(outcome.Loss.Amount, Is.EqualTo(60));
  Assert.That(outcome.LossCanBeKnown, Is.False);
  ```

  This keeps the intent: the forecast carries 60 percent of maximum HP as possible damage. If no unit with `MaxHealth == 100` exists in that fixture, stop and report instead of choosing another value.
- [ ] **B6.3** `T/CoreIntegration/EnemyStageBehaviorCorpus.cs:1046`: delete `if (fact.HaboobRegion != null) cells.UnionWith(fact.HaboobRegion);`. It is redundant: Haboob emits one fact per region cell at the current boundary (`Region(cell)` for each `state.Cells` entry), so every region cell is already added by `fact.Cell`. State this reasoning in the Phase report.

### Task B7 — Verify Phase B

- [ ] **B7.1** Confirm by search: no production reference remains to the removed fact members (`rg "InstantDefeat:|\.Rockfall\b|MeteorFootprint|MeteorFlame\b|TornadoSourceId|HaboobRegion|HaboobPhase|HaboobNextBoundaryCount" G/`, ignoring unrelated `TornadoSourceId` on combat events outside `G/`).
- [ ] **B7.2** Run both assemblies. Required: 0 failures; `ForecastMatchesFrozenBaseline` passes; `EnemyDecisionReuseParityTests.FrozenDecisionsAndResultsMatch(False/True)` pass; the test counts equal the D2-a counts.
- [ ] **B7.3** If the characterization fails, compare `%TEMP%\ProjectL-D2-Forecast\baseline\<id>.txt` with `current\<id>.txt`. Fix the production migration. Never recapture the baseline to make it pass. If the baseline dumps are gone, regenerate them from the committed Phase A code in a separate git worktree. Ask the user before creating a worktree.
- [ ] **B7.4 Gate:** report the changed files, the search result, the counts, and the corpus-line reasoning. Stop.

## Phase D2-c — Freshness tokens and records

### Task C1 — Per-rule freshness tokens

- [ ] **C1.1** `G/IStageGimmickRule.cs`: add to `IStageGimmickRule`:

  ```csharp
  /// <summary>이 규칙의 예보가 공통 읽기 집합 밖에서 읽는 사실의 값 비교용 사본이다. 없으면 null이다.</summary>
  object CaptureForecastReads(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id);
  ```

  Implement it in all six rules and in the two test fakes `BoundaryProbe` (`T/NewGimmickBoundaryTests.cs:194`) and `ObservingRule` (`T/StageGimmickProgressionTests.cs:143`), which otherwise stop compiling. The fakes return `null`. Use an explicit member, not a default interface implementation: every rule must state its reads. Five rules return `null`. Lava Chain returns `new ForecastReads(HardBlockers(input.State, input.State.Environment, input.EnvironmentBindings, input.State.Structures))`:

  ```csharp
  private sealed class ForecastReads
  {
      private readonly HashSet<CellCoord> _blockers;
      internal ForecastReads(HashSet<CellCoord> blockers) { _blockers = blockers ?? throw new ArgumentNullException(nameof(blockers)); }
      public override bool Equals(object obj) => obj is ForecastReads other && _blockers.SetEquals(other._blockers);
      public override int GetHashCode() => _blockers.Count;
  }
  ```

- [ ] **C1.2** `G/StageGimmickComposition.cs`: add

  ```csharp
  internal (StageGimmickKey Key, object Reads)[] CaptureForecastReads(CombatCommandInput input)
  ```

  It iterates rules and definitions in the same nested order as `ForecastSteps`, adds one entry per matching definition (including entries whose `Reads` is null), and returns an empty array when `input.Battle?.GimmickDefinitions` is null.
- [ ] **C1.3** `G/StageHazardForecast.cs` `ReadSet`: replace `_chainBlockers` with `private readonly (StageGimmickKey Key, object Reads)[] _ruleReads`, assigned in the constructor from `StageGimmickComposition.Default.CaptureForecastReads(input)`. In `Difference`, compare the tokens **after** the `battle` comparison (which already checks that the definitions match), never before it: today's chain check runs before `battle` (`:338-343`), and that order must not carry over. Compare lengths, then for each `i` both `_ruleReads[i].Key == other._ruleReads[i].Key` and `Equals(_ruleReads[i].Reads, other._ruleReads[i].Reads)`. On a difference, return `"rule:" + key`. To know the key, `StageGimmickComposition.CaptureForecastReads` returns `(StageGimmickKey Key, object Reads)[]` instead of `object[]`, built in the same loop, and `ReadSet` stores that array. Compare the keys as well as the tokens. Update the `ReadSet` summary comment: rules declare their extra reads through `CaptureForecastReads`.
- [ ] **C1.4** Known difference (accepted, design section 6): today `_chainBlockers` is captured whenever a chain state exists, even without a chain definition. The token exists only when the battle defines a chain. Without the definition the chain forecast emits nothing, so its blockers are not read. Note this in the report.
- [ ] **C1.5** Run both assemblies. Required: 0 failures, characterization and decision parity pass.

### Task C2 — Records

- [ ] **C2.1** Design document: add a section "12. Execution record" with the Phase dates, files, counts, the corpus-line reasoning, and the `ReadSet` key choice. Add a short locality result in the [guideline](<C:/Users/hyeon2-400/Downloads/feature-change-locality-guidelines.md>) format: change case → burden → judgment → action → before/after → preservation and verification → confirmation level. Mark identical behavior as "verified by execution" (characterization and decision parity). Mark the expected Eruption and Smog scope reduction as "expectation" until those Phases run. Change the status line to implemented. Keep section 10 decisions as recorded.
- [ ] **C2.2** `docs/superpowers/specs/2026-11-17-shortest-move-meteor-chain-code-review.md` section 6, Q2: append "D2 implemented on <date>; see the D2 design execution record."
- [ ] **C2.3** `docs/superpowers/plans/2026-11-17-new-stage-gimmicks-core-implementation-plan.md` Phase 4 entry gate item 3: mark it done and link the D2 design. Change only that item.
- [ ] **C2.4 Gate:** final report with the full counts and the list of changed files for the user's commit. Remind the user that the evidence file `R/forecast-baseline.txt` stays as the reference for later forecast changes. A later intentional forecast change (for example modeling Meteor flames) must recapture it in a separate explicit step with the user's approval. Stop.

## Risks and mitigations

| Risk | Mitigation |
|---|---|
| A subtle ordering difference in representatives or dedup | The characterization covers every cell for each unit and position-unknown cases (T02, T05, T07, T12, benchmark X8 and H8). Analysis is in B3 |
| Performance: Tornado immunity was computed once per evaluation, and is now computed per Tornado fact | Tornado facts are reached only when the endpoint meets them or the position is unknown. Expected negligible. Report the test-duration change of `EnemyDecisionStepMeasurements` if it is part of the run. No optimization unless asked |
| Characterization too slow | `CellsFor` limits non-representative seeds. The duration is reported in A1.5 |
| Missing baseline dumps when diagnosing | Phase A is committed before Phase B. A worktree regenerates the dumps (ask first) |
| Another session edits the same files | 0.1 checks this. If a conflict appears mid-Phase, stop and ask |

## What this plan does not do

- No new AI knowledge: Meteor flames and Fire, Thorn Bomb detonations, moving-platform transport, and pillar crush threat stay unmodeled (design section 9.3).
- No Eruption or Smog work. Their forecast impact is written in their own Phases using this contract.
