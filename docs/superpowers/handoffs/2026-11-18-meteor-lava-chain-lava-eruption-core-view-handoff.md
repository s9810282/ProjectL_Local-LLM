# Meteor, Lava Chain, Lava Eruption and White Flame Core to View Handoff

**Updated:** 2026-11-18. **Audience:** Combat View, presentation and stage authoring workers.

This handoff covers four implemented Core mechanics. Meteor, Lava Chain and Lava Eruption were delivered in `b7de3ac43` and the subsequent `develop` delivery at `7d67f2661`. Phase 5 adds White Flame (백염). Section 5 describes its board markers, playback and recipient HUD.

The eight mechanic event classes currently take the unregistered Skip path in `CombatEventTypeTable`. View integration requires event handlers, persistent board visuals, presentation assets and scene wiring. Rebuilding the final board restores positions and warnings. Ordered events supply the intermediate animations.

## 1. Shared reading and playback contract

- Read accepted current facts through `IBufferQuery.CombatStateReadSink` (`ICombatStateBufferReadSink`). Its `Current` is `CombatStateData`; use `Current.Gimmicks.Entries`, `Current.StageGimmicks` and `Current.CommandState.Turn.CompletedControllerTurnCount`.
- The existing display boundary already supplies `CombatDisplayValues.State` through `CombatDisplayValueReader` to `CombatSceneDisplay`. Pass these values to feature presenters; do not add a second Core access path.
- Read ordered `CombatResult.Events` through the existing result/history reader and retain the normal playback acknowledgement and completion contract. No new command, player-choice gate or View timer is required.
- `StageGimmickId` identifies a definition within a battle; it is not a kind enum. Match events and state by ID. The prepared definition is `StageGimmicks[id.Value - 1]`; check its concrete Spec type. Keys are `Meteor = 50`, `LavaChain = 60`, `LavaEruption = 70` and `WhiteFlame = 80`.
- Reset retained presentation objects on battle replacement/exit. Current snapshots initialize or reconcile persistent visuals; ordered events describe the intermediate animation. Do not jump directly to final facts before replaying their causes.

One timing unit is **one faction end**, including player and enemy ends separately. `NextBoundaryCount` and footprint deadlines are absolute counts. With an initial completed count of zero, default first warning/activation boundaries are Meteor **2/4**, Chain **2/3**, and Eruption **1/3**. Use published facts, not a separately incremented View counter.

At a shared faction end, the scheduled order is **Meteor → Lava Eruption → Lava Chain**. White Flame then checks the settled positions at `EndOccupancy`. A continuing battle publishes its next flame headings at `Warning`. A terminal result cuts off later phases. Preserve all ordinary movement, arrival, status, health and death events between them. Core owns RNG, victims, legal destinations, HP and lifetime rules. View owns visual playback only; it does not recalculate outcomes or write Buffer state. Do not read InGameGroup/SOs from a runtime presenter.

## 2. Meteor

### Current facts and appearance

`MeteorGimmickState.Warnings` contains `MeteorFootprint` values. Render **every `Cells` entry**; a center-only marker loses the actual warning area. `ImpactBoundaryCount` and `Ordinal`, together with the gimmick/battle identity, distinguish footprints. `Flames` contains `MeteorFlameArea` values with a footprint and `ExpiresAtBoundaryCount`. Reconcile active flame visuals from these facts, including snapshot attachment and expiry.

Warnings are committed locations. If a footprint becomes invalid, Core cancels it in place rather than choosing a replacement. If the minimum set cannot be selected, the cycle can be skipped. Neither condition should leave a phantom warning or impact.

### Events

| Kind | Class | View input |
|---|---|---|
| `MeteorAdvanced` (59) | `CombatMeteorEvent` | `Step` is `Warning`, `CycleSkipped`, `Resolved` or `Expired`; `Expected`/`Final` contain the state transition and `Boundary` its timing. |
| `MeteorImpact` (60) | `CombatMeteorImpactEvent` | `GimmickId`, full `Footprint`, `Cancelled`, and `RecipientIds`. Suppress a successful impact on cancellation. |

