# Stage 1 boss patterns and unit attack inspection

Design proposal for review, 2026-11-23. The requested order is Stage 1 boss first, then attack information for owned deck cards and selected allied or enemy combat units. The API shapes below are proposed. Production encounter activation and UI implementation are separate work.

## 1. Read boundaries

Keep the existing Chapter 2 `CombatStateData.ReadTailBossPresentation(characters)` contract. Reuse its `BossPatternKey` and immutable `BossPatternFacts` family so a card can bind an entry by identity. Append three stable keys for Sound Wave, Stage 1 Stomp and Stage 1 Roar. The latter has its own identity distinct from the legacy counter-based Roar trait.

For combat selection, extend the existing per-unit inspection preview (`CombatViewPreviewData.UnitAttackRange(entityId)` → `CombatAttackQueries.UnitRange` → `CombatPreviewResult.UnitRange`). This path already resolves the unit and has the combat input needed for reaction damage, terrain-adjusted range and the exact attack profile. Add two independently optional result properties:

| Proposed property on `UnitAttackRangeResult` | Meaning |
| --- | --- |
| `Stage1BossPresentation Stage1Boss` | Present only for the living, on-field, designated Sound Wave boss in an active encounter. Carries boss ID, the current phase and three ordered pattern entries. |
| `UnitAttackMethodFacts AttackMethod` | Definition-level basic attack information for the inspected unit, including a unit temporarily unable to act. Absent for a definition without a basic attack. |

The attack-range success flag continues to describe range availability. The fixed boss cannot basic-attack. Populate its presentation even when that range fails. Missing unit or finished battle yields neither property. Preserve existing move cells, ranges, failure reasons, request numbering and older result constructors/factories. A supported older encounter without an attack profile must keep its existing behavior. Avoid introducing a required-profile lookup on an early failure path that previously tolerated missing profiles. A malformed required profile on the normal success path retains its existing error.

The later View consumer can reuse a matching inspection answer on click, or request the same query for the pinned selection through the existing preview-slot arbitration. Do not depend on a prior hover. Match battle instance, query revision, request number and entity. Stamp the unit-range result with its source revision and include this query in the existing pre-publication revision/turn check in `CombatPreviewService`. Today that check covers only selected preview kinds. Invalidate on revision/selection change or exit and refresh the pinned selection when the slot is available. Chapter 2 can keep reading its snapshot at that same refresh. Neither interaction requires an attack command or an eligible attack target.

**Alternative considered.** A synchronous Stage 1 method on `CombatStateData` would match Chapter 2's call syntax. That object lacks the resolved input used by `CommonAttackDamage(ReactionAttack)` and `BasicRange`. Giving the buffer those dependencies or approximating those numbers in View would add a second path to maintain. The existing inspection query can call both calculations without effects. Existing warning overlays still read the committed reservations directly.

## 2. Stage 1 pattern entries

Return all three entries even before the first warning. Identify the boss through the objective target and its admitted Sound Wave profile. `Stage1PatternState.Empty` also occurs in ordinary battles and cannot identify a boss. Use typed trigger identities for the conditions below, suitable for localized templates. Core owns the meaning and numeric operands. View owns display names, icons and prose.

| Entry | Trigger exposed to the player | Values and owning calculation |
| --- | --- | --- |
| Sound Wave | In the wave cycle, the player-turn start commits the warning. At enemy-turn end, after ordinary enemy actions, the wave resolves on the warned columns. | Basic damage and downward push from `SoundWaveTraitSpec`. Publish the normal column limit (2), low-HP limit (3), and inclusive health boundary (50%). Actual columns may be fewer. The active reservation remains the source for the locked columns even if health changes. |
| Stomp | Crossing 70% or 30% HP from above consumes that threshold. During the wave phase it schedules a stomp immediately after the wave resolves, if the encounter continues. Crossing both in one hit schedules one stomp. A crossing during a pending cycle does not queue an extra cycle. | Ordered threshold rows with percent, crossing HP and consumed flag. Use the same current maximum-health basis and integer crossing rule as `Stage1BossSchedule.Crossings`. Expose maximum debris count (2) and durability (1 hit). The execution event supplies the actual debris when fewer cells qualify. |
| Stage 1 Roar | After a stomp, the next player-turn start locks a fan. At that enemy-turn end the boss resolves the warned fan, then resumes the wave cycle. | Show current pre-mitigation reaction damage from `CommonAttackDamage` with no event sink, effective range from `BasicRange`, and downward push from the boss's knockback distance (0 without the trait). These are values at inspection time. The committed direction and cells still come from `Stage1Pattern.Roar`. The displayed value is not a prediction of final HP loss. |

Give each rule's existing owner one named source for the thresholds, limits, durability and trigger semantics used by execution and by inspection. Represent threshold consumption from the existing mask. Reuse the wave and knockback specs. Preserve the difference between Chapter 1's current maximum HP and Chapter 2's pinned definition maximum HP. A read must never select a new warning, advance RNG, consume a threshold or execute the pattern. For an accepted warning with zero columns, display the active reservation with zero columns.

