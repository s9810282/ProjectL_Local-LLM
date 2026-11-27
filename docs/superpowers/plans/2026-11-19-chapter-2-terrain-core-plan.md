# Chapter Terrain Core — Chapter 1 Quicksand and Chapter 2 Fumarole

**Design revision, 2026-11-20.** Chapter 1 uses Quicksand (모래지옥). Chapter 2 uses Fumarole (분기공). Hardened Lava (굳은 용암) is cancelled. Sand Dune (모래언덕), production map placement, and View implementation remain deferred. The existing filename is retained for continuity.

**Status, 2026-11-20.** Phases 1–4 are implemented. The final cross-phase review below records the corrections to landing order, publication and tactical assessment, together with the full EditMode results. The [View handoff](../handoffs/2026-11-20-chapter-terrain-core-view-handoff.md) records the playback contract ahead of production placement.

**Execution.** Review at the end of each phase. Preserve the Phase 2 Fumarole rules, event kind 88 and shield ownership. No new runtime service, Job or stage-gimmick state is needed for Quicksand. Core owns destination selection and placement, and Buffer publishes the committed result. Commits and pushes belong to the user.

## Phase 1 — Carry authored terrain rules to final occupancy

**Recommended model:** `gpt-6.2-sol` · **high** reasoning. The static placement path and turn-end entry point already exist. Focus the review on preserving authored values across fact copies and evaluating the final multi-cell footprint exactly once per terrain kind.

- [x] Append `Fumarole` and `HardenedLava` to the existing terrain kinds while preserving serialized values. Carry each definition through `TerrainDefinitionDataSO` → static placement → `StageEnvironmentAdapter` → immutable Core terrain facts. Preserve the definition when copying a fact or updating its visibility.
- [x] Give Fumarole three equally likely pairs of HP cost and shield gain percentages, initially **10% / 15%, 20% / 30%, and 30% / 45%**. Give Hardened Lava a configurable Fire duration, initially **one affected-side turn start**. Stage placements own coordinates, source identity, and visibility. The terrain definition SO owns the tuning.
- [x] Add one occupancy step to `CombatTurnCalculator.ResolveEndBoundary`, after scheduled movement and existing end-occupancy gimmicks and before faction-end items. At either faction's turn end, consider living field characters from **both** factions. Match their final `OccupiedCells` and resolve each character once per terrain kind in stable `EntityId` order.
- [x] When one footprint covers both kinds, resolve Fumarole first and grant Hardened Lava if the character survives. For multiple matching cells of one kind, use the lowest matching terrain source ID as the deterministic source and definition. This tie-break is an implementation default for overlapping authored placements.

**Review gate.** With test-owned definitions, verify that a changed SO value reaches Core, existing static terrain still loads, a corner of a multi-cell character counts, and two matching cells produce one activation candidate. Verify that forced movement onto or off a tile before settlement changes the result. Passing through the tile alone produces no activation.

### Phase 1 handoff

- The serialized IDs are Fumarole `10` and Hardened Lava `11` in `TerrainContentKind`, and `7` and `8` in `StaticTerrainKind`. `StaticTerrainFact.EndOccupancy` carries the immutable tuning. Visibility copies preserve it, and the existing Buffer successor check rejects replacing it for the same source ID.
- Attach the Phase 2 resolver at the shared `CombatTurnCalculator.ResolveEndBoundary` hook used by both sides. The hook runs after scheduled and end-occupancy gimmicks and before faction-end items. It selects from the boundary footprint and gives each resolver the current projected input and chosen source fact. A unit's Fumarole candidate runs first, and the next candidate requires the unit to still be alive and on the field. Phases 2 and 3 supply the live effect resolvers.
- `TurnEndTerrainOccupancy.Find` provides the same footprint and lowest-ID selection for Phase 4. Pass the observer's visible environment for forecasts. Stage authoring retains the existing one-static-terrain-per-cell rule, so the tie-break covers multiple cells under the same footprint.
- The two new terrain kinds still need mappings and presentation assets in View before production stages author them. The existing View mapping throws for an unsupported visible terrain kind.

**Verification.** Unity 6000.0.73f1 EditMode on the approved execution path passed all 10 Phase 1 cases. Core passed 6,558 with 14 skipped. CoreIntegration passed 1,356 with 9 skipped and one failure, `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster`. Baseline HEAD `579828f15` already references Soul Eater in `PlayerLoadout_1.asset`, which conflicts with that test's loadout assertion.

