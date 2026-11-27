# Current combat stage restart implementation plan

**Goal.** Restore the original deployment state of the current visit in the same Run. The in-combat menu and ordinary defeat screen share one restore transaction. Voluntary abandonment keeps its current Run-ending behavior.

**Architecture.** Core decides which intent is legal. Buffer owns the opening checkpoint, live facts and atomic publication. LifeCycle sequences Jobs and View handles input and presentation. **Stack:** Unity 6000.0.73f1, C#, JMH Framework, NUnit EditMode. [Approved design](../specs/2026-11-27-current-combat-stage-restart-design.md)

**Execution.** Two phases, two tasks each. Stop for review at each phase boundary. For inline execution use `superpowers:executing-plans`. Checked tasks have implementation and EditMode evidence below. UI code, scenes and View tests belong to the receiving team.

## Ownership and change boundaries

Paths below use `Assets/ProjectL/Script/Systems` as their base. Buffer files are under `RuntimeSystem/BufferSystems`. Core combat services are under `RuntimeSystem/InGameSystem/CoreSystem/CombatSystem`.

| Owner and source files | Responsibility in this change |
| --- | --- |
| `Core/BattleTransactions.cs`, `Core/BufferSystemGroup.cs`, `Combat/CombatStateBuffer.cs`, `Character/CharacterBuffer.cs` (Buffer) | The battle transaction captures the entry once and coordinates replacement. The combat and character stores supply immutable values or private copies, validate the proposed replacement and rebuild their own projections. |
| `Currency/CurrencyBuffer.cs`, `Fame/FameBuffer.cs`, `Run/ItemInventoryBuffer.cs`, `Run/RunProgressBuffer.cs` (Buffer) | Restore balances **and** Run accumulators, inventory and kills to entry values. Keep pre-stage fame, earlier-stage progress and previous committed summary history. Each store owns its representation. |
| `BattleLifetime.cs`, `BattleEntryService.cs`, `CombatTransitionPublisher.cs`, `BattleCompletionService.cs` (Core), `Core/BattleCompletionTransaction.cs` (Buffer) | Lifetime binds the pinned definitions to the active ID. Publication classifies an ordinary defeat once. Completion uses the existing receipt, summary and growth-cleanup owners. |
| `Factory/Runtime/InGame/Core/{CombatSystemFactory,InGameCoreSystemFactory}.cs`, `RuntimeSystem/InGameSystem/CoreSystem/InGameCoreSystemGroup.cs`, `ServiceKeys/Runtime/InGame/Core/InGameCoreSystemServiceKey.cs` | Assemble and resolve the attempt service. The factory supplies the defeat-choice capability when building a compatible runtime. |

**SSOT and SOLID review.** Each live value has one Buffer owner. The checkpoint describes the past. A pending defeat stores its terminal proposal once and projects its public read data from that proposal. SRP assigns eligibility to Core, atomic installation to Buffer and presentation timing to Flow. OCP keeps the restore operation independent of individual attacks, items and gimmicks that use covered stores. LSP preserves ordinary entry, committed completion and legacy caller behavior. ISP exposes attempt commands and read-only facts separately. DIP supplies the existing read/write sinks to consumers. Internal checkpoint data stays private.

**JMH review.** Follow FW-001 through FW-004 and FW-016. Register the attempt interface in the existing factory, bind Buffer sinks at the existing PostBind boundary, register each participating module once and build the group once. Keep gameplay rules out of the factory and Unity references out of pure Core contracts. The receiving Plan submits Jobs, and UI uses its existing input and UISystem contracts. [Framework architecture](../../../Assets/ProjectL/Script/Systems/Documentation/framework-architecture.md) · [Programmer guide](../../../Assets/ProjectL/Script/Systems/Documentation/framework-programmer-guide.md) · [Change independence, §4.6](../handoffs/2026-09-30-combat-view-design-session-handoff.md)

**Review focus.** Check a later-stage opening (A1), repeated resets and stale inputs (A2), last-action rewards and old summary history (B1), a menu request racing defeat (B2), and duplicate or early defeat choices (B2).

## Phase A — Entry checkpoint and menu restart

### A1. Capture and restore one original opening