Proposed member names for the handoff:

| Read object | Members used by a card |
| --- | --- |
| `Stage1BossPresentation` | `BossId`, `Phase`, `Patterns` in Sound Wave, Stomp, Roar order |
| `SoundWavePatternFacts` | `Key`, `Trigger`, `Damage`, `PushDistance`, `NormalColumnLimit`, `LowHealthColumnLimit`, `LowHealthPercent` |
| `Stage1StompPatternFacts` | `Key`, `Trigger`, `Thresholds` (percent, health, consumed), `MaxDebrisCount`, `DebrisHitPoints` |
| `Stage1RoarPatternFacts` | `Key`, `Trigger`, `CurrentBaseDamage`, `CurrentRange`, `PushDistance` |

Use one fixed trigger identity per entry, corresponding to the trigger in the table. Keep the state machine in `Stage1PatternState`. These identities let View select timing text without simulating transitions. Show the current numeric range as the maximum depth before board clipping. Draw a committed fan from its published cells.

Expose the three pattern identities as pattern entries. When View connects the boss card, it can render Sound Wave once even though that trait also exists on the unit. Existing trait and hover behavior remains available. The production legacy Roar boss continues to show its own trait information.

## 3. Cannon and other basic attack methods

The player's Cactus Cannon and the enemy Undead Cannon have the same wall policy and different splash percentages. The proposed `UnitAttackMethodFacts` exposes the existing immutable `TargetingMethodSpec Method` and `AttackOcclusionSpec Occlusion` from the unit's effective definition/profile. This lets View describe aim shape, choice, splash geometry, splash percentage and the two wall rules. Gameplay facts determine the label independently of the projectile animation, character key or category.

| Context | Public read path and ownership |
| --- | --- |
| Owned deck card | Add the facts to `OwnedCharacterStatsSnapshot.AttackPattern`. Forward the existing `AttackPatternSnapshot.Method` to the same method object. Preserve `RangeCells` and `SplashOffsets`. In `OwnedCharacterStatsCalculator`, supply the resolved unit's occlusion and the same targeting method used for the diagram. Preserve the three-argument constructor for existing callers using the historical default wall policy. Production projections must supply the actual policy. |
| Allied or enemy combat unit | Supply the same facts type in `UnitAttackRangeResult.AttackMethod` using the same profile resolution as combat (owned-instance match, then permitted base definition fallback). Match the entity being inspected. The card can read scalar range and movement from `CharacterData.Stats` and legal field cells from the existing range result. |

For the current cannon rules, delivery ignores intervening walls on the way to the chosen impact cell. Splash starts at that cell and can be blocked by a wall between it and an affected cell. Current assets give Cactus Cannon 70% splash and Undead Cannon 50%. Neither percentage belongs in a View template. An ordinary shot gaining situational wall bypass from elevation keeps its definition-level method. Existing combat previews continue to determine legal cells, including adjacent-cell restrictions and terrain effects. The deck diagram retains its existing baseline geometry contract.

**Alternative considered.** A cannon-only boolean would cover a badge but lose the distinction between delivery and splash propagation. A new profile catalog for View would duplicate selection rules. Use the existing profile properties at each existing publication boundary. A shared facts type does not require a new service, Job, registry or Framework registration.

## 4. Change and verification scope

1. **Stage 1.** Extend the facts family, Stage 1 rule owners and unit inspection result projection. A change to a Stomp threshold must update gameplay and the card from one source. Verify entry before a warning, active empty/locked warnings, 50% inclusive, both health crossings and odd maximum HP, recovery, one hit across both boundaries, the full wave → stomp → roar → wave cycle, unavailable basic attack, actual reaction damage/range with modifiers, legacy Roar, Chapter 2, death and battle exit. Check repeated reads preserve RNG, reservations and consumption.
2. **Attack method.** Extend the owned attack snapshot and unit inspection projection. Changing splash percentage or wall policy should require only the owning definition change. Verify player and enemy cannon, ordinary direct fire, a non-default propagation policy, owned specialization/profile selection, an otherwise valid unit temporarily unable to act, unavailable basic attack, and an older caller. Confirm the displayed facts and execution agree while baseline deck diagrams, combat range cells and failure semantics stay intact.
3. **Integration handoff.** Recheck existing Core and CoreIntegration coverage for both changes. Later View acceptance should open the boss before any hover, switch between normal units and both bosses, and compare the owned cannon's deck card with its combat card. A stale answer from a different unit or revision must never populate the selected card. Existing 2nd-chapter callers remain source-compatible. No UI prefab, scene, operational stage, test or runtime code is changed by this design.

Implementation phases and test commands follow design review. This document records the proposed contract and its acceptance criteria. Gameplay and UI execution have not been verified by this design work.