The impact marker does not own HP/status application. Use the accompanying ordinary damage, character and Fire events. Meteor's default 60% maximum-HP damage enters the existing damage pipeline; do not display a calculated flat 60% HP deduction as the actual result. Fresh flames can apply Fire to a character subsequently moved into them by Eruption or Chain in the same boundary.

## 3. Lava Chain

### Current facts and appearance

`LavaChainGimmickState` exposes `HeadCell`, `IsWarning`, nullable `Heading`, and `NextBoundaryCount`. The resting head is a blocking cell. Logical +Y is north; map the committed eight-direction heading to the existing board/world mapping.

`IsWarning == true` with `Heading == null` is a valid committed no-movement cycle. Keep the head visible and advance presentation from the published result; do not roll another direction. The head stops before hard blockers. Eruption warning crosses are passable and do not stop Chain.

### Events and contact ordering

| Kind | Class | View input |
|---|---|---|
| `LavaChainAdvanced` (61) | `CombatLavaChainEvent` | `Warning` or `Retracted`, `Expected`/`Final`, `Boundary`, and ordered `HeadPath`. |
| `LavaChainContact` (62) | `CombatLavaChainContactEvent` | `GimmickId`, attempted `PathIndex`, `ContactCell`, `RecipientId`, `From`, nullable `LandingCell`/`FinalCell`, `Failure`, and `Survived`. |

`HeadPath` starts at the original head and includes successfully entered head cells. `Retracted` is the summary after extension/contact settlement; it contains the path needed for extension and visual retraction. Only `Final.HeadCell` remains occupied afterward. Retraction causes no second hit.

Contact markers precede their ordinary effects. A blocked attempted contact may have a `PathIndex` beyond the successful `HeadPath`; do not blindly index that array or discard that contact. A surviving undisplaced character can stop the head before entry.

`LandingCell` is the planned lateral push destination, while `FinalCell` is the actual result after arrival processing. `Failure` is `None`, `Immune` or `NoLanding`. A failed push invokes Core defeat handling; immunity does not imply a harmless contact. Exception (2026-11-22): the living designated boss objective blocks the head like a structure, so the head stops on the previous cell and no contact is published for the boss. Reconstruction can leave a survivor. Use `Survived` and the ordinary health/death events instead of inferring death from the failure flag. Do not animate the push twice through both the contact marker and its ordinary forced-movement events.

## 4. Lava Eruption

### Warning and activation

`LavaEruptionGimmickState.WarnedCenters` identifies each cross; `WarningCells` contains its complete center-plus-four-cardinal footprint. Render all five cells for each cross. These cells do not block movement or attacks. Invalid warned sites cancel without retargeting.

Activation captures distinct original recipients before anyone moves. A target launched into another cross is not captured again by that activation. Core chooses a legal full-footprint landing within the authored square, excluding the source cross and respecting reservations. Default radius 3 means a 7×7 search square around the source center. View must use the published destination, never a visual random choice.

### Events

| Kind | Class | View input |
|---|---|---|
| `LavaEruptionAdvanced` (66) | `CombatLavaEruptionEvent` | `Warning`, `CycleSkipped` or `Resolved`; `Expected`/`Final`, `Boundary`, and `CancelledCenters`. |
| `LavaEruptionLaunch` (67) | `CombatLavaEruptionLaunchEvent` | `GimmickId`, `SourceCenter`, `RecipientId`, `From`, nullable `LandingCell`/`FinalCell`, `BeforeLoss`, `FinalHealth`, `HealthLoss`, and `AttackStatus`. |
| `LavaEruptionActivated` (68) | `CombatLavaEruptionActivationEvent` | `Boundary`, `CancelledCenters`, and the original `Targets` (`RecipientId`, `SourceCenter`) before displacement. |

