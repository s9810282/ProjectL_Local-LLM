# Restarting the current combat stage

Approved gameplay scope, 2026-11-27. Both the combat menu and the ordinary defeat screen support restarting the current stage in the same Run. Ordinary defeat presents the choice after its final presentation and before battle teardown. Voluntary abandonment ends the Run immediately under the existing settlement rules. [Two-phase Core implementation plan](../plans/2026-11-27-current-combat-stage-restart.md)

## Player contract

Restart returns the player to the first playable deployment state of the current visit. Preserve the Run, chapter, selected node, deck and all gains or costs from earlier stages. Restore this visit's original participants, HP, hand and draw order, enemies, board, starting resources, item slots and random state. A second restart uses the same original opening. A new battle instance identifies each attempt, even if all gameplay values match. The checkpoint lives in memory for this visit.

## Current contracts and approaches

| Source | Consequence for restart |
| --- | --- |
| `BattleEntryService.EnterBattle` and `BattleLifetime.Install` | Entry validates progression and the current roster, prepares the draw and uses the last battle instance in the item seed. Re-entering through map selection can change the opening. The lifetime retains definitions, while prepared state is installed into Buffer. |
| `BattleTransactions.Apply(CombatCommandTransition)` | A single action can change combatants, souls, shared inventory, balances and Run kill count. Restoring the board alone would duplicate rewards or lose consumed items. |
| `BattleCompletionChanges`, `BattleCompletionTransaction.Install` and `RunProgressBuffer.InstallCompletion` | Ordinary defeat currently ends the Run in the terminal action. It publishes the receipt and summary and clears trait-growth state. |
| `CombatPlan.Settle` and `CombatEndUI.Present` | The Plan ends the battle before showing the result. The defeat screen requires a matching committed Run summary and a confirmation callback. |

Use a single immutable entry checkpoint and a Buffer transaction for both entry points. Recalculating from the current Run would require reconstructing all original inputs. Reversing individual actions would make every new combat effect responsible for restart. The checkpoint keeps that responsibility with the stores that already publish state.

## Core and Buffer boundary

1. On successful normal entry, prepare the checkpoint alongside the first published battle. Capture the installed opening before any player command or automatic step. Key it by Run and visit (chapter, node and stage), and bind it to the active battle instance. Both stage-map and direct combat starts using the normal entry service receive the same contract. A failed entry publishes neither a battle nor a checkpoint.
2. Keep the checkpoint internal to the battle transaction boundary. Reuse immutable preparation values, pinned definitions and store-owned snapshots. Copy mutable collections at capture. Combat owns board, turn, draw, field, gimmicks, RNG and combat slots. Character owns participant records and order, owned progression, souls and persistent main state. Inventory owns shared counts. Currency and Fame each own balance and Run accumulator; Run owns kill count. Restore values directly as a prepared restore operation. Charging or granting the difference would change the accumulators again. Rebuild derived character views through their owner. Preserve roster revision freshness and retire all entities created during the discarded attempt.
3. Expose a narrow Core operation taking the expected battle instance, for example `RestartCurrentBattle(expectedBattleInstanceId)`. The caller supplies no snapshot, seed or reward data. On the serialized combat Job boundary validate the live Run, visit, expected instance, checkpoint and eligible phase. Prepare all replacements and the next battle ID before installing any. Bind the original definitions to that ID and retain the original checkpoint for the next retry. Return success with the new ID or a reason for rejection. A duplicate request for the old ID has no effect. Validation failure leaves the first attempt usable.
4. Preserve the monotonic command, preview and result numbering contracts. At a quiescent boundary, the Flow suspends submissions, lets the current atomic step and its presentation finish, cancels prepared advances, then tries the restart. Recheck eligibility at execution. A terminal result that wins the race follows its own flow. View owns removal of discarded queued commands and previews through its write sink while suspended. Drain or invalidate old callbacks and outstanding jobs by instance before resuming. Resume reads from the new attempt, with the result cursor aligned to the existing sequence. `CombatViewBuffer.Clear()` leaves numbering and presentation acknowledgement in place. Core must also reject or skip abandoned queued requests even when invoked before View has cleared them, e.g. by recording their highest issued pending numbers as handled and answered in the transaction.
5. Release the checkpoint on confirmed terminal exit, victory or Run replacement. Preserve existing entry, completion and abandonment APIs. Register the narrow operation through the current factory and group. Buffer owners implement capture and replacement, the existing battle lifetime owns pinned definitions, and Flow owns sequencing. There is no parallel mutable Run or rule calculation in the UI.

## Ordinary defeat decision

Introduce one player decision between ordinary combat defeat and permanent Run termination. Keep the terminal action, its final presentation and the fact that the battle was lost. Core publishes a pending ordinary defeat tied to the battle instance. The Run remains in progress and the retained battle accepts only a terminal choice. A menu request issued before defeat cannot act as that choice, even if its battle ID still matches.

