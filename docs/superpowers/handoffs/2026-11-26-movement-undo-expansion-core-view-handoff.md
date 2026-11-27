# Movement undo expansion — Core to View handoff

**27 November 2026 · Implementation handoff.** The workspace changes are based on `c204415307881bfd247f4c0035fe0a0f3eec1dd9` on `feature/Cheon/Core/NewCombatSytem`.

| Owner | Work |
| --- | --- |
| Core / Buffer | Compute availability and dependencies. Publish one ordered result with per-move participants and associated return events. Install terrain, soul, health and action changes atomically. |
| Core owner, limited View edit | Adapt the existing swap grouping in `CombatPlacementBatchPlan.Build`. Reuse ordinary return playback and paired swap playback. |
| User / View owner | Compile and play the scenarios below in Unity. Take over if an issue requires a broader playback change, new UI, new effects or scene/prefab work. |

## Submitting and playing an undo

Use the latest `CombatActionAvailability.MovementUndo` for the selected actor. Submit `CombatViewCommandData.UndoMove(actorId, battleInstanceId, controllerTurnSequence, moveCommandNumber)` once. A successful request advances the combat query revision once. A blocked origin can become available again at a later revision with the original move token. A consumed token yields a rejected result.

`CombatResult.UndoMovement.Moves` is ordered from the latest dependent to the selected move. Each `MovementUndoMove` publishes its `ActorId`, `MoveCommandNumber`, `Participants`, `RemovedEffects`, and `ActionUseSettlement`. In `CombatResult.Events`, its contiguous `Returned` events start at `FirstReturnEventIndex` and span `Participants.Count` entries. A swap lists the initiator first and passenger second. Each voluntary actor receives its own distance and action refund. Top-level `UndoMovement` fields and `CombatResult.ActionUseSettlement` continue to describe the selected actor.

| Public command example | Ordered moves | Ordered returned characters |
| --- | --- | --- |
| Undo the Cowboy's swap with the Hammer after the Sniper used the Cowboy's extra range | Sniper, Cowboy | Sniper, then Cowboy + Hammer |
| Undo the Cowboy's ordinary move after the Sniper used the extra range to swap with the Hammer | Sniper, Cowboy | Sniper + Hammer, then Cowboy |

The placement planner passes only the pair at each swap's published index to its existing pair handler. Effects and recovery can add events before or between returns. Terrain, souls, HP, action use and movement distance can all change in the same publication. Refresh them from the installed snapshots. The two examples run through `MovementUndoPublicationTests.PublicUndoReturnsDependentAndPairsOnlyTheSwap`. [Placement planner](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Support/CombatPlacementBatchPlan.cs) · [Undo input](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Input/Interaction/CombatMovementUndoInput.cs)

An inverse character or structure `HealthChanged` carries the pre-return health correction. It can reduce HP and maximum HP when undoing a pickup. Undo never deals damage, so `CombatSceneEventPresenter.PresentEventCore` skips the handler's before-facts start (hit reaction, damage number, hit cue and sound) for every character or structure `HealthChanged` in a `CombatResult` whose `CommandKind` is `UndoMove`, and only applies and renders the facts (27 November review follow-up, uncommitted; recompiled in the Unity batch test run, PlayMode not checked). `MovementRecoveryReceipt.ActualRecovery` identifies the amount the unit originally gained, and the original souls are in `Souls`. `CharacterStageRecord.MovementRecoveryReceived` tracks the actual recovery an owned unit received during movement. A group refunds each voluntary actor exactly once even when it heals several recipients. Placement-based traits are reconciled after the last return.

## Unity acceptance after integration

- [ ] Undo an ordinary move and a standalone Position Swap. Verify both existing presentations.
- [ ] Undo A after B and C used A's extra range. All three return once and an independent D stays put. Check both mixed cases: a selected swap with an ordinary dependent and a selected ordinary move with a dependent swap.
- [ ] Restore an empty collapsed tile and a soul under an occupied cell. Verify the final tile appearance, soul, HP and action indicators. Undo must not replay a forward step, pickup or collapse.
- [ ] Undo a capped pickup and a heal received by a swap passenger. Verify HP and maximum HP refresh before the return without a damage flash or damage sound.
- [ ] Block a required return cell and then clear it. Verify availability, one submission, and no partial playback after rejection. Verify an actual attack closes earlier undo opportunities.

**Manual status** The View owner's Unity compilation and PlayMode checks are pending.

[Implementation plan](../plans/2026-11-26-movement-undo-terrain-souls-and-dependent-moves-plan.md) · [Design](../specs/2026-11-26-movement-undo-terrain-souls-and-dependent-moves-design.md)
