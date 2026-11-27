# Stage 1 boss — Sound Wave and Roar

Gameplay decisions for Task planning, 2026-11-19. The supplied spec and subsequent gameplay decisions define the rules below. The HTML supplies test examples. Train scheduling is outside this design.

## Boss footprint and hit detection

The boss occupies all nine cells of a fixed 3×3 footprint at the top of the field. Each cell belongs to the same boss and is a valid hit location. An attack that reaches any one of the nine cells hits the boss, including an attack that reaches only a corner. Use the same occupied cells for placement, targeting previews and hit resolution. The current Unity unit asset declares a 1×1 footprint. The 3×3 footprint is the confirmed gameplay target for the planned change.

Resolve each strike against the boss's shared HP once if it hits any occupied cell. One area strike covering all nine cells hits the boss once. A two-strike attack that reaches the boss on both strikes hits it twice, even when both strikes cover the same cells.

The Stage 1 definition must qualify as a stationary pattern boss throughout attack-profile creation, battle preparation and combat entry, including after the legacy Roar counter is removed. Its nine occupied cells belong to one combat entity. Chapter 2 retains its own tail admission and contact rules.

## Player-facing sequence

| When | What the player sees and what Core resolves |
| --- | --- |
| First player turn | Show the columns reserved for Sound Wave in time for the player to move. The warning stays on those columns if units move. |
| End of enemy turn | After ordinary enemy actions, resolve the advertised wave against the units and cover present at impact. In an ordinary cycle, reserve the next wave for the next player turn. |
| An attack and its chained effects finish | Check the surviving boss's HP. The first crossing to or below 70% or 30% reserves Roar and keeps the current warning intact. |
| End of that enemy turn | Resolve the reserved Sound Wave, including damage and displacement. At the stomp, lock the Roar fan and drop debris with 1 HP inside it. |
| Start of the next player turn | Show the fan locked at the stomp before the player acts. The player has a full turn to use the debris or leave the area. |
| End of that enemy turn | Resolve the advertised Roar and its displacement, break debris, then return to Sound Wave reservations. |

## Sound Wave

- Sound Wave is a Stage 1 boss trait. Each selected column applies damage and pushes along the column away from the boss. Base displacement is two cells. Keep one authored distance for the wave so a balance change is local.
- Sound Wave starts with a base damage of five, authored on the Sound Wave trait independently of the boss's attack power. Apply the existing combat damage rules to this base.
- The wave travels downward through ordinary units and can hit both player units and ordinary enemies. An exposed Heavy takes damage and holds position. Player units anywhere below that Heavy in the same column take damage and hold position, including across gaps. An ordinary enemy below the Heavy receives the usual push.
- A wall stops propagation and protects everything below it from both effects. Debris also stops propagation and breaks from intercepting the wave. Protection is fixed at impact and survives the death of a shielding Heavy or the destruction of intercepting debris for the rest of this wave.

### Confirmed column selection

1. When reserving a wave, collect the column of every ally on the field and the column immediately to either side. Discard off-board columns and merge duplicates into a single candidate pool. This lets the wave threaten empty columns an ally might want to enter.
2. Draw two distinct columns without replacement when the boss is above 50% of maximum HP. At or below 50%, draw three. If the pool is smaller than the quota, reserve every candidate.
3. Show the selected columns for the player turn and resolve those same columns at the end of the enemy turn. If the boss crosses 50% after the warning, apply the new quota to the next reservation.

## Roar and debris

Roar uses the boss's attack power through the existing reaction damage calculation. Keep the current `Unit_Stage1Boss.attackPower` value of 10. The unit field is the sole authored base power for Roar. With neutral modifiers, zero defense and no shield, one Roar hit deals 10 HP damage. Changing the boss's attack power later also changes Roar's base damage.

The Stage 1 boss's existing unit attack range (`Unit_Stage1Boss.attackRange`) supplies Roar's base range. The current asset value is four cells and the planned initial value is seven. To tune Roar range, edit that unit field. When reserving Roar, use the boss's effective attack range to build all three candidate fans. In each direction, measure fan depth in board rows from the bottom edge of the boss footprint, as in the HTML simulator. The first row below the boss is row one. Score those cells for aiming and use the selected cells for both the warning and the strike.

The boss's existing Knockback trait (`KnockbackTraitAuthoring.distanceCells`) supplies Roar's push distance. The current asset value is three cells and the planned initial value is four. Tune this trait to change the push distance. Sound Wave has its own two-cell distance.

The current production boss uses a Roar counter with threshold five, one count per hit, and one per opposing turn end. The proposed Stage 1 pattern replaces that boss's counter-driven activation with the HP reservation sequence above. Retaining both triggers on this boss would allow an extra Roar before the response turn.

