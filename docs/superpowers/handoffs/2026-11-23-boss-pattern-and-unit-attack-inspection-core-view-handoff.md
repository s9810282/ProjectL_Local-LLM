# Reading boss patterns and basic attack methods in unit information

**Core → View, 2026-11-23.** The Stage 1 boss patterns are available through the unit-range preview. Owned deck cards and selected combat units both expose `UnitAttackMethodFacts`. Chapter 2 retains its tail-boss reader. [Implementation plan](../plans/2026-11-23-boss-pattern-and-unit-attack-inspection-plan.md)

| What the player inspects | Where View reads | What to show |
| --- | --- | --- |
| Stage 1 Sound Wave boss | `answer.UnitRange.Value.Stage1Boss` | Three entries, in order: Sound Wave, Stomp, Stage 1 Roar. `Phase` describes the current cycle. Read the entries even when `Succeeded` is false. |
| Chapter 2 tail boss (existing) | `combatState.ReadTailBossPresentation(characters)` for the same publication | Match the selected entity to `BossId`. `Patterns` holds Terrain Shatter and Tail Sweep. |
| Owned deck card | `ICharacterStatsReadSink.ReadOwned()` → matching `OwnedId` in `Items` → `AttackPattern.AttackMethod` | Basic attack icon from `Kind`. The existing baseline diagram uses `RangeCells` and `SplashOffsets`. |
| Selected allied or enemy combat unit | `answer.UnitRange.Value.AttackMethod` | Same icon and detail members. A temporary attack restriction can coexist with an available method. Hide the method when absent. Combat range cells and move cells describe this board. |

## Reading a selected unit

1. For a visible selected character, use `ICombatSelectionReader.SelectedEntityId`, which includes enemy selections. On click, reuse a matching inspection answer or submit `CombatViewPreviewData.UnitAttackRange(selectedId)` through the existing preview-slot arbitration. Submit on first click even before any hover. Save the selected entity, the current `ICombatStateBufferReadSink.BattleInstanceId` and the request number returned by `ICombatViewBufferWriteSink.SetPreview`.
2. On each refresh, match the captured battle ID, request number and entity. Compare `UnitAttackRangeResult.SourceRevision` to the live `ICombatStateBufferReadSink.QueryRevision`. Request numbers, revisions and entity IDs can repeat in a new battle. Clear the old details on mismatch and refresh the pinned unit when the slot becomes available. A hover on another unit leaves the pin in place. Switching the pin clears the previous detail immediately. Unpinning or leaving combat clears the selection and its request.
3. Use `Succeeded` for attack-range availability. Inspect `Stage1Boss` and `AttackMethod` separately. `Disarmed` can carry an attack method; `BasicAttackDisabled` can carry the three boss patterns. A missing unit or finished battle carries neither. For a hidden or otherwise non-inspectable unit, follow the existing selection visibility rule and clear that card. Within a current, visible selection, omit individual sections whose payload is absent.
4. In the same refresh, call the existing Core reader `combat.Current.ReadTailBossPresentation(characters)` while combat is active. Render the Chapter 2 entries in View when the returned `BossId` matches the selected unit. Clear those entries when the selection changes or the presentation is absent.

Given the captured request and battle identity above, a View consumer can accept the answer with this check.

```csharp
if (combat.HasBattle && combat.BattleInstanceId == requestedBattleId &&
    selectedId == requestedUnitId &&
    combat.TryGetLatestPreview(out var answer) && answer.RequestNumber == requestedNumber &&
    answer.UnitRange is { } range && range.UnitId == selectedId &&
    range.SourceRevision == combat.QueryRevision)
{
    // 패턴과 공격 방식은 각각 값이 없으면 해당 영역을 비운다.
    RenderStage1Patterns(range.Stage1Boss);
    RenderAttackMethod(range.AttackMethod);
}
```

The rendering calls stand for View-owned code. In the test-owned Stage 1 encounter, selecting the boss during deployment before the first warning returns `Succeeded == false`, `BasicAttackDisabled`, empty range and move cells, a positive `SourceRevision`, all three boss entries and an absent `AttackMethod`.

`CombatCommandCalculator.GetUnitAttackRange(input)` returns an unstamped `UnitAttackRangeResult` with revision 0. The preview service stamps both success and failure before publication. It discards a calculation if the battle, turn, revision or pending request changes and leaves `AnsweredPreviewNumber` at its previous value. An older answer can remain readable, so check every refresh. If an already-answered request becomes stale, submit a fresh request number through the existing slot when available.

## Rendering the Stage 1 pattern entries