**Change scope.** The authoring test changed only the middle Fumarole roll in a test-owned SO and observed its new value in Core, including in a visibility copy. The turn coordinator owns ordering, and the footprint query owns source selection. Changes to HP, shield, Fire, and forecasting still require their respective later-phase integration checks.

## Phase 2 — Resolve and publish Fumarole

**Recommended model:** `gpt-6.2-astra` · **high** reasoning. A lethal roll can trigger Reconstruction. The HP loss, shield grant, and RNG evidence must all describe the same committed outcome.

- [x] Draw one pair from the existing environment RNG per eligible character. Capture maximum HP immediately before activation. Calculate both amounts independently using widened integer arithmetic and round down.

  `HP cost = floor(max HP × HP cost % / 100)`  
  `shield gain = floor(max HP × shield gain % / 100)`

- [x] Apply the HP cost directly, preserving existing shields. Use the established environmental HP-loss semantics exercised by Lava Eruption, including health evidence, death, Reconstruction, and actual-HP-loss item reactions. Share the direct-loss operation where needed while keeping eruption movement and its attack buff with the existing gimmick.
- [x] Add the gain to the survivor's remaining Fumarole shield, including a balance earned on a different vent. The shield persists until consumed. Keep other shield sources intact. Publish terrain source, recipient, selected pair, RNG evidence, actual HP loss, and shield grant through the same committed transition. Ordinary death grants no shield.
- [x] Drive settlement through both normal turn-end entry points. Verify deterministic replay from the same state and seed, and verify that an unoccupied vent consumes no draw.

**Review gate.** At maximum HP 100, current HP 30, and remaining vent shield 12, the middle roll produces **HP 10 and vent shield 42**. At current HP 20, the same roll causes ordinary death unless an existing survival rule intervenes. At maximum HP 8, the weakest roll costs **0 HP** and grants **1 shield**. Verify Reconstruction separately and rerun Lava Eruption regressions if its direct-loss operation was shared.

### Phase 2 handoff

- Both player and enemy turn ends use `ResolveEndBoundary`. It selects final footprints after scheduled movement and occupancy gimmicks, then calls `FumaroleSettlement` before faction-end items. The selected terrain definition supplies both percentages. `FumaroleRoll.HpCost` and `ShieldGain` return floored 64-bit amounts for reuse in Phase 4.
- `CombatFumaroleEvent` (kind `88`) precedes the recipient’s health and shield events in the committed result. It exposes the terrain fact (including source ID and cell), recipient ID, roll index and pair, RNG states, health before and after, actual loss and actual shield grant. Reconstruction records loss and recovery separately. Ordinary death grants zero. A zero-cost roll still declares its draw.
- Each holder keeps one persistent `ShieldStatus` with the Fumarole terrain origin. Moving between vents retains that balance. Checked arithmetic follows the existing shield budget contract if a grant or total exceeds the representable range, as confirmed by the user.
- Lava Eruption and Fumarole share `EnvironmentalHealthLoss` for direct loss, Reconstruction and health evidence. Both pass the actual loss to the existing Water Bucket reaction. Eruption still owns its movement and attack window. The evidence projection observes soul collection so Buffer can verify the new maximum HP after a forced landing.
- **Superseded handoff.** The original Phase 3 would have attached a Hardened Lava resolver to the existing terrain dispatch. The revised Phase 3 below uses this boundary for Quicksand teleport and exchange.

**Change scope.** Editing a pair changes the terrain SO. The publication test uses a test-owned SO with a 25% weak shield and observes the changed grant on the Buffer read side. Changing direct-loss semantics requires regression coverage for both Fumarole and Lava Eruption. Changing only Fumarole tuning requires no changes to eruption, turn ordering or shield absorption.

**Verification, 2026-11-20.** The approved AppData-enabled Unity 6000.0.73f1 EditMode run passed all 13 Fumarole settlement and publication cases, all 10 Phase 1 cases, all 61 Lava Eruption cases and all 8 Water Bucket cases. At 100 maximum HP, a holder with 30 HP and 12 shield from another vent finished at 10 HP and 42 vent shield. At 20 HP the same roll killed an ordinary holder and granted zero. Reconstruction instead recorded 20 loss and 100 recovery, then granted 30 vent shield. At 8 maximum HP the weak roll cost zero and granted one. Both real turn ends, replay, empty-vent RNG, forced landing with soul growth, checked overflow and rejected inconsistent publications are covered.