| Player choice | Core result | Flow and View handoff |
| --- | --- | --- |
| Restart current stage | Consume the pending decision and reinstall the same entry checkpoint atomically. Publish a fresh battle ID. | Dismiss the defeat choice and display the opening deployment state. |
| End Run | Commit the pending defeat receipt, Run summary and terminal cleanup once using the existing settlement owners. | Finish battle cleanup and follow the existing summary and lobby flow. |

The terminal command and completion are currently validated and installed together. Model the pending choice explicitly in the terminal publication contract. Preserve terminal-action settlement once, including changes already made by that action. Defer Run receipt installation, summary publication, trait-growth clearing and battle teardown until the player ends the Run. Gameplay commands and automatic steps must be rejected while the choice is pending, even though the Run is still in progress. Gate the decision by expected battle instance and pending state so that a late confirm after retry, a double click, or a retry after finalization cannot apply twice.

Today `CombatEndUI.Present` delegates defeat to `EndingRunSummaryUI.Present`, which displays gold spent, fame earned and enemies defeated. Keep this a single screen. Show the two choices and the same statistics after the final presentation, using a read-only projection of the live Run totals. On End Run, commit the summary and continue to the lobby with that click. Reserve `LastSummary` for committed history. The Core phase defines these facts and commands. The LifeCycle and View owners handle the buttons, display state, input reattachment and callback lifetime.

Enable the new terminal behavior only when a choice-capable Plan and UI are wired together. Existing callers retain immediate settlement by default. Expose pending defeat separately from committed completion to the participating caller. The terminal transaction may prepare a receipt, but only the finalization transaction installs it. The pending fact blocks teardown as well as ordinary play. Exercise a caller using the existing immediate path and a choice-capable caller before enabling the latter in production.

An alternative would keep today's immediate Run termination and reopen it from the result screen. That would require undoing an already visible summary and receipt, recovering cleared growth state, retaining the checkpoint past teardown and accounting for other readers that have observed the Run end. Deferring the irreversible publication gives both buttons a single, bounded decision point.

## Change and verification scope

Core decides eligibility from the authoritative outcome and its reason. Combat Buffer owns the pending terminal proposal. Run Buffer owns the committed receipt and summary. Flow reads those facts and owns the order of Jobs. View owns input submission, presentation acknowledgement and screen callbacks. The entry checkpoint is historical data and is never used as a current-state read model. Immutable opening facts and definitions may be shared by reference. The pending screen reads the existing Run counters through a projection.

Use the current JMH registration and binding path in `CombatSystemFactory`, `InGameCoreSystemGroup` and `BufferSystemGroup`. Register each provided service interface once (FW-001), register each concrete lifecycle module once when required (FW-002), and complete registration before the owning Builder builds (FW-003). Read and write through the owning contracts (FW-004). The public command accepts an attempt ID and intent. Only the transaction sees the private store interfaces. A change to a button therefore affects the caller, and a change to an item's internal representation affects its owner and restore tests. A new writable store requires an explicit transaction dependency and cross-store coverage. [Framework programmer guide](../../../Assets/ProjectL/Script/Systems/Documentation/framework-programmer-guide.md)

The menu version touches battle entry/lifetime, the Buffer stores written during combat, service assembly and the caller contract. Adding the defeat choice also changes terminal publication, Run finalization and the Plan's ordering around the result screen. Attack, movement, enemy AI and stage progression rules continue to calculate outcomes through their existing owners. A future effect writing a new persistent store must include that store in checkpoint coverage. A new move using existing covered state needs no restart-specific rule.

Acceptance evidence for implementation:

- Enter a later node with non-default HP, inventory, balances and Run statistics. Consume an item, gain rewards, lose HP and change the board. Restart twice. Compare gameplay values, participants, draw and item RNG with first entry, and verify new battle IDs and fresh revisions.
- Restart with a queued command, preview, prepared enemy action and pending playback. Only the new attempt may handle later work. A stale request, repeated click, invalid visit or failed prepare cannot partly restore data.
- Lose by an ordinary defeat condition and finish its presentation. Verify that the Run is still active, ordinary play is blocked and prior committed summary history is intact. Retry, win and verify only the successful attempt counts.
- Lose again and confirm End Run twice. Observe one receipt, one summary, ordinary cleanup and the existing destination. Exercise voluntary abandonment, ordinary victory and final victory separately. Include the existing Core/CoreIntegration completion, reward, item seed/publication and advance regressions, followed by Plan and user-run Unity acceptance for both entry points.

The two Core review points are the entry checkpoint with menu restart, then pending ordinary defeat with both choices. LifeCycle and View wiring is a handoff condition for production activation.