Use `Stage1BossPresentation.BossId`, `Phase` and `IReadOnlyList<IBossPatternFacts> Patterns`. The phase sequence is `Wave` → `StompPending` → `AwaitingWarning` → `Warned` → `Wave`. In order, the entries are `SoundWavePatternFacts` (key `SoundWave = 30`, trigger `WavePlayerStartToEnemyEnd`), `Stage1StompPatternFacts` (`Stage1Stomp = 40`, `HealthCrossingAfterWave`) and `Stage1RoarPatternFacts` (`Stage1Roar = 50`, `PostStompPlayerStartToEnemyEnd`). The typed entries live in Core `Application.Combat`. The presentation, shared interface, trigger and keys live in `Contracts.Combat`. Chapter 2 retains `IReadOnlyList<BossPatternFacts> Patterns` and keys `TerrainShatter = 10` and `TailSweep = 20`.

| Entry | What the player can learn |
| --- | --- |
| Sound Wave | Player-turn start warns columns. Enemy-turn end resolves them after ordinary enemy actions. `Damage` and `PushDistance` come from the definition. The column limits are 2 normally and 3 at or below 50% HP, exposed as `NormalColumnLimit`, `LowHealthColumnLimit` and `LowHealthPercent`. Use `combatState.SoundWave.Columns` from an active reservation for that boss, even when the list is empty. |
| Stomp | Crossing 70% or 30% HP from above schedules a stomp after the wave when the cycle permits. Each `Stage1StompThreshold` in `Thresholds` supplies `Percent`, `Health` at the current maximum HP, and `Consumed`. A hit crossing both thresholds can produce one stomp. A pending cycle can consume a threshold without adding a stomp. `MaxDebrisCount` is 2 and `DebrisHitPoints` is 1. Actual spawned pieces come from the combat result. |
| Stage 1 Roar | The player turn after the stomp warns a fan. That enemy-turn end resolves it and returns to the wave phase. `CurrentBaseDamage` is the current pre-mitigation reaction damage. `CurrentRange` is the current range before board clipping. `PushDistance` is downward. Use `combatState.Stage1Pattern.Roar.Cells` and `.Direction` for the committed fan. |

When the card renders a `BossPatternKey.SoundWave` entry, suppress the duplicate Sound Wave trait row. The 1×1 legacy boss keeps its counter-based Roar trait row. Card values describe the current rule. Field warnings and playback use the committed reservations and combat results.

## Rendering the attack method

For a deck card, read the published roster with `ICharacterStatsReadSink.ReadOwned()`. Use the row matching the selected `CharacterInstanceId` when `Status == Ready`. Clear old details while the publication is `Pending`, and leave the card empty when the roster or matching row is absent. In combat, use the matched result described above.

```csharp
BasicAttackKind deckIcon = ownedStats.AttackPattern.AttackMethod.Kind;
BasicAttackKind? combatIcon = matchingRange.AttackMethod?.Kind;

int deckSplashPercent = ownedStats.AttackPattern.AttackMethod.Method.SplashPercent;
AttackOcclusionSpec combatWalls = matchingRange.AttackMethod?.Occlusion;
```

`UnitAttackMethodFacts` and `BasicAttackKind` live in Core `Contracts.Snapshots`. `Kind` is `Regular = 1` for `RequireClear` delivery and `Lobbed = 2` for `IgnoreWalls` delivery. A null combat method hides the basic attack icon and detail. Use `Kind` for the icon across all unit categories.

For expanded details, `TargetingMethodSpec Method` provides `Shape`, `ChoiceMode`, `ChoiceAngle`, `Width`, `Splash` and `SplashPercent`. Width applies to a forward rectangle and splash percentage applies when a splash shape exists. `AttackOcclusionSpec Occlusion` supplies `Delivery` for the shot to the impact cell and `Propagation` for the spread from that cell. Cannon delivery uses `IgnoreWalls`, so it passes intervening walls on the way to impact. Cannon propagation uses `FromImpact`, so a wall between the impact cell and an affected cell can block splash. A regular shot may bypass a wall because of terrain while retaining its Regular icon.

Use the published percentages for descriptions. Names, artwork and localized text belong in View. Read scalar movement and attack range from the existing stats. Use the deck's `RangeCells` and `SplashOffsets` for its baseline diagram. Use the existing combat range and attack previews for board cells and valid targets, including cannon adjacent-cell restrictions.

## Compatibility