| Final assembly | Passed | Failed | Skipped |
|---|---:|---:|---:|
| ProjectL.Tests.Core | 6,567 | 0 | 14 |
| ProjectL.Tests.CoreIntegration | 1,361 | 1 | 9 |

The sole failure was the Phase 1 baseline, `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` at line 104. `PlayerLoadout_1.asset` in HEAD `579828f15` includes the Soul Eater unit GUID. The initial full run also identified a missing Fumarole row in event-type coverage. The final run passed that coverage after adding a real activation sample. The local NUnit report is [fumarole-final.xml](../../../Logs/Chapter2TerrainPhase2/fumarole-final.xml).

**Evidence limit.** A Fumarole activation declares its exact RNG states. Older gimmicks with undeclared draws can leave the shared RNG trace unknown. In a mixed transition, RNG progression alone cannot always prove that a zero-cost, zero-grant activation was omitted.

## Phase 3 — Retire Hardened Lava and implement Quicksand

**Recommended model:** `gpt-6.2-astra` · **high** reasoning. A terrain activation can relocate two different footprints in one transition. Candidate validation, movement, arrival effects and Buffer publication must agree on the same placements.

### Gameplay contract

- At the end of **either faction's turn**, every living field unit standing on active Quicksand can activate it, regardless of faction. At least two distinct active Quicksand tiles must exist on the board. Empty tiles do not activate themselves. An arrival does not start another Quicksand activation at that boundary.
- Any occupied body cell can trigger entry. If a body covers multiple pits, use the existing lowest-source-ID convention to choose the entry. Exclude every pit already under that unit from its exits. Choose among **all legal exit tiles with equal probability**. An empty exit teleports the unit. An occupied exit exchanges the two units, including opponents. Forced-movement immunity permits both teleport and exchange for this terrain.
- Preserve each participant's rotation and footprint. Translate the initiating unit by `exit cell − entry cell`, so the body part touching the entry arrives on the exit. For an exchange, apply the opposite translation to the other unit, so its body part touching the exit arrives on the entry. Validate both complete final footprints together against the board, terrain, structures, non-participants and each other. Discard an illegal exit before drawing. If there is no legal exit, keep all positions and RNG unchanged.
- Each unit can be **transported once per boundary**, including as the second participant in an exchange. Two occupied pits therefore produce one exchange. With three single-cell occupants and no other pits, one pair swaps and the third stays. A unit that was transported cannot be selected again.

### Implementation and review tasks

- [x] **3.1 Retire the cancelled authoring path.** Audit actual terrain definition assets and legacy stage placement data before retiring Hardened Lava's authoring choice, Fire-duration field and occupancy slot. Reserve serialized values `11` (content) and `8` (static terrain) for their former meaning. Append Quicksand at new values, provisionally `12` and `9` on this baseline. Existing Hardened Lava data must never load as a teleporter. Report any authored legacy usage for explicit migration. Preserve Fumarole IDs, tuning and tests. Update the Phase 1 tests that specifically targeted the cancelled definition to cover Quicksand through normal authoring, preparation and visibility copies.
- [x] **3.2 Select occupants and exits.** Keep the existing turn-end hook after scheduled and occupancy gimmicks, before faction-end items. Capture eligible entry occupants once. Process them in stable entity-ID order. Immediately before an activation, recheck survival, current contact with the captured entry and prior transport. Build exits against the current projected board so earlier landings affect later eligibility. Order candidate pits by stable source ID before calling `EnvironmentRandom.Choose`. Zero or one legal exit uses no draw. Track transported IDs only for this settlement pass. As an implementation default for mixed test boards, settle the captured Fumarole occupants first, then Quicksand against surviving occupants. Production chapters place the two kinds separately.
- [x] **3.3 Commit teleport or exchange and resolve arrivals.** Reuse board occupancy and arrival contracts. Validate all final cells before changing either participant. Commit both positions before resolving either participant's landing effects. Use stable entity-ID order for arrivals, with ordinary survival and battle-end handling. Teleport has no intermediate path, voluntary AP cost, or voluntary Position Swap trait shield. Movement immunity is bypassed locally for Quicksand. Existing knockback and other forced-movement policies retain their own checks.
- [x] **3.4 Publish and validate the outcome.** Publish a terrain-specific event identifying the entry and exit tile sources/cells, participant IDs, before/after anchors, and choice evidence. Distinguish a single relocation from a two-unit exchange. Verify the legal exit set and selected index, RNG progression when a draw was required, final footprint changes and ordered arrival results through the normal Buffer path. View can use the event directly for playback.
- [x] **3.5 Verify the changed boundary.** Cover a lone pit, one legal exit, blocked exits, two occupied pits, three occupied pits, mixed empty/occupied candidates, either faction ending, immune initiator and partner, same-side and opposing partners, offset multi-cell bodies, an illegal second footprint, and no return trip at the same boundary. Include an arrival effect and a forged partial exchange rejected by Buffer. Run the existing Phase 2 Fumarole settlement and publication regressions.

