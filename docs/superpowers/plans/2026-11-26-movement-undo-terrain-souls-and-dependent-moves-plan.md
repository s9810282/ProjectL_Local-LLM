# Movement Undo Expansion — Phased Implementation Plan

**Goal.** Let a player undo weak-ground entries, soul collection and eligible healing. When a unit withdraws a Ground Compaction trail, return every later mover that needed its extra range. One request must either restore the entire group or leave the battle untouched.

**Design.** [Movement undo for weak ground, souls, and Ground Compaction](../specs/2026-11-26-movement-undo-terrain-souls-and-dependent-moves-design.md). This design supersedes the earlier planner PDF on Ground Compaction.

**Delivery scope.** The Core owner delivers the three phases, including a small compatibility edit to existing combat playback and the [Core-to-View handoff](../handoffs/2026-11-26-movement-undo-expansion-core-view-handoff.md). The intended View edit is in `CombatPlacementBatchPlan.Build`. The View owner receives broader presentation work if required. User-run Unity acceptance is tracked separately from Core regression results. All three Core phases are implemented and verified. Use Unity 6000.0.73f1 and Korean code comments. The user authorized all three review points in this run. The user owns commits and pushes. Mine and sheriff badge removal is a separate change.

## Three review points

| Phase | What must work at the review | Verification boundary |
| --- | --- | --- |
| 1. Commitment and weak ground | An eligible move can restore weak ground or an empty cliff in either cancellation order. Attacks, damage, burns and tornadoes respect the design. | Core rule and normal Buffer publication, measured against the starting checkout |
| 2. Souls and recovery | One undo restores the original souls, actual healing, growth and records, including when the move also changed weak ground. | Character, field and combat stores agree after success and after rejection |
| 3. Ground Compaction and playback compatibility | Undo A publishes the ordered returns of the movers who needed its extra range. Existing playback recognizes a swap inside any return group. | Public Buffer evidence, a narrow playback edit, full Core regressions and Unity handoff |

Baseline measurement and final Core verification are tasks inside these phases. One review follows each phase.

**Decisions during execution.** Within an authorized phase, use the design examples to resolve routine implementation choices, diagnose regressions, and record the outcome at phase review. The expected assertion changes for weak ground, soul collection, burn entry and short packed-ground departures are in Core tests authored by GwonCheonmyeong, as verified in the current checkout. Wider presentation work goes to the View handoff. Ask during a phase only when proceeding requires a change to an agreed gameplay rule or ownership contract, an otherwise unapproved change to another author's behavioral test, or a user decision that investigation cannot resolve.

## Architecture and review rules for every phase

Use the [Framework architecture](../../../Assets/ProjectL/Script/Systems/Documentation/framework-architecture.md), [Framework programmer guide](../../../Assets/ProjectL/Script/Systems/Documentation/framework-programmer-guide.md), and [project design criteria §4, especially §4.6](../handoffs/2026-09-30-combat-view-design-session-handoff.md).

| Fact or decision | Owner and contract |
| --- | --- |
| Current battle facts | Buffer owns installed state. Core reads command inputs and proposes transitions. A checkpoint contains historical evidence for an inverse, never a second live terrain, soul, character or turn state. |
| What to restore | The terrain, collection, health, and movement-allowance rules own their respective calculations. The undo policy selects eligible moves and composes their contributions. Availability, execution, and publication validation use the same Core decision. |
| Publication | The existing battle transaction prepares character, field, combat and other affected stores, checks the revision, then installs them. Store-level checks enforce valid identities, transitions, and write scope. No formula for growth, terrain stacks or range belongs in a Buffer setter. |
| Player input and display | The existing input submits one selected-unit undo with the expected battle, turn and move identity. The existing Job processes it. View reads the published result and snapshots. No per-unit resubmission, direct write, or InGame DB lookup from View. |

**SOLID review.** SRP: changing soul growth must lead to its owner, not to movement or presentation code. OCP: extend the existing effect and result contracts at their actual consumers. LSP: an old one-move result and a two-person Position Swap must still satisfy their original guarantees. ISP: playback needs ordered returns and their event association; it does not need departure history. DIP: consume existing rule and sink contracts through the current composition root. Keep FW-001–004 registration, builder and ownership rules, FW-007 submission, FW-013 typed publication and FW-016 runtime order. No new service or Job is required. At each review, name which owner changed, what adjacent contract a developer must understand, and which regressions that connection requires.