Playback follows result order, **not numeric event-kind order**. Activation establishes the group and original targets; launch markers describe each target's actual settlement; the advanced event publishes the resolved gimmick state. Launch also carries landing-choice/RNG evidence for validation, not a request for View to draw randomness.

When `LandingCell` is null, the target settles in place. Still show its published HP/status outcome. When landing exists, play the launch toward it and consume arrival effects; `FinalCell` can differ or be null after those effects. Ordinary movement/health/status events remain the authorities for changes. Attribute their presentation to the launch without applying or animating them twice.

Arrival processing precedes direct maximum-HP percentage loss. This loss bypasses shield and numeric damage modifiers; existing lethal/Reconstruction processing remains authoritative. Show the published `HealthLoss`, `BeforeLoss` and `FinalHealth`, including zero loss or a changed final position, rather than recomputing 10% in View.

### Temporary Attack display

`StatusEffectKey.LavaEruptionAttack` is a Buff. Read the recipient's `CharacterData.StatusEffectSnapshots` through the existing character Buffer/display boundary. Its `LavaEruptionAttackEffectSnapshot.Status` is a `LavaEruptionAttackStatus` with `MultiplierPercent`, `WindowOwnTurns`, `RemainingOwnTurnEnds` and `IsActive`. `CharacterData.EffectiveAttackPower` already contains the active effect.

- A new grant is pending until the recipient's next own-faction turn start. Distinguish pending from active presentation; do not show the boost as already active immediately after launch.
- The default multiplier is **200% of Attack**, and the default window is one own turn. Active state expires after the configured own-turn ends. Reapplication replaces the window rather than stacking another multiplier.
- Both factions use the same lifecycle. Read the published status/effective stats on refresh; do not multiply the shown Attack again. Core applies the active multiplier to actual ordinary and reaction attacks.

## 5. White Flame (백염)

### Board markers and warnings

Read `WhiteFlameGimmickState.Flames` from `Current.Gimmicks.Entries`. Key each marker by battle instance, gimmick `Id` and member `FlameId`. Use `Cell` for position, `IsBlack` for color and `RemainingCooldown` for the black flame's remaining faction ends. Both colors can carry a nullable cardinal `Heading`. Draw one arrow from the current cell over the intermediate cell to the destination two cells away. A null heading leaves the marker in place with no arrow.

All flames start white. The initial snapshot already contains the first headings, including when a flame starts under a unit. The first pickup check is at the first faction end. Forecast reads preserve the committed heading. A white flame's predicted path can cause Fire only if it is collected before it moves. Later random headings are unknown.

### Playback of `WhiteFlameAdvanced` (78)

| `CombatWhiteFlameEvent.Boundary.Phase` | What to play |
|---|---|
| `EndOccupancy` | Process `Contacts` in published order. Each supplies `FlameId`, `Cell`, `RecipientId` and `IsPickup`. All pickups come first, then swept contacts. Match members in `Expected.Flames` and `Final.Flames` by ID to animate actual movement or a stay. A blocked advertised move can end at its starting cell. |
| `Warning` | Replace the arrows with the headings in `Final.Flames`. This event has an empty contact list. On reattachment, the current snapshot supplies the same persistent markers. |

A pickup turns the flame black before its move. A moving black flame can contact units on both swept cells. Its own pickup recipient is exempt from that flame's sweep on the pickup move. A stationary flame has no swept contacts. Walking or being forced onto an existing black flame uses ordinary arrival and character status events. Use those events to show actual Fire application, refresh and movement undo. A contact marker can occur even when the status stays unchanged.

The pickup boundary sets the board cooldown to three. The flame moves and resolves contacts on each subsequent faction end, including the third. On that third end, show it turning white **after** the move or stay. Its next opportunity to grant protection is the following end.

### Recipient HUD and attack highlights

Read `WhiteFlameEffectSnapshot.Status` from `CharacterData.StatusEffectSnapshots` (`StatusEffectKey.WhiteFlame = 22`). Protection and fixed attack range take effect immediately on pickup. `RemainingOwnTurnEnds` counts the two recipient-faction turns that start after the latest pickup. `HasStartedOwnTurn` tracks that clock. Refreshing protection resets it. The black flame's board cooldown and Fire's three affected-side starts run on separate clocks.