**Review gate.** Two occupied pits exchange their occupants exactly once, including a forced-movement-immune participant. A multi-cell unit lands with the triggering body cell on the chosen exit. An invalid exchange leaves both placements intact. The chosen exit and resulting arrivals can be reconstructed from the published transition.

### Phase 3 handoff

**Authoring and compatibility.** Quicksand is content kind `12` and static terrain kind `9`. Its presence in a bound, active static placement is sufficient. Reserved Hardened Lava values `11` and `8` are rejected. The asset audit matched the terrain and stage script GUIDs across 7 definitions and 22 combat stages. All 1,161 current terrain references resolved to existing definitions. Of the legacy static placement arrays, 21 were empty and one was absent. The audit found no Hardened Lava placements to migrate.

**Settlement.** Both faction-end paths capture the occupied terrain after the existing movement and occupancy gimmicks. Captured Fumarole entries settle first. A surviving Quicksand initiator must still touch its captured entry. `QuicksandSettlement.LegalExits` evaluates both translated footprints against the current board. It uses the existing occupancy rules, including the existing restriction on multi-cell footprints touching a destination stat modifier. With one legal exit, Core uses it directly. With several, Core makes one environment RNG selection from the pits in source-ID order. A successful move consumes both participants for this boundary, including a partner whose arrival later ends the battle.

**Buffer and playback.** `CombatQuicksandEvent` (kind `89`) exposes entry and exit facts, ordered legal source IDs, choice index, optional RNG states and the exact forced `Moved` events. A null `PartnerMove` identifies a teleport. For an exchange, both moves precede either arrival. Read each participant's resulting effects in `Arrivals`, in entity-ID order. `QuicksandArrival` (kind `90`) closes its own effect sequence in the same result stream. A participant who died, was displaced by the preceding landing or reached a terminal battle does not receive a separate landing at the old destination.

**Change scope.** Changing exit legality requires the Quicksand geometry and its geometry/publication tests. The turn coordinator owns settlement order. Health, equipment, terrain arrival and death still use their existing owners. Phase 4 can use the same legal-exit query with observer-visible terrain and projected occupants. View integration and production placement remain pending.

**Verification, 2026-11-20.** The final Unity 6000.0.73f1 EditMode run used the approved AppData-enabled path. All 27 Quicksand settlement/publication cases, 13 Fumarole regression cases and 11 terrain occupancy/authoring cases passed. Coverage includes both real faction ends, immune participants, offset multi-cell exchanges, tie-breaking, legal-exit filtering, a second unit using a vacated pit, paired mine arrivals and a terminal first landing. Buffer rejected a missing partner move, a suppressed partner placement, altered RNG/choice evidence and truncated arrival evidence while preserving the pre-submit stores. Six legacy preview snapshots in the first full run exposed an extra null public property on unrelated movement causes. Making the receipt link internal restored the original snapshots.

| Final assembly | Passed | Failed | Skipped |
|---|---:|---:|---:|
| ProjectL.Tests.Core | 6,586 | 0 | 14 |
| ProjectL.Tests.CoreIntegration | 1,372 | 1 | 9 |

The sole failure was `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` at line 104. The existing `PlayerLoadout_1` includes Soul Eater. See the [final NUnit report](../../../Logs/QuicksandPhase3/final.xml).