Consume each Roar threshold once. If one attack and its chain cross both thresholds, consume both and schedule one Roar. A further threshold reached while a Roar is being prepared is consumed by that same Roar. Boss death cancels the warning and reservation.

After the reserved wave resolves, count the player units inside each of three candidate fans. At the stomp, lock the fan containing the most units. Among directions tied for the highest count, prefer straight ahead, then diagonal left, then diagonal right, as viewed on the board. Show this reservation at the next player-turn start.

The stomp drops up to two debris pieces with 1 HP on empty ordinary tiles inside the locked fan. Exclude units, walls, debris and special terrain. Prefer positions where an ally in the fan can brace above the piece against the coming push. When suitable tiles are scarce, spawn only as many pieces as fit.

At the end of the enemy turn, resolve the displayed fan using the units' positions at impact. A unit that left the fan escapes Roar. A unit that entered it can be hit. The fan stays fixed even if another direction would now cover more units. Player units in the fan take damage and are pushed downward for all three aim directions. A Heavy retains its own knockback immunity. Allies below it receive the usual Roar push. A unit above debris still takes Roar damage and stops immediately before the debris if its path reaches it.

A player's normal attack destroys a debris piece in one hit. Ordinary enemies never select debris as a direct target. If an ordinary enemy's area attack overlaps debris, the debris keeps its 1 HP and remains available to stop the upcoming Roar push.

### Impact order

1. Fix targets and protection using the board at impact.
2. Apply damage and remove dead units.
3. Move survivors starting with the lowest unit on the board. A wall, debris, another unit or the board edge stops movement. Collisions deal no extra damage and cause no chain push. A unit that enters a pit falls to its death.
4. Finish debris destruction. Keep all Roar debris in place until every survivor's movement finishes. Destroy debris inside the fan and any debris that stopped a unit. Unused debris outside the fan remains.

## Ownership and verification

Core owns the reserved attack, its exact area, and consumed HP triggers. Publish the reservation for View to display and consume the same reservation at resolution. View reads Core facts through Buffer and plays the ordered results. A forecast refresh must never draw new columns. Use the existing combat owners for HP, board occupancy, and displacement. Keep stage-specific timing out of generic Roar and other bosses' AI.

Core's board state owns debris placement and durability. Each debris creation or removal is part of a combat transition that Buffer validates and publishes. Targeting, movement and View read the resulting board facts. The structure publisher currently checks that structure counts and identities stay stable. The debris publication contract must preserve those checks for unrelated structures.

| Change scenario | Expected edit and checks |
| --- | --- |
| Change the boss footprint | Check Stage 1 placement and movement blocking on all nine cells. Aim a single-cell attack at each cell in turn and verify that its preview and result identify the same boss. A hit confined to a cell immediately outside the footprint must miss the boss. |
| Resolve overlapping area strikes | With the boss able to survive both strikes, cover its full footprint with one area strike and verify one hit. Repeat with two strikes covering the same cells and verify two hits. If only the first strike overlaps, verify one hit. |
| Tune Roar range | With no range modifiers, verify that a unit inside the fan on row seven counts for aiming and can be hit, while a unit on row eight stays outside. Change the unit attack range and check that the next warning and its impact use the new boundary. |
| Tune Roar knockback | On a clear path, verify that Roar pushes a surviving ordinary unit four cells by default. Change the boss Knockback trait and verify the Roar preview and actual displacement agree and Sound Wave still pushes two cells. |
| Change Roar aiming | Check a unique highest count, all three tied, and the two diagonals tied above straight ahead. After the warning, move one unit out and another into the fan. Verify that the displayed cells stay fixed and the attack hits the unit now inside. |
| Tune column selection | Change the Stage 1 selection rule. Check board edges, clustered allies, scarce candidates, 50% exactly, and movement after the warning. |
| Change the HP sequence | Check threshold crossing while a wave is pending, multiple crossings in one hit, boss death, and one complete player response turn before Roar. Verify turn and presentation order together. |
| Change cover behavior | Check a wall before a Heavy, a lethal hit on the Heavy, an ally behind the Heavy, and debris destruction after displacement. |
| Change debris damage rules | Place a player unit immediately above debris and include both in an ordinary enemy's area attack. Verify that the debris survives the attack, stops the surviving unit during Roar, and breaks after all Roar movement finishes. |

The current implementation uses `Unit_Stage1Boss.asset` for authored traits, `BossRoarCalculator` for counter reactions and forecasts, and `RoarTurnApplication` for turn-end counter increments. The [implementation plan](../plans/2026-11-19-stage1-boss-sound-wave-and-roar-plan.md) covers admission, scheduling, publication and acceptance for the new pattern.
