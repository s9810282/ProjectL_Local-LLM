# Movement undo for weak ground, souls, and Ground Compaction

**Project L · Combat design · 26 November 2026**

**Status:** Design for review. The examples below describe the intended behavior.

This revision supersedes the earlier planner PDF's statement about retaining the old Ground Compaction departure rule.

## Player-facing rules

| Situation | What the player sees |
| --- | --- |
| A and B cross the same weak ground | Either unit can undo first. Only the entries made by the cancelled move are removed. An empty cliff becomes weak ground again when the remaining count drops below the collapse threshold. |
| A collects souls along a path | Undo puts those souls back on their original cells and reverses the growth and healing from that collection. |
| A lays packed ground under B and C. Each travels one cell beyond its normal reach | Selecting **Undo A** returns **A, B, and C** to their respective starting cells in one action. Each mover recovers its own movement action. |
| B leaves A's packed ground but could have travelled the same route without it | Undoing A leaves B in place, provided the usual return-cell and effect checks are satisfied. |
| A unit is thrown by a tornado, receives a new or refreshed burn, or takes damage during its move | That move is committed. The player cannot use an earlier producer's undo to bring it back. |
| Any unit executes an attack | Every earlier pending move is committed, including moves by unrelated allies. A skill attack or an actual reaction attack also closes the window. Previewing or rejecting an attack keeps the window open. A later eligible move can start a new undo record. |

Position Swap retains its paired return. Independent moves retain individual undo. Death, battle completion, and the end of the player's turn retain their existing commitment boundaries. Mines and sheriff badges are scheduled for removal and are outside this design. This document does not implement their removal.

## Weak ground

Count the actual entries that the existing terrain rule registered during the move, for each affected terrain source. This includes a swap participant's entry when the forward movement counted it. An undo removes exactly those entries. A return does not step on the terrain again.

For ground that collapses at three entries and starts at one, A crosses it and raises it to two. B crosses it and leaves it empty at three, so it collapses. Undoing A first leaves the original entry and B's entry. The tile becomes weak ground at two, B stays in place, and undoing B later restores one. Undoing B first gives the same sequence of counts. A surviving mover may also undo a move that collapsed several empty tiles. An actual fall death commits the move. A fall into a collapsed weak ground also commits every pending move whose entries contributed to that collapse; otherwise undoing a contributor would restore the ground under a unit that already fell (27 November review). Existing terrain identity, visibility, bindings, and configured threshold belong to the terrain owner throughout.

## Souls and recovery

Restore each soul consumed along the travelled path or at the destination, with its original identity, cell, source, remaining lifetime, and healing value. Reverse the collector's owned soul count, its derived attack and maximum-health bonuses, and the **actual** health restored after the cap. For example, a collector at 98/100 that gains one soul and reaches 101/101 returns to 98/100. Include the associated recovery statistics and persistent Main health when applicable. If this healing ended Rampage and cleared accumulated kill attack, undo restores that previous accumulation.

Recovery follows the recipient of the original movement effect. If an existing entry rule directly heals the mover, a swap passenger, another character, or a structure that can receive healing, record the actual gain for each recipient. A recipient gains no refund of its own movement action merely for being healed. Zero actual recovery refunds zero. This adds no new healing source to the game. Damage or another unsupported side effect in the same move commits the whole move, including any soul or healing result.

If B crossed the empty cell after A collected the soul, undoing A puts the soul back there. B keeps its completed move and receives nothing retroactively, including if B currently occupies the cell. The next qualifying entry collects it. Returning a unit during undo never triggers collection, a new heal, a new burn, or an arrival reaction. A mixed move that collects souls and crosses weak ground restores both together.

## Which moves must follow Ground Compaction?

**Design interpretation:** A later move depends on an earlier trail when removing that trail would have made the distance actually travelled unaffordable at departure. Crossing or leaving a marked cell alone does not establish a dependency. Use the normal allowance calculation, including the mover's other bonuses and restrictions. The same rule applies to a partially completed route using the distance actually spent.