**Publication limit.** The validator checks the declared moves and landing effects against the prepared board. A fabricated single-exit turn that omits the entire activation and also preserves all original placements and RNG can be indistinguishable from a turn with no activation. Actual turn-end tests verify that Core emits the required exchange.

## Phase 4 — Integrate tactical assessment and verify both chapters

**Recommended model:** `gpt-6.2-astra` · **xhigh** reasoning. Quicksand exit availability depends on footprints, occupants and their order. Fumarole assessment already has a separate deterministic percentage contract.

- [x] Assess visible Quicksand through the same footprint translation and legal-exit rules as execution. Include visible exit topology and relevant occupancy in cache reuse. Represent a possible relocation or exchange, and report a specific landing only when the observer can establish it. Preserve uncertainty for hidden tiles or participants and future movements. Assessment consumes no live RNG and does not move units.
- [x] Retain Fumarole assessment using the Phase 2 percentage helpers. At maximum HP 100 with default tuning and sufficient current HP, one vent exposes a 10–30 HP loss range. Verify that changes in vent tuning propagate independently of Quicksand.
- [x] Run test-owned Chapter 1 and Chapter 2 encounters through normal Core and Buffer entry points. Compare executions with and without repeated previews. Verify changed occupancy invalidates a cached exchange forecast, and check the mixed-board ordering as a separate integration case. Test a forced-movement-immune unit in both a Quicksand exchange and an ordinary knockback to verify their distinct rules.
- [x] Run focused terrain, teleport/exchange, landing, publication, forecast and deterministic replay regressions, then `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration` through the approved AppData-enabled Unity 6000.0.73f1 path. Report the known loadout failure separately if it persists. Hand off Quicksand arrival/exchange evidence and the existing Fumarole event to View before production map activation.

**Review gate.** The forecast exposes observer-available outcomes. Repeated previews preserve live RNG, settlement order and committed results in both chapter encounters.

### Phase 4 handoff

**Forecast.** The enemy candidate evaluator reads the projected ending footprint and enemy-visible terrain. For a precise attack that pushes another occupant it uses the public post-attack board. Quicksand reuses the live footprint translation and legal-exit query. Its forecast distinguishes possible teleport, possible exchange and a known first placement conditional on activation. Open or hidden terrain, another available action, competing occupants and pre-settlement boss effects can keep that placement uncertain. Actual arrival effects and future player choices can change the eventual position. Current-turn follow-up attack value applies before settlement. A possible positional change removes the strike bonus computed for the old location on the next own turn.

**HP and timing.** One Fumarole activation uses the Phase 2 roll percentages at the projected maximum HP. The evaluator reports the observed minimum and maximum actual loss, capped by current HP. At 100 maximum and sufficient current HP the defaults give 10–30. The forecast accounts for competing source IDs under a multi-cell unit and a possible change in position before settlement. Reconstruction can absorb a lethal roll, and a later railway can still kill the reconstructed unit. The two-boundary forecast leaves repeated occupancy after the intervening turn uncertain.

**Cache and change scope.** The side cache compares the observer-visible facts the terrain query needs. Quicksand also reads field footprints, exit blockers and remaining enemy actions. A Fumarole-only forecast can survive an unrelated character move. A change to authored HP percentages feeds settlement and forecasting through the same arithmetic. A change to legal exits requires checking the shared predicate, its cache dependencies and both execution and forecast tests.

**Integration.** Test-owned Chapter 1 and Chapter 2 battles used database preparation, actual move previews and both faction-end paths. Three previews before processing the same command produced identical committed battle states, ordered results and environment RNG to the control run. A production-admitted 3×3 boss exercised Fumarole before Quicksand on the same footprint. Ordinary knockback and a Quicksand exchange exercised the same immune unit. See the [Core-to-View handoff](../handoffs/2026-11-20-chapter-terrain-core-view-handoff.md) for terrain keys, playback order and the remaining presentation checks.

**Focused verification.** Unity 6000.0.73f1 EditMode passed 261 cases with one opt-in baseline capture skipped, including all 17 terrain forecast cases and all 6 chapter replay and mixed-terrain cases. [Focused NUnit report](../../../Logs/ChapterTerrainPhase4/final-focused.xml)