- `AttackPatternSnapshot(TargetingMethodSpec method, IReadOnlyList<CellCoord> rangeCells, IReadOnlyList<CellCoord> splashOffsets)` still uses `AttackOcclusionSpec.Default` (`RequireClear`, `FromImpact`). `AttackPatternSnapshot.Method` forwards to `AttackMethod.Method`.
- `UnitAttackRangeResult.Success(unitId, rangeCells, moveCells = null)` and `Failure(failureReason, unitId, moveCells = null)` remain available. The legacy factories produce revision 0 and absent inspection payloads. The normal preview service stamps and publishes `CombatPreviewResult.UnitRange` with the calculator's payloads.
- The Chapter 2 reader and its concrete pattern list retain their existing signatures and keys. Stage 1 uses the shared `IBossPatternFacts.Key` contract for the ordered entries.

## Operational content

| Content | Current serialized setup |
| --- | --- |
| Stage 1 Sound Wave cycle | The victory targets in `Combat_LD_P35`, `Combat_Test2` and `Combat_Chapter2_Boss` reference the 1×1 `Unit_Stage1Boss` with counter-based Roar. The checked InGame unit assets have no Sound Wave trait authoring. The new cycle and inspection are verified with test-owned content. |
| Chapter 2 tail boss | `Unit_Chapter2TailBoss` is in `UnitDataTable`. `Combat_Chapter2_TailBoss_Draft` has a configured tail pattern and is unreferenced by stage roots. Stage 2299 still points to `Combat_Chapter2_Boss`. |
| Cannon definitions | `Unit_CactusCannon` uses the 70% splash method and `Unit_UndeadCannon` uses the 50% method. Their serialized wall rules are `IgnoreWalls` and `FromImpact`. The integration case verifies publication with test-owned definitions carrying those values. |

The owning encounter work covers production activation. View integration and Unity Play Mode acceptance cover the card and playback against an approved test encounter or an activated stage.

## View acceptance

- Open the Sound Wave boss before any hover. Confirm the three entries appear once and the basic attack icon is hidden. Check the legacy Roar boss and the Chapter 2 tail boss on their respective encounter paths.
- Pin a unit, hover another, and then click to switch the pin as combat advances. Check that the card shows only the matched unit and revision. Unpin and exit or re-enter combat to check stale content clears.
- Follow the wave, stomp and roar sequence. Verify the displayed phase and thresholds, and verify that live overlays follow the committed reservations. Check duplicate Sound Wave suppression and an active warning with zero columns.
- Compare one owned cannon in the deck and in combat, an enemy cannon, a regular shot with elevation, and a temporarily restricted unit. Check the icon, splash value, and separate wall rules. Check that absent or hidden data clears the affected display.

## Delivery record

| Gate | Status |
| --- | --- |
| Stage 1 unit-range publication | Available. The fixed boss is readable in deployment and through the wave, stomp and roar cycle. The service tests cover superseded requests, changed revision or turn, and new battle identity. |
| Chapter 2 tail-boss publication | Available through the existing reader. Terrain Shatter and Tail Sweep still use keys 10 and 20. |
| Owned deck and selected combat attack method | Available. The same test-owned cannon produced matching method, splash and wall details in both contexts. The legacy constructor and range factories passed compatibility checks. |
| View integration and playback acceptance | Owned by View. The recorded Unity runs exercise Core EditMode and test-owned encounter publication. |

Unity 6000.0.73f1 EditMode on 2026-11-23 passed all 294 focused cases across 17 fixtures. The full run passed 6,806 Core and 1,397 CoreIntegration cases, skipped 14 and 9 respectively, and retained one CoreIntegration failure. The full-run case outcomes match Phase C. Compared with the pre-C baseline, 12 cases were added and passed.

`SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` fails because `Unit_SoulEater` is present in the starting roster. The failure affects the authored acquisition-only distribution check. The inspection and compatibility fixtures passed.

[Focused results](<C:/Temp/ProjectL-inspection-D-focused-cfa24d4b-8546-4b9e-9423-9b714f752a8c/results.xml>) · [Focused editor log](<C:/Temp/ProjectL-inspection-D-focused-cfa24d4b-8546-4b9e-9423-9b714f752a8c/editor.log>) · [Full results](<C:/Temp/ProjectL-inspection-D-full-79eebc27-309b-4e4c-a667-a444c0d2fa68/results.xml>) · [Full editor log](<C:/Temp/ProjectL-inspection-D-full-79eebc27-309b-4e4c-a667-a444c0d2fa68/editor.log>) · [Pre-C baseline](<C:/Temp/ProjectL-inspection-C-baseline-d801f39f-8547-4924-b15f-4d3484304658/results.xml>)