1. Record the departure conditions of the executed move: distance spent, the allowance inputs that did not come from packed ground, and the active packed-ground sources and bonuses at that cell. A later or merely previewed trail cannot justify a historical move.
2. Start with the selected move. Recheck later moves against their departure facts with the trails of the moves selected for cancellation removed. If a move still had enough range, keep it. Otherwise add it to the cancellation. Follow the same rule for trails created by each newly included move, in forward execution order. Count each move once.
3. Independently undoing a consumer leaves its producer in place. A later undo evaluates only moves whose results still stand. If two equal trails could each support B, removing the first may leave B in place. Removing the last sufficient trail must bring B back. Include weaker overlapping trails when they alone would have provided enough range.
4. Apply the selected returns from latest to earliest as one combat command. A Position Swap inside the group is one move with two participants. The initiator recovers its own action and distance. The passenger follows the existing swap rules. Each move reverses its own terrain entries, soul collection, and supported effects once.

| After A lays packed ground | Result of **Undo A** |
| --- | --- |
| B and C each use one extra cell. D moves independently | A, B, and C return. D stays where it is. |
| B uses A's extra range and lays a trail that D needs | D, B, and A return. |
| B used extra range but already undid its move. C still needs A's trail | C and A return. B receives no second refund. |
| B needed the bonus and its move is committed by a tornado or a damaging event | A cannot undo. B's committed result remains valid. Other independent moves follow their own eligibility. |
| An unrelated unit occupies a required return cell | The whole request is temporarily unavailable. It becomes eligible when the cell clears if no other commitment boundary has occurred. A participant vacating the cell within the same valid return sequence can clear it. |

## Ownership and implementation constraints

Today the Core invalidates earlier records on actual attack, tracks packed-ground use at departure even for short moves, and keeps one move per undo result with at most two participants. The current behavior is visible in [MovementUndoPolicy](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/MovementUndoPolicy.cs), [MovementEffectUsageTests](../../../Assets/Tests/EditMode/MovementEffectUsageTests.cs), and [MovementUndoResult](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Results/MovementUndoResult.cs). Existing flame-entry receipts allow some burn changes to be undone. The new commitment rule takes precedence over those receipts.

Use the movement records to retain contributions and departure evidence. A committed dependent still constrains its producers for as long as those producers could be undone, even if the dependent no longer has a usable undo token. If another sufficient trail supported that committed move, the producer may still be removed. Discard this evidence at the existing global commitment boundaries.

The terrain owner restores its source, the soul and character owners restore collection, and the movement allowance owner determines whether surviving bonuses covered a route. Core coordinates cancellation and recomputes position-dependent effects against the resulting occupants. Existing origin and effect guards must recognize the exact changes being reversed by this operation, including a soul restored on another unit's origin. Preserve guards for unrelated changes. Avoid whole-battle snapshots, a second authoritative stack counter, and replaying later player inputs.

Keep one player request keyed by the selected move. Publish one ordered group of per-move returns so each move retains its own actor, participants, receipts, and action settlement. Preserve the selected actor's existing single-move result fields for current readers. Update Buffer validation and affected presentation consumers together so a grouped return is never mistaken for a two-person swap. Preview/availability and execution must agree on the complete group. Revalidate against the current state before publishing. A blocked member, stale token, invalid receipt, or failed publication leaves every member, effect, and action unchanged. A retry cannot refund twice.

**Approaches considered.** The current policy commits a producer as soon as a later unit departs its trail, which prevents the requested group return. A turn-wide rewind would also remove independent moves. Returning only the moves that depended on the lost range preserves the requested A/B/C behavior and individual undo for unrelated units.

## Acceptance before release

- Verify both cancellation orders across a collapse, multiple terrain cells, and a combined soul-and-ground move. Verify that fall death, tornado throws, new/refreshed burn, and nonlethal damage block both direct and indirect undo.
- Verify capped and zero healing, several souls on the path, reinstatement of the same soul under a later occupant, restored Rampage history, and agreement between displayed stats, owned growth, combat records, and Main health.
- Exercise the A/B/C example, a short independent move, a transitive trail, overlapping trails of unequal or equal strength, and an already cancelled consumer. Verify that a committed consumer cannot be bypassed by cancelling two alternative producers one at a time.
- Combine a dependent swap with a blocked origin. Check atomic rejection, later eligibility after the blocker leaves, and exactly one distance/action refund per voluntary mover. A second request using the consumed token must fail harmlessly.
- Check a normal attack, a skill attack and a reaction attack after several moves, plus an attack preview and a rejected request. Verify the global boundary and the ability to undo a new eligible move made afterward.
- Verify Core rules and Buffer publication with test-owned inputs. Verify in Unity that one undo input returns every affected unit, refreshes each tile and soul, and leaves unrelated units in place. These are acceptance criteria for implementation.