- [x] Start with a failing CoreIntegration scenario in `Assets/Tests/EditMode/CoreIntegration/CombatStageRestartTests.cs`. Use test-owned entry data and capture expected values immediately after successful `BattleEntry.EnterBattle`, before the first placement. `ConfiguredMovementBattle` normally submits placements inside its constructor, so expose that observation point in the fixture or enter directly. Seed nonzero Run totals, carried HP, souls and shared inventory.
- [x] Extend the selection-bearing `BattleTransactions.PrepareBattle` transaction to prepare the checkpoint from the validated opening and install it only after successful validation. Include the selected visit, immutable combat state (including item and environment RNG), participant order, character combat and owned data, inventory, both balances and accumulators, and kills. Keep the definition in `BattleLifetime`. Preserve existing preparation overloads and report an unavailable checkpoint for an unsupported direct setup.
- [x] Implement the internal replacement in that transaction. Prepare every store's replacement, old-input cutoffs and the next battle ID before the first write. Reuse the inventory expected-to-final change; use restore-specific balance operations to avoid charging or earning the difference. Rebuild character views from restored persistent and combat state, drop spawned records and preserve identity/revision freshness. Keep the original checkpoint across retries. Release it on victory, committed exit or Run reset, including `ProgressTransactions.ResetRunProgress`.
- [x] Prove exact opening equality after spending resources, consuming an item, scoring a kill and changing the board. Exercise two restarts, a failed entry and a rejected replacement. A failure preserves the live attempt, old ID, counters and definition binding. Earlier node progress and the selected deck survive.

### A2. Expose and isolate a new attempt

- [x] Add `IBattleAttemptService.RestartCurrentBattle(long expectedBattleInstanceId)` in the Core combat service folder and export it through the factory, group and service key. Return a typed result with acceptance, rejection reason and the new ID on success. Validate Run, visit, live attempt and eligibility at execution. An accepted call rebinds the already-pinned definition to the new ID. Use the existing entry and settlement services for their current roles.
- [x] Complete the numbering contract in `BattleTransactions` and `CombatStateBuffer`. Keep result sequences monotonic, drop the previous attempt's latest result, history and preview, and advance the handled/answered cutoffs through old queued requests using the read sink. Core does not write the View input queue. Validate old prepared work against the new instance even when query revisions coincide. The caller suspends submissions, finishes in-flight presentation, cancels prepared advance and resumes on the new instance.
- [x] Prove that a duplicate old-ID restart, old queued placement and preview, and a prepared enemy step have no effect on the new attempt. The first newly issued command executes once. Verify normal abandonment, immediate ordinary defeat, normal victory and final victory still follow existing completion contracts.

**Phase A review.** Run the focused restart, item seed/publication, reward publication, command publication and advance tests, then both Core assemblies. Record XML counts and failures. Demonstrate restart through the exported Core service and stop for review.

## Phase B — Ordinary defeat decision before teardown

### B1. Publish ordinary defeat and retain its battle

- [x] Add a failing comparison in `Assets/Tests/EditMode/CoreIntegration/CombatDefeatDecisionTests.cs`. In a choice-capable fixture, publish a real lethal action and observe its final result and sequence once, a retained battle, an in-progress Run and an intact prior `LastSummary`. In a default fixture, the same action still commits defeat immediately.
- [x] Give the Core composition an explicit, default-off ordinary-defeat-choice capability. In `CombatTransitionPublisher`, route an accepted ordinary defeat to pending settlement using the existing validated outcome and progression proposal. Use one Core classification for both command and automatic results. Voluntary abandonment, ordinary victory and final victory take their established routes.
- [x] Publish the terminal action and pending fact atomically through `BattleTransactions`. Expose `PendingDefeat` on the combat read sink with battle ID, stage identity, outcome/reason and final result sequence. Keep committed `Completion` empty while pending. The existing terminal proposal may carry a candidate receipt. Only finalization installs it. The final action's HP, souls, rewards, inventory and statistics publish once. Keep growth and prior summary history until End Run. Project screen statistics from their current Buffer owners.
- [x] Guard command, preview, advance, prepared publication, direct gameplay writes, abandonment and normal teardown while pending. Exercise the existing `CombatCommandService`, `CombatPreviewService`, `CombatAdvanceService`, `BattleCompletionService` and Buffer write guards. Verify that attempts to progress or clean up cannot hide the final result or settle the Run early.

### B2. Resolve exactly one choice and hand off the caller contract

