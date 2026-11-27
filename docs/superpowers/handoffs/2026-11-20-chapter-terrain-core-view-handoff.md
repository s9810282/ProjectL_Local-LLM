# Chapter terrain playback handoff — 2026-11-20

Chapter 1 Quicksand (모래지옥) transports field units at faction turn end. Chapter 2 Fumarole (분기공) trades HP for shield at the same boundary. Consume the ordered events from `CombatResult.Events` through the existing combat result read sink. Each event contains the outcome committed by Core.

| Terrain | View DB key (`TerrainContentKind`) | Buffer kind (`StaticTerrainKind`) | Presentation data |
|---|---|---|---|
| Quicksand | `Quicksand = 12` | `Quicksand = 9` | Entry and exit source IDs and cells, participant movements and ordered arrivals |
| Fumarole | `Fumarole = 10` | `Fumarole = 7` | Source ID and cell, recipient, chosen roll, actual HP loss and shield grant |

## Play a Quicksand activation

1. `CombatQuicksandEvent` (kind 89) identifies `Entry` and `Exit`. `InitiatorMove` and the optional `PartnerMove` reference the same forced `Moved` events that follow in the result. A null partner means a single teleport.
2. Read the before/after anchors, rotations and occupied cells from each move. A large unit can touch the pit with a corner, so the pit cell and the unit anchor can differ. For an exchange, show both placement changes together, then start the landing effects.
3. Process `Arrivals` in published order. Each `QuicksandArrival` identifies its `ParticipantId`, references its effect events in stream order and closes that sequence as kind 90. Play each referenced event once. A landing includes the chain of effects it caused. For example, a mine can kill a participant whose self-destruct then kills the main character. In that case the result contains both committed moves and only the first landing.

A single legal exit uses no RNG. Multiple legal exits carry the ordered `LegalExitSourceIds`, the chosen `ChoiceIndex` and the before/after RNG states for replay. The chosen exit and moves are sufficient for playback.

## Play a Fumarole activation

`CombatFumaroleEvent` (kind 88) precedes its health and shield events. Use `Terrain.Id`, `Terrain.Cell` and `RecipientId` for placement. Use `RollIndex` and `Roll` for the selected percentage pair, `ActualHealthLoss` for the HP cost paid and `ShieldGranted` for the new grant. The numeric shield balance belongs to the recipient's `ShieldStatus` with terrain origin; its balance can include earlier grants from other vents.

On ordinary death the shield grant is zero. On Reconstruction the unit pays the actual HP loss and then recovers. `FinalHealth` can therefore exceed `BeforeLoss`. On a small maximum HP a roll can cost zero and still grant shield. On mixed test boards all captured Fumarole occupants settle before any Quicksand transport.

## What the tactical forecast establishes

The enemy candidate evaluator uses the enemy observer’s visible terrain and the candidate’s projected body cells. A Fumarole estimate describes one upcoming activation. At 100 maximum HP and sufficient current HP, the default pairs give an observed loss range of 10–30. Actual HP loss can reach current HP even when Reconstruction saves the holder.

For Quicksand, the forecast distinguishes a possible teleport from a possible exchange. A reported landing is the first placement supported by the observed geometry if the activation takes place. An unresolved exit, intervening action or hidden competing source keeps the position uncertain. Mines and other effects can move or kill a unit after either placement. Use event 89 for the committed placement and event 90 for the landing effects. The current tactical input treats living field characters as public and filters terrain by observer. View reads the committed playback contract through Buffer.

## View integration before stage placement

Map the two static kinds in `EnvironmentVisualKinds.TerrainKind` and supply the corresponding terrain visuals. The current mapper throws on an unsupported visible kind. Register the event classes in the playback ordering/handler table, and group the referenced Quicksand moves with their parent activation so the normal movement presenter does not animate them a second time. Apply the existing observer visibility policy to map and hover presentation.

For a PlayMode check, use a teleport to an empty exit, an opposing-unit exchange that lands on a mine, and a Fumarole activation with Reconstruction. Confirm field and HUD state against the committed character Buffer after playback. View wiring, PlayMode acceptance and production placement belong to the integration owner.

[Quicksand event contract](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Combat/CombatQuicksandEvent.cs) · [Fumarole event contract](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Combat/CombatFumaroleEvent.cs) · [Terrain visual mapping](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Map/EnvironmentVisualKinds.cs) · [Playback table](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Ordering/CombatEventTypeTable.cs)
