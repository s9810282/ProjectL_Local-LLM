# White Flame stage gimmick

White Flame replaces Volcanic Smog. This design covers stage authoring, Core combat rules, and the Buffer facts that View needs to draw a flame and its next move. The source is slide 6 of `기믹 기획서.pptx` and the subsequent gameplay decisions. Devil's Altar and Equivalent Exchange remain deferred.

## Starting placement

- Each enabled stage configures one to three flames. An absent or disabled section preserves the existing stage. All flames start white. No color setting is needed.
- An empty starting-cell list requests a seeded random placement on distinct walkable, non-platform cells. An occupied cell is eligible. Choose without replacement using the environment RNG. If there are too few cells, report the required and available counts before placing any flame.
- With a nonempty list, require one cell per flame. Report the expected and supplied counts for a mismatch. Report the coordinate and reason for a duplicate, an out-of-bounds cell, a platform, or another unwalkable cell. Validate the whole list before publishing any placement.
- Starting underneath a unit grants nothing at setup. Publish the first heading with the initial state. The first pickup uses the occupant at the first faction end.

## Turn end and contact

Each player turn end and each enemy turn end advances the gimmick clock once. Resolve a continuing battle in the following order.

1. Settle Lava Eruption and Lava Chain. A unit walking or being forcibly moved onto an existing black flame receives three turns of the existing Fire status through the arrival path.
2. Check the current cells of all white flames against the settled board, including flames with no move. Grant the effect to each occupant regardless of faction and turn that flame black. A unit launched onto the cell and then pushed off receives nothing.
3. Resolve the advertised moves, including the moves of newly black flames. A black flame applies three turns of Fire to occupants of the intermediate and destination cells. Exempt its own pickup recipient from that move's Fire. A stationary flame has no swept cells. Arrivals on its cell still apply Fire. Existing Fire refresh and source rules handle repeated contacts, including two black paths crossing.
4. The pickup boundary counts as 0. On subsequent ends 1, 2 and 3, resolve movement and contact while black. On count 3, turn the flame white immediately after its move and Fire contacts, even if it stayed. Its next pickup opportunity is count 4. Arrival at the destination never opens a second pickup check in the same boundary.
5. Publish the resulting facts and next warnings through the existing transition and Buffer. Respect the existing combat-completion cutoff throughout.

## Movement and warnings

Both colors use the same rule. A move covers two cells in one cardinal direction. The intermediate and destination cells must both be walkable and non-platform. A character in either cell can be contacted. The red arrow on slide 6 illustrates the chosen direction, and the blue arrows illustrate alternatives. View can show one arrow from the current cell for either color when a heading exists.

Plan in stable flame order. Remove destinations already reserved and the current cells of other flames whose moves are still undecided. A flame staying in place reserves its current cell. Once a flame commits to leaving, its starting cell becomes available to later flames. Distinct destinations may share an intermediate cell.

Choose uniformly from the remaining directions. Three candidates give each a 1/3 chance. With one candidate take it directly. With none, stay and publish no heading. Inspect the four directions once, skip the destination probe when the intermediate cell fails, and keep candidate indices in bounded local storage. This caps terrain probes at eight per flame when choosing a heading. Build no map-wide cache for this selection. Reading the forecast consumes no RNG.

**Resolution defaults selected for this design.** Assign stable per-stage IDs in authored-list or seeded placement order. Use that order for reservations and contact evidence. If an advertised route becomes blocked, the flame stays on its starting cell. Resolve later flames in the same order against the actual final cells of earlier flames so a cancelled move cannot leave two flames on one cell. A later flame targeting that now-occupied cell also stays. Use a fresh draw only when preparing a subsequent warning. The normal pickup and color clocks still advance.

## Recipient effect and attack selection

One temporary character status owns both effects. Apply or refresh it immediately on pickup. Both expire together at the end of the second recipient-faction turn that **starts after** the latest pickup. An ally collecting at allied turn end sees enemy, ally (1), enemy, ally (2, expire). Collecting at enemy turn end gives ally (1), enemy, ally (2, expire). Refresh sets the duration back to two and the newly collected flame starts its own black cooldown.

- Reject a hostile attack whose directly aimed cell is occupied by the protected unit. Use the actual aim mode and cell in legal-aim queries, enemy decisions, preview, and execution. A directional Shotgun may hit even when the protected unit is its only victim. Cannon splash from another aimed cell and area attacks with no direct cell aim use normal damage rules.
- Fix the bearer's effective attack range at one, or two for Cannon, while the status is active. Read the effective combat category and apply the fixed range at the shared range calculation. Preserve the existing attack shape, aim mode and Cannon minimum range. On expiry, calculate range from the unit's then-current stats and modifiers.
- The Fire applied by black flames follows the existing affected-side-start clock. Its duration is independent of both the board flame's reactivation and the bearer's protection.

## Core ownership and View contract

Use the existing registered gimmick and accepted command transition. One stage state owns flame IDs, cells, pending headings and reactivation timing. Derive black/white from that state. One character status owns the protection expiry. Keep Fire in its existing status owner. A terrain-object implementation would duplicate a moving flame's location and lifetime across arrivals and gimmick scheduling.

Use the existing phase coordinator. Resolve pickup and travel at `EndOccupancy` after scheduled displacement. Prepare the next headings at `Warning`. The arrival owner reads black-flame occupancy for committed movement. The aiming owner reads the character status at direct cell selection. Applying protection at final damage filtering would incorrectly suppress splash. Keep these decisions out of View, the damage pipeline and the other gimmick rule bodies.

Use the existing per-rule hazard forecast for the warned path. Distinguish a known heading from a Fire contact that depends on a white flame being picked up. Beyond the committed warning, report forecast uncertainty instead of simulating future random draws.

The current read state supplies each flame's ID, cell, color, remaining cooldown and optional heading. Result evidence identifies pickup recipients, actual movement or stay, color transitions and Fire contacts through their owning contracts. Forecasts are read-only. Rejected or stale transitions publish no partial placement, status, movement, or RNG advance. Task 5 in the [implementation plan](../plans/2026-11-17-new-stage-gimmicks-core-implementation-plan.md#task-5-white-flame) owns verification and Phase 5 review.

For implementation, use `StageGimmickComposition` and `CombatTurnCalculator.ResolveEndBoundary` for registration and phase ordering, and `IStageGimmickEntryRule` for Fire on arrival. Validate initial warnings against the assembled board. Today's `StageGimmickComposition.Initialize` passes the same input state to each initializer before collecting the resulting entries, so a rule cannot assume an earlier initializer's blockers are already visible. Cover a first warning next to a Lava Chain head regardless of authoring order. Use `CombatAttackQueries` for basic and effective selection range, direct aim, and legal aims.

A placement-count edit belongs to stage data. Changing the selection algorithm belongs to the White Flame rule and its deterministic tests. Changing what counts as a direct aim requires player, AI and preview regression against the shared attack contracts.