**Verification protocol.** Use test-owned battle inputs. For Core changes, reproduce the narrow behavioral difference first, then run the focused Core and CoreIntegration fixtures named below. Run Unity through the approved AppData-capable path. For focused EditMode checks use `-runTests -testPlatform EditMode -testFilter <fixture-or-method> -testResults <phase-xml>`. For the full comparison run each assembly with `-assemblyNames ProjectL.Tests.Core` or `-assemblyNames ProjectL.Tests.CoreIntegration` in place of the filter. Keep the XML and editor log outside Assets. Use the repository's View policy for presentation changes: no new View tests, no combat View MSBuild, and user-run Unity compilation/playback. Obtain approval before altering another author's behavioral tests. Record the actual result or the item awaiting user verification; do not substitute an old result for a run.

## Phase 1 — Commitment boundaries and weak ground

### 1A. Capture the starting behavior

- [x] Follow one request from `CombatMovementUndoInput` through `MovementUndoCalculator.Evaluate/Calculate`, `MovementUndoPolicy.Reconcile/ValidatePublication`, `BattleTransactions`, and playback. Record the single-move token, state revision, result, and emitted return events for an ordinary move and a swap.
- [x] Run the full EditMode assemblies `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration` on the starting revision. Record revision, existing worktree changes, counts, failing test names, and result XML. Identify authored fixtures whose expectations intentionally change in the following phases.
- [x] Mark the baseline differences: weak ground and collected souls currently commit a move; new/refreshed fire can produce an undo receipt; even a short departure from packed ground currently commits its producer. Record existing controls for global attack invalidation, independent returns, blocked origins and paired swaps.

### 1B. Enforce commitment boundaries

**Owners:** `MovementUndoPolicy.cs`, `MovementEffectUndo.cs`, and the existing stage-gimmick entry/receipt contracts. `CombatChangeEvidenceReader.cs` and health execution evidence identify what actually happened.

- [x] Keep attack invalidation global for ordinary attacks, skill attacks, and executed reaction attacks. Preview and rejection preserve earlier records. A new eligible move after an attack may receive a fresh record.
- [x] Classify tornado throws, actual damage, new/refreshed burn, death and terminal outcomes before creating an inverse. Inspect the executed changes across the whole move, including a swap passenger or secondary recipient. Damage followed by healing cannot become an eligible net-zero move. Preserve existing guards for consumed protection and unsupported side effects.
- [x] Replace the old fire-undo expectation for meteor and black-flame entry. Distinguish an actual status change from crossing a flame while an existing, longer burn remains unchanged. Keep the normal fire application, tornado execution, and ordinary Position Swap behavior.

**Boundary checks:** `MovementUndoBarrierTests`, `MovementUndoLifetimeTests`, `MeteorGimmickTests`, `WhiteFlameGimmickTests`, `PositionSwapUndoTests`, and the public attack/token cases in `MovementUndoPublicationTests`. Verify rejected requests preserve all stores and revisions that are expected to stay stable.

### 1C. Restore weak ground and empty cliffs

**Owners:** `WeakGroundCalculator.cs`, `StaticTerrainFact.cs`, `MovementEffectReceipt.cs`, the undo policy and the combat store's terrain validation. `StaticTerrainFact.Collapse()` produces an ordinary cliff without the former threshold and count. Capture that evidence while it exists.

- [x] Associate actual registered entries with the move identity and terrain source. Preserve the source's configuration and exact pre-collapse count, including multiple entries in one command. Count each participant only where the forward terrain rule counted an entry.
- [x] Implement the terrain owner's inverse against the **current** source. Remove only the cancelled entries. Carry the adjusted evidence forward for surviving moves so either cancellation order remains valid. Distinguish a cliff produced by this weak ground from an original cliff, a filled cliff, or an unrelated replacement.
- [x] Allow this inverse through `MovementEffectUndo`, origin guards, result evidence and Buffer validation only when the recorded source and entries prove it. Keep `IsGroundSuccessor` strict for forward writes. Recompute return eligibility on the projected terrain and occupancy; suppress arrival triggers during restoration.