**Final verification, 2026-11-20.** The full EditMode run used Unity 6000.0.73f1 with AppData access. Compared with Phase 3, Core gained 24 passing cases and CoreIntegration gained six. All 17 terrain forecast cases and all six chapter replay cases passed in the full run.

| Assembly | Passed | Failed | Skipped |
|---|---:|---:|---:|
| ProjectL.Tests.Core | 6,610 | 0 | 14 |
| ProjectL.Tests.CoreIntegration | 1,378 | 1 | 9 |

The existing `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` failure at line 104 reproduced because the production `PlayerLoadout_1` contains Soul Eater. [Final NUnit report](../../../Logs/ChapterTerrainPhase4/final.xml)

## Structural review — Change, understanding, and verification scope

The following boundaries were checked against the completed implementation.

| Representative change | Owning code | Contracts to understand | Required verification |
|---|---|---|---|
| Change a Fumarole shield percentage. | Phase 2 already carries one SO definition into settlement and Buffer. Keep its percentages, shield budget and HP-loss evidence in that path. | The selected roll and maximum-HP arithmetic. | A test-owned tuning edit reaches the published grant. Forecast HP loss stays consistent. |
| Change which occupied Quicksand exits support exchange. | Execution and forecast share `TurnEndTerrainOccupancy.Capture` for initial contact and order, and `QuicksandSettlement.LegalExits` for both translated footprints on the current board. Buffer checks the published participants against that same exit rule. | Static placement identity, participant exclusions, final footprint validity, once-per-boundary consumption and arrival order. | Targeted candidate, atomic exchange, blocked footprint, hidden occupancy, cache and Buffer tests. |
| Change when turn-end terrain settles relative to another displacement or an item. | `CombatTurnCalculator.ResolveEndBoundary` already owns the stage order. Keep the order visible there. Tile rules own their calculations and movement outcomes. | Captured source occupancy, current projected destinations, terminal battle outcome and arrival results. | Recheck scheduled displacement, lethal Fumarole, Quicksand arrivals, item order and Buffer evidence. These are necessary shared-boundary regressions. |

### Final cross-phase code review

- A mine on the first exchange landing could trigger a death trait after the second participant had already landed. Each arrival now drains its death effects and settles the death boundary before Core checks the next participant. The regression follows a mine, a self-destruct and the main character's death through the ordered arrival events.
- Buffer now verifies the ending command and faction, the prepared identity and location of each turn-end tile, and the Fumarole shield balance used for each grant. Publication tests cover visibility updates, changes to prepared tiles, an inflated previous shield balance and an extra grant to a bystander.
- An ordinary move outside the refinement budget could receive a hazard penalty for a distant vent. Admission now records whether the route establishes an ordinary endpoint. When a conditional public move projection is available, the terrain score and lethal check read its resulting footprint and HP.
- On mixed boards, forecast follows vent survival before checking pit exits. Earlier transports consume both participants. Cache reuse now accounts for HP and Reconstruction eligibility on visible vents when a pit is present. Repeated evaluation leaves the live RNG and battle state untouched.
- A hidden lower-ID source under a multi-cell unit can change the entry or the HP cost. Forecast preserves that uncertainty. It explores up to 16 alternative branches for competing settlements per evaluation. Beyond the limit it leaves the landing unresolved. Committed resolution still evaluates the legal exits for each activation.

**Full EditMode verification, 2026-11-20.** Unity 6000.0.73f1 ran both assemblies with AppData access. The 24 terrain forecast tests and six chapter replay tests all passed. The reviewed suites contain 15 additional passing cases relative to the Phase 4 handoff.

| Assembly | Passed | Failed | Skipped |
|---|---:|---:|---:|
| ProjectL.Tests.Core | 6,621 | 0 | 14 |
| ProjectL.Tests.CoreIntegration | 1,382 | 1 | 9 |

The single failure was `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` at line 104. The production loadout still references `Unit_SoulEater`, as recorded in Phase 1. [Full NUnit report](../../../Logs/ChapterTerrainReview/final.xml)

The final focused run passed 202 of 202 tests, including Lava Eruption, the ordinary-move and conditional-HP regressions, and both prepared-terrain publication cases with a valid next source ID. [Focused NUnit report](../../../Logs/ChapterTerrainReview/final-focused.xml)