- [x] Add `ResolveOrdinaryDefeat(long expectedBattleInstanceId, DefeatChoice choice)` to the same attempt service; choices are `RestartStage` and `EndRun`. Check the expected instance, pending proposal and acknowledgement of its final result sequence using the existing presentation read sink. Reject early, stale, duplicate or conflicting requests before any write. `RestartCurrentBattle` remains the menu intent and must reject an ordinary defeat that won the race on the same instance.
- [x] For restart, consume pending state **inside A1's restore transaction**. For End Run, validate the pending proposal and publish committed completion, Run receipt, summary and growth cleanup once through the existing completion owners. Do not replay the terminal action or reapply its character/soul changes. The caller then uses the existing `EndBattle` cleanup. Verify retry → win, retry → lose again → end, both double-click orders, and explicit abandonment with the capability enabled.
- [x] Deliver the LifeCycle/View contract with the phase review. After terminal playback is acknowledged and presentation is idle, the Plan may show the two choices with the battle retained. Dispatch the selected intent through one serialized Job. On restart refresh from the new battle ID. On End Run complete cleanup and return to the lobby from the same confirmation. The existing `CombatPlan.Settle` calls `CombatEndBattleJob` before `CombatCompletionJob`, and `CombatEndUI` requires a committed summary today. Keep production on immediate settlement until those consumers support the pending fact. The Core test fixture opts in independently.

**Phase B review.** Run the focused decision, completion publication, transition publisher and Phase A suites, then both Core assemblies. Record pending and committed observations separately. Hand off player-visible checks for both buttons, final playback ordering, input reattachment, lobby return and abandonment. Stop for review.

**Verification invocation for both phases.** Use Unity 6000.0.73f1 EditMode via the approved AppData-enabled launch path. Supply `-runTests -testPlatform EditMode -assemblyNames "ProjectL.Tests.Core;ProjectL.Tests.CoreIntegration" -testResults "<phase-output>/results.xml"` for the full regression, and `-testFilter` with the named fixtures for focused runs. Require a completed XML report, both intended assemblies, nonzero executed counts and zero failures to report a green phase. Record unrelated failures separately from focused results.

## LifeCycle and View handoff

| At the serialized Job boundary | Read or call | After acceptance |
| --- | --- | --- |
| Combat menu | Capture the current battle ID when requesting restart. Suspend submissions, finish playback, then call `CoreGroup.BattleAttempt.RestartCurrentBattle(id)`. | Discard old UI requests, pending callbacks and presentation state. Refresh from the returned ID and resume deployment input. A menu intent that loses a race with ordinary defeat is rejected. |
| Ordinary defeat | Read `CombatStateReadSink.PendingDefeat`. Wait until presentation is idle and its final sequence has been acknowledged. Read totals using `IBufferQuery.TryReadPendingDefeatStatistics(id, out statistics)`. | Show the two choices before scheduling teardown. Keep the ID from the presented decision. |
| Restart from defeat | Call `CoreGroup.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.RestartStage)`. | Use the same successful refresh as the menu. |
| End Run from defeat | Call `CoreGroup.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.EndRun)`. | Consume committed completion, use the existing `EndBattle` cleanup and lobby destination. The choice is the player's confirmation, so it also closes the defeat screen. |

Only act on an accepted result. The two restart calls share the entry checkpoint and return a fresh ID. A rejected request carries a failure reason and ID zero. Core preserves result numbering and skips old queued inputs, while View owns its queue and presentation acknowledgement. The existing production composition keeps `InGameSystemFactory.CreateComposition(..., allowOrdinaryDefeatChoice: false)`. The receiving composition can opt in once its Plan and screen support the table above. Voluntary abandonment continues through `BattleCompletion.AbandonBattle()`.

## Implementation evidence, 2026-11-27

Both Core phases ran in Unity 6000.0.73f1 EditMode. The final run executed both named assemblies. All 15 cases in the three new restart/decision fixtures passed.

| Assembly | Passed | Failed | Ignored |
| --- | ---: | ---: | ---: |
| ProjectL.Tests.Core | 6,890 | 0 | 14 |
| ProjectL.Tests.CoreIntegration | 1,442 | 0 | 12 |
| Total | 8,332 | 0 | 26 |

The initial restart test failed on the missing service. During regression, adding a serialized public outcome property changed eight frozen parity comparisons. Changing the predicate to a method preserved the published snapshot shape. Independent review also reproduced a direct roster acquisition while an ordinary defeat was pending. The character write sink now checks the live combat Buffer before installing the acquisition. Both regressions passed in the final run.

XML on the verification machine: `C:/Temp/ProjectL-stage-restart-79e17ef9-2fd4-4f42-81e9-31d6d16c895a/results.xml`. Menu buttons, result-screen presentation, input reattachment and PlayMode acceptance remain with the LifeCycle/View integration owner.