**Phase 1 gate:** exercise the design's threshold-three example in both orders, two sources on one path, swap entries, duplicate undo, empty collapse, fall death, source replacement and a forged count or threshold. Use `WeakGroundMovementTests`, `MovementUndoBarrierTests` and `MovementUndoPublicationTests`. Compare the public tile, unrelated unit, move token and revision after each operation.

## Phase 2 — Souls and actual recovery

**Owners:** `MovementProjection.cs`, `SoulEffectCalculator.cs`, `SoulGrowthState.cs`, `RampageApplication.cs`, `CharacterStageRecord.cs`, `CombatHealthEvidenceValidator.cs`, `CharacterBuffer.cs` and `CombatStateBuffer.cs`.

- [x] Use the existing path/arrival collection and health evidence to identify each consumed soul and its recipient. Preserve original IDs, cells, sources, lifetimes and heal values. Record actual per-recipient recovery after the cap and any Rampage history erased by that change. Avoid double-counting a heal reported both as soul collection and as a health step.
- [x] Restore count and derived attack/max HP through the growth owner. Restore actual health, recovery statistics and persistent Main health where applicable. Apply the same receipt-bound recovery reversal for direct healing of an eligible character or ordinary structure. Only voluntary movers receive movement refunds. Recheck the recipient before undo so unrelated subsequent changes survive or cause a safe rejection.
- [x] Extend the command-specific preparation route. Today `PrepareSoulField` rejects reintroducing an absent old ID and character-record validation constrains decreases. Accept only the exact inverse proved by this command; preserve ordinary field writes, source identity, ID allocation and health-chain validation. Restore a soul under a later occupant without replaying collection. Prepare every affected store before the first install.

**Phase 2 gate:** multiple souls on path/arrival, zero and capped healing (98/100 → 101/101 → 98/100), Main and other recipients, Rampage accumulation, and B crossing or occupying the empty cell after A. Combine soul pickup with weak-ground collapse and with a later damaging step. Reject a changed ID/lifetime, extra recovery, stale recipient or failed late preparation with zero partial installation. Use `ArtifactSoulBufferCalculationTests`, `CombatStageRecordTests`, `MovementUndoBarrierTests` and `MovementUndoPublicationTests`.

## Phase 3 — Ground Compaction, playback compatibility and handoff

### 3A. Define a return group that can contain a swap

**Core/Buffer owners:** `MovementUndoResult.cs`, `CombatCommandTransition.cs`, `CombatResult.cs`, the combat and character stores, and `BattleTransactions.cs`.

- [x] Add an ordered collection of per-move restoration facts to the existing result. Each carries its move identity, voluntary actor, participants, receipts and action settlement. Associate each group with its actual return events. The selected move supplies existing top-level fields even when it is applied last. Construct a one-entry group for existing single-move and swap callers.
- [x] In Core result validation and Buffer preparation, validate each group's ownership, event order, action refund and recorded distance. Validate the aggregate character/field result once. The current character store singles out one refund actor; migrate that check to the authorized per-move settlements. Guard against duplicate move IDs, duplicate refunds and underflow.
- [x] Publish explicit per-move event associations. Cover both a selected swap with another mover and a selected single move with a dependent swap through the public contract. Give the View owner a result example for each shape.
- [x] **Core owner, limited View edit:** adapt `CombatPlacementBatchPlan.Build` to identify the two `Returned` events of each published swap within its own move group. Reuse the existing pair playback and ordinary return path. Preserve the existing single-swap result shape. Keep eligibility, command submission, and trait calculations in their present owners. Hand off any broader presentation changes.

**Contract checks:** use `MovementUndoContractTests` to verify ordering and event-to-move attribution on a constructed group, and `PositionSwapPublicationTests` for the existing single-swap path. The positive grouped publication test runs against a real dependent movement in 3B. Do not relax publication validation to accept an invented group.

### 3B. Resolve dependencies and publish one atomic return

**Owners:** `GroundCompactionTraitRule.cs`, `VoluntaryMovementRules.cs`, `MovementUndoState.cs`, `MovementUndoPolicy.cs`, `MovementUndoCalculator.cs` and the existing atomic publication route using the 3A contract.