Use the existing attack response's `AttackAims`, `RangeCells` and `BasicAttackCells` for input and highlights. The protected bearer's range is one, or two for Cannon with its minimum range preserved. An opponent cannot aim directly at the bearer's cell. A directional Shotgun can still hit that unit as its only victim, and a Cannon aimed at another legal cell can still hit it with splash. Refresh highlights from Core when protection expires.

## 6. Stage authoring

The serialized stage payload in `CombatStageData.cs` contains `meteor`, `lavaChain`, `lavaEruption` and `whiteFlame`. These are stage-local authoring sections; no standalone gimmick definition asset is needed. Every section has `enabled` (default false); disabled sections produce no definition. Defaults below describe authoring values, not mandatory constants for View.

| Section | Fields and defaults |
|---|---|
| `meteor` | `cycleControllerTurns = 4`, `warningLeadControllerTurns = 2`, `minimumMeteorCount = 2`, `maximumMeteorCount = 4`, `footprintSideLength = 3`, `maximumHealthDamagePercent = 60`, `fireAffectedSideStarts = 3`, `flameControllerTurns = 4` |
| `lavaChain` | `initialHeadCell` (explicit legal placement), `cycleControllerTurns = 3`, `warningLeadControllerTurns = 1`, `pushDistance = 1` |
| `lavaEruption` | `cycleControllerTurns = 3`, `warningLeadControllerTurns = 2`, `minimumCrossCount = 1`, `maximumCrossCount = 3`, `landingRadius = 3`, `maximumHealthLossPercent = 10`, `attackMultiplierPercent = 200`, `attackWindowOwnTurns = 1` |
| `whiteFlame` | `flameCount = 1` (range 1–3), `startingCells` empty for seeded placement. An explicit list requires one distinct walkable, non-platform cell per flame. A unit can occupy a starting cell. Invalid coordinates or insufficient capacity reject preparation before any placement is published. |

Keep production activation as a stage/content decision after wiring and manual acceptance. Chain's initial head must pass initial placement validation. Missing optional gimmicks are normal. Runtime descriptions can use the prepared `MeteorGimmickSpec`, `LavaChainGimmickSpec`, `LavaEruptionGimmickSpec` and `WhiteFlameGimmickSpec` published in `StageGimmicks`.

## 7. View implementation boundary

Use the existing `CombatEventTypeTable` and `CombatEventHandlerTable` registration contracts, display attachment/refresh path and scene-display factory. Add feature-local presentation handling for the eight event classes above, with View-owned warning, flame, head, launch, sound and status assets. Preserve existing cancellation/resource-release and result acknowledgement behavior.

The integration change surface is event registration, feature presenters, their normal composition, persistent snapshot rendering and presentation assets. A Meteor visual adjustment should require its own presenter/settings and shared event contract, not Chain/Eruption rule internals. A common movement/HP playback change legitimately requires regression across all affected consumers. Normal registration/composition edits are allowed; no new gameplay store, Core service, Buffer writer, Framework layer or Job is required.

## 8. Manual Unity acceptance