- [x] At an executed departure, capture the historical inputs used by the existing allowance rule, the identities and bonuses of the active packed-ground sources there, and the **distance actually spent**. Current maximum-only source selection is insufficient when a weaker overlapping trail would still cover the route. Share the allowance calculation for normal movement and historical reevaluation, including slow and Rampage. Rejected routes and previews create no dependency evidence.
- [x] Replace the eager producer commitment on any departure. Starting with the selected move, scan surviving later moves in execution order, removing the contributions of all moves selected so far from each historical departure. Include a move exactly once when its remaining allowance falls below its spent distance. When an alternative provider was undone previously, exclude it as well. Preserve evidence for a committed consumer while an earlier producer is still undoable; clear it at global commitment boundaries.
- [x] Build one candidate in reverse execution order. Restore each included move's participants, terrain and souls against the projected intermediate state; perform final position-effect reconciliation through the existing placement rules. Reject the whole request if a required consumer is committed, an origin remains occupied by an outsider, or any receipt/token is stale. An origin vacated by an earlier return within the same group is available. Use this candidate for availability and execution, and revalidate it at publication.
- [x] Replace the short-departure regression with separate cases for base-range travel and genuinely extended travel. Verify A supplies B and C, B supplies D transitively, two equal or unequal alternatives, an already undone consumer, and a partially completed route. Also try removing two interchangeable producers on successive requests when a committed consumer needs one of them.

**End-to-end checks:** through the public command path, one Undo A restores A/B/C and their respective action uses and distances. An independent D retains position and token. A dependent swap keeps its passenger's pre-existing action. Unblocking a temporary obstruction can enable the whole return; submitting the consumed token again has no effect. Use `VoluntaryMovementAllowanceTests`, `MovementEffectUsageTests`, `PositionSwapUndoTests`, `MovementUndoLifetimeTests`, `MovementUndoPublicationTests`, and `MovementEffectCombinationPublicationTests`.

### 3C. Run the regressions and hand off Unity acceptance

- [x] Repeat the two full Core assemblies from Phase 1 and compare failing test identities, skips and totals. Include targeted evidence for mixed weak ground + souls + dependent swap, a committed consumer, attack resetting all tokens, and atomic rejection after character preparation. Report any pre-existing failures independently.
- [x] Update the handoff with the delivered API names, revision, event order, compatibility edit and one public-command example. Leave Unity compilation and playback for the user. Record any presentation issue requiring broader changes for the View owner.
- [x] Record revision, focused/full results and manual observations. Review one change per owner: terrain threshold, soul recovery, packed-ground allowance and swap playback. Verify each needs only its actual rule and integration contract. List any remaining user-side compilation or PlayMode checks explicitly.

**Phase 3 gate:** Core rule and atomic Buffer publication evidence cover the design examples, the narrow playback adaptation is in place, and the handoff lists the manual checks and their status. Player-facing acceptance remains open until verified in Unity.

## Implementation record · 27 November 2026

The starting workspace was `feature/Cheon/Core/NewCombatSytem` at `c204415307881bfd247f4c0035fe0a0f3eec1dd9`. It already contained changes to Haboob, its tests, preview serialization, a DB test, an FMOD catalog, a handoff and untracked plans/output. Both assembly filters ran together in Unity 6000.0.73f1 EditMode. Baseline XML recorded Core 6,855 passed / 14 skipped and CoreIntegration 1,408 passed / 12 skipped, with zero failures.

| Review point | Change boundary and verification |
| --- | --- |
| Commitment and terrain | The terrain rule counts the entries evidenced by the forward move. The collapsed source retains its weak-ground identity and count. A proven change updates the expected source for remaining moves. Both orders of a shared collapse, two sources, swap passengers, stale replacements, occupied cliffs, damage followed by healing, unchanged burn and refreshed burn have Core or Buffer coverage. |
| Collection and recovery | The collection owner supplies count-derived stats in both directions. Each movement receipt ties the original souls, HP change and Rampage history to its recipient. The stage record tracks actual movement recovery for owned characters. Tests exercise zero and capped healing, persistent Main HP, ordinary structures, a later occupant and forged restoration. |
| Dependencies and playback | The normal movement allowance rule also evaluates the recorded departure inputs. Core follows only dependencies made necessary by the lost range and prepares their returns in reverse order. Position-dependent traits are reconciled once against all final occupants. The Buffer verifies one composed proposal. The View reads the published event index for each swap. Tests cover two dependents, an independent token, overlapping trails, a committed consumer, temporary blocking and both grouped swap shapes. |

The public request still takes the selected actor, battle, controller turn and original move command number. In the single case the original result fields and one or two returned participants are preserved. The grouped shape and Unity observations are in the [Core-to-View handoff](../handoffs/2026-11-26-movement-undo-expansion-core-view-handoff.md).

Final EditMode verification ran only the two requested assemblies. The 26 skipped test identities match the baseline.

| Assembly | Total | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: | ---: |
| ProjectL.Tests.Core.dll | 6900 | 6886 | 0 | 14 |
| ProjectL.Tests.CoreIntegration.dll | 1437 | 1425 | 0 | 12 |

After a duplicate import was removed, Unity recompiled the final source and reran the undo barrier, result contract, and public publication fixtures. All 63 Core and 54 CoreIntegration cases passed. The focused XML is in `C:/Temp/ProjectL-undo-source-check-adca46db-7c23-4459-9223-a4ff0fe354c3/results.xml`.

**Review follow-up (27 November 2026, uncommitted).** The review of `887428324` found that a contributor to a weak-ground collapse stayed undoable after another move fell into the resulting cliff, so its undo restored the ground while the fall death remained. `WeakGroundCalculator.CommitFallenSources`, called from `MovementUndoPolicy.Reconcile` after the evidence pass, now commits every pending move holding an entry receipt for a source named by a `CombatFallEvent` (characters and obstacles). `WeakGroundMovementTests.FallIntoCollapsedGroundCommitsEveryContributingMoveOnly` failed before the change and passes after it; a move that crossed other ground keeps its token. Both assemblies then ran in full: Core 6,901 total / 6,887 passed / 0 failed / 14 skipped, CoreIntegration 1,437 / 1,425 / 0 / 12, with the same 26 skipped identities. The run used the working tree, which also held unrelated uncommitted Haboob changes. Evidence: `C:/Temp/ProjectL-fallcommit-repro/` and `C:/Temp/ProjectL-fallcommit-full/`.

The same review found that existing playback treated the inverse `HealthChanged` of an undone pickup or heal as a hit (damage number, hit reaction and sound). The limited View edit in `CombatSceneEventPresenter` now applies those events of an `UndoMove` result as facts only. Following the View policy, no View test was added and no MSBuild was run. The next full run of both assemblies recompiled `ProjectL.Systems` and matched the totals above with zero failures (`C:/Temp/ProjectL-undoheal-full/`). Unity PlayMode confirmation of the handoff's capped-pickup check remains with the user.

The third finding was latent: in a receipt-free grouped result, `MovementUndoResult.IsRecomputedEligibility` accepted a state event for a unit that was a participant of any other move. It now accepts only units that participate in none of the grouped moves. `MovementUndoContractTests.GroupedReturnAcceptsRecomputedStateOnlyForNonParticipants(true)` failed before the change; both cases pass after it. In the following full run (`C:/Temp/ProjectL-recompute-full/`) every movement-undo, weak-ground, soul, swap and flame fixture passed. Nine shop and training tests failed (`ShopPurchaseRuleTests`, `TerminalRankTrainingTests`, `TrainingGroundCommandTests`, `TrainingGroundPurchaseTests`, `RunGoldJourneyTests`). These files and their rules were being changed at the same time by a separate repeat-facility-purchase task in the working tree. This change does not touch them.

Local Unity evidence is in `C:/Temp/ProjectL-undo-baseline-37c3722c-41d2-4e4c-aa76-86d153b8016b/` and `C:/Temp/ProjectL-undo-complete-2b0df948-1b85-407a-9afa-193d7242502b/`. Each directory contains `results.xml` and `editor.log`. Focused regressions reproduced the initial differences and the review findings before their fixes, including out-of-route healing and a pickup attributed to a stationary unit. Manual combat View compilation and PlayMode acceptance remain with the user.