1. Attach to an existing battle snapshot and rebuild full Meteor warnings/flames, Chain head/heading, Eruption crosses and each White Flame's cell, color and arrow. Repeat after playback, battle replacement and exit; leave no stale objects.
2. Verify default faction-end counts above using both player and enemy ends. Change authored tuning and confirm visuals use the new facts rather than default constants.
3. Meteor: show every footprint cell; exercise cancelled and skipped cycles, ordinary impact/Fire presentation, fresh-flame entry and independent flame expiry.
4. Chain: verify all eight headings, null-heading cycles, ordered extension, lateral pushes, immunity/no-landing defeat, Reconstruction survival stopping the head, and retraction without another hit. The old head cell becomes available and the final head remains blocked; attack reach stays unchanged.
5. Eruption: verify center/cardinal recipients, cancelled sites, multiple original targets, launch into another cross without recapture, full-footprint landing and stationary settlement when no landing exists.
6. Eruption: verify arrival effects before direct HP loss, shield unchanged by that loss, lethal/Reconstruction outcomes, pending→active Attack on each faction's own start, expiry and reapplication.
7. Combined boundary: Meteor resolves first; Eruption can land in fresh flames; Chain then contacts the resulting positions and passes through Eruption crosses. Show movement/HP/status changes once and preserve result acknowledgement on completion or cancellation.
8. White Flame pickup and movement. Start a white flame under a unit. Confirm the arrow is visible at setup and pickup occurs only at faction end. Launch a unit onto the flame with Eruption, then push it off with Chain. Compare with a Chain push ending on the flame. Only the final occupant receives protection.
9. Black flame. Check both swept cells, the pickup recipient exemption and a blocked or stationary move. Walk onto a black flame and undo. Verify the previous Fire status and origin return. On the third subsequent end, play the final black contact before changing color.
10. Protected attacks. Check the range and expiry for both factions, the Cannon minimum range, direct-cell rejection, a directional Shotgun against its sole protected victim, and Cannon splash from another aimed cell. Compare the preview with the accepted result.
11. If production DB assets are changed, include `DataBaseAssetTests` in the user's Unity checks. View work follows the repository's no-new-View-tests/no-combat-View-MSBuild restriction.

## 9. Sources and verification limits

Paths below are relative to `Assets/ProjectL/Script/Systems/`:

| Contract | Source |
|---|---|
| Accepted snapshot | `RuntimeSystem/BufferSystems/Combat/CombatStateData.cs` |
| State and event payloads | `RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Combat/{Meteor,LavaChain,LavaEruption,WhiteFlame}GimmickState.cs` and corresponding `GimmickEvents.cs` |
| Prepared definitions | `RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Commands/StageGimmicks/{Meteor,LavaChain,LavaEruption,WhiteFlame}GimmickSpec.cs` |
| Eruption status/read shape | `RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/CombatEffects/LavaEruptionAttackStatus.cs` and `Contracts/Snapshots/StatusEffectSnapshot.cs` under the same CoreCaculator root |
| White Flame status/read shape | `RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/CombatEffects/WhiteFlameStatus.cs` and `Contracts/Snapshots/StatusEffectSnapshot.cs` under the same CoreCaculator root |
| Stage inputs | `DataBaseSystem/Data/InGame/Table/Stage/Combat/CombatStageData.cs` and the four `GimmickAuthoring.cs` files |
| View event registration | `RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Ordering/CombatEventTypeTable.cs` |
| View snapshot entry | `RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/CombatDisplayValueReader.cs`, `CombatSceneDisplay.cs` |
| View composition | `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs` |

The [Phase 3 execution record](../plans/2026-11-17-new-stage-gimmicks-core-implementation-plan.md#phase-3--shared-occupancy-and-lava-chain) contains the earlier Meteor/Chain handoff. The [Phase 4 report](../reports/2026-11-18-lava-eruption-phase4-report.md) records Eruption implementation and review. The [optimization report](../reports/2026-11-18-gimmick-local-optimization-report.md) records the final delivered regression: **6,169 Core tests and 215 selected CoreIntegration tests passed**, with 13 Core skips. This is historical evidence for the delivered implementation, not a fresh run against subsequent workspace edits or the whole CoreIntegration assembly.

The White Flame Core review passed 6,361 Core tests and 1,271 CoreIntegration tests in Unity EditMode, with zero failures and 23 skips. The Phase 5 record covers regression tests and the separate allocation check. View compilation and PlayMode visual acceptance are pending. [White Flame design](../specs/2026-11-18-white-flame-core-design.md) · [Phase 5 implementation and review](../plans/2026-11-17-new-stage-gimmicks-core-implementation-plan.md#phase-5--white-flame-core-implementation)
