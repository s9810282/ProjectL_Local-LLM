# Chapter 2 Tail Boss Presentation Contract

> **2026-11-22 update:** `TailBossPresentation` now carries `Patterns` (UI facts for the boss's non-trait patterns) and no longer has `ConsumedThresholdPercents`. See [Pattern facts for UI](#pattern-facts-for-ui). Design: [pattern UI facts](../specs/2026-11-22-chapter2-tail-boss-pattern-ui-facts-design.md). Not yet sent to the View worker.

## Read after publication

At a normal combat refresh boundary, read `CombatStateReadSink.Current` and pass the character read sink from the same `IBufferQuery` to `Current.ReadTailBossPresentation(CharacterReadSink)`. Read both from one published `BattleInstanceId` and `QueryRevision`. The call returns null for an ordinary encounter. An earlier retained read result remains an immutable snapshot. Use `CombatResult.Events` for in-progress playback and use the snapshot to reconcile the display when that playback finishes.

| Field | Presentation use |
|---|---|
| `BossId`, `BodyCells` | Bind the actor and its current footprint. Tail hits and body hits use the same actor ID and HP. |
| `Phase`, `TailCell` | Show tail contact only at the published exposed cell, when present. A filled cliff can still carry an exposed tail. |
| `WarningCenter`, `WarningFireCells` | Draw the center and surrounding fire separately. A warning with a null center has an empty area. |
| `SweepArea` | Use each `TailSweepCell.Cell` and `Step` for the display arrows. The area is geometric, independent of current targets, walls, and knockback immunity. |
| `PendingSweep` | Show the current sweep reservation. |
| `Patterns` | Show which patterns the boss has, their values and threshold progress. See [Pattern facts for UI](#pattern-facts-for-ui). |

Render the active tail as a cell contact of the boss. For a single-cell aim use `AttackAim.ForCell(tailCell)`. Direction and all-target attacks use the aim offered by the existing `AttackAims` response. Attack validation, movement admission, and turn advancement remain in Core. A Thorn Bomb attached to the tail uses the exposed tail cell as its explosion center. After retraction it uses the boss's body anchor.

### Pattern facts for UI

Terrain Shatter and Tail Sweep are boss patterns, not traits, so they never appear in the character's trait statuses. `Patterns` lists them in display order: `TerrainShatterPatternFacts`, then `TailSweepPatternFacts`. Each has a `Key` (`BossPatternKey.TerrainShatter = 10`, `TailSweep = 20`); the numbers are stable, so View tables can key on them. The list is the same in every phase, including `Finished`.

| Type | Fields |
|---|---|
| `TerrainShatterPatternFacts` | `CenterDamage`, `SurroundingFireDamage`, `FriendlyFire` |
| `TailSweepPatternFacts` | `Damage`, `Radius`, `PushDistance`, `FriendlyFire`, `Thresholds` (descending percent) |
| `TailSweepThreshold` | `Percent`, `Health`, `Consumed` |

- Damage values are base values. Defense, shields, modifiers and reactions still apply, so label them as base damage.
- `FriendlyFire = false` hits only player-side units; `true` also hits the boss's allies.
- `Health` is the highest HP that counts as crossing the threshold: `floor(definition max HP × percent / 100)`, using the definition pinned at battle entry. This is the same rule the pattern uses; current max HP changes (buffs) do not move it. Do not recompute it in View.
- `Consumed` is permanent; healing does not restore it. A crossing sets `PendingSweep`. Several crossings merge into one reservation, which resolves at the enemy turn start that ends the exposed phase.
- Center-selection rows and AI scores are not published. Core alone creates these objects.

**UI proposal (View worker decides):**

1. A View DB table `BossPatternVisual` keyed by `BossPatternKey` (icon, display name, description template), wired like the other View tables (`ViewTableKey`, `ViewDataBase`, `ViewDataBaseFactory`, `ViewGroup.asset`).
2. Description tokens in the style of `TraitDescriptionBindings`, for example 지형 분쇄 `{중심피해}`, `{화염피해}`; 꼬리 휩쓸기 `{피해}`, `{반경}`, `{밀림거리}`, `{체력경계}` ("80%·50%·30%·10%"), `{다음경계체력}` (the highest unconsumed threshold's `Health`).
3. UnitInfo: when the inspected character is `BossId`, `CombatInspectionInfoMapper` appends the pattern entries to the unit ability section. Pass it the snapshot read at the same refresh. Do not fake `TraitKey` entries: `UnitCardTraitContent` checks its count against `TraitSettingsSet.Display`.
4. Optional HUD status while `PendingSweep` is true or `TailCell` is present. Its hover text can use `Phase` and the next unconsumed threshold.

## Play the published event sequence

| Sequence | Playback |
|---|---|
| `ControllerTurnStarted` plus existing start effects and reinforcements, then `CombatTerrainShatterWarningEvent` | Display the locked center and clipped fire cells from the warning's payload. Turn-start reactions can change or finish the pattern before a warning occurs. |
| `CombatTerrainShatterEvent`, hit and ordinary reaction events, optional landing/fall, then `CombatTerrainShatterCliffEvent` | Use the source event's `BossId` and `AttackGroup` to associate damage. Update the center terrain from the cliff event's `Final`. `Expected` is null for a new terrain source. The following pattern-state event publishes the exposed tail. |
| `CombatTailBossPatternStateEvent` with `Warning → Exposed` and a null final center | Clear the warning. This is the scheduled shatter cancellation. The terrain, tail contact, and damage display follow the effects actually published in the result. |
| `CombatTailBossPatternStateEvent` with `Exposed → AwaitWarning`, then an optional `CombatTailSweepEvent` | Remove the old tail before playing sweep damage or movement. A reserved sweep includes immutable area and direction data on the sweep event even if a reaction ends the battle. Use ordinary health, fall, and character movement events for the consequences. `CombatTailSweepPushEvent` groups its exact steps for playback. |
| Outcome and pattern state `Finished` | Clear warning, tail, and sweep overlays at completion. Voluntary abandonment uses the existing completion transaction and the resulting finished snapshot. |

Play events in their published order. A pattern can produce ordinary reaction events in the same result, including Thorn Bomb detonations and legacy roars. Associate each reaction with its own occurrence and attack group. The latest snapshot is for display reconciliation after playback.

## View integration before activation

- `CombatEventTypeTable`, `CombatEventHandlerTable`, and `CombatSceneEventPresenter` need entries for the existing tail-pattern event kinds 69–77. Apply the boss/group source from the shatter and sweep occurrence events to existing hit association and pacing rules.
- `CombatTerrainChanges` and the field facts refresh need to consume `CombatTerrainShatterCliffEvent` for both new and replaced sources. Keep the cliff visible after retraction and use the ordinary fill consequence.
- `CombatViewRefresh` and the field overlay should consume the read snapshot at established refresh boundaries. Maintain display ownership of telegraph colors, arrow visuals, tail hit presentation, and cleanup in View.
- At refresh, join state and character facts in `CombatDisplayValueReader`. During attack playback, read each contact's part, cells, role and delivery index. `CombatAttackTrajectory`, `CombatProjectileContacts` and `CombatHitGate` need to distinguish hits on one owner's different parts. An aggregate hit can have `Role.None` when the tail is primary and the body receives splash.
- Show the boss's patterns from `Patterns` (proposal in [Pattern facts for UI](#pattern-facts-for-ui)). The boss unit has no traits, so the trait path alone shows nothing.
- For a multi-part hit, use each contact's `ReadDamage()` value to explain its own damage stages when present. Show one recipient HP change. Use the projectile impact cell and incoming direction for that delivery index on a bent or piercing path.
- Event 77 summarizes forced steps already published as movement events. Play each step once. Immune targets can have an empty step list. A terminal reflection can end the result before any push. The terrain presenter must handle both a new cliff with a null expected source and a replacement of existing ground.
- `Unit_Chapter2TailBoss` is registered in the InGame unit table. `Combat_Chapter2_TailBoss_Draft.asset` is a controlled, standalone combat detail using the shared 15×15 field. Stage 2299 still points to its existing combat detail. Activation requires the boss visual entry, event presentation, and explicit review of the encounter content and map connection.

The Core validation in Phase 6 covers the database adapter, normal turn progression, cell-aim preview and execution, the presentation snapshot, and ordered publication. PlayMode and visual acceptance belong to the activation review.

### Unity acceptance checklist

Use the standalone draft in a controlled encounter after wiring the View consumers. Record the tested scene, revision and result for each check before connecting the production stage.

- [ ] On the first player turn, show the warning center and fire ring at the published cells. Move a unit and verify the warning stays locked. On the first enemy turn, play damage, reactions, landing or fall, and cliff creation in event order.
- [ ] Aim at the exposed tail, then at the body. Verify preview and hit feedback use each contact's cells and the same boss health bar. When an attack reaches both parts, show the recorded delivery order. When its first hit is lethal, show one defeat and one completion.
- [ ] Fill an exposed tail cliff. Verify the floor changes, the tail remains targetable, and placement and movement still reject the cell. Verify a filled cell becomes available after retraction.
- [ ] Attach a Thorn Bomb with a tail-primary attack that also splashes the body. Show one attachment. Check the explosion center while that tail remains exposed and after retraction. Use the published explosion center for playback.
- [ ] In separate encounters, observe a blocked center and a warning without a candidate. Verify the warning clears on schedule, with no shatter damage, cliff or tail. Cross a threshold and verify the reserved sweep still plays at the second enemy start.
- [ ] Observe one retraction without a reservation and one with a reservation. For the latter, show retraction before sweep hits and pushes. Check wall stops, diagonal pushes and falls against the published steps. On the next player turn, show the new warning.
- [ ] Inspect the boss. Verify UnitInfo shows Terrain Shatter and Tail Sweep with the published values. After a threshold crossing, verify that threshold shows as consumed and the next-threshold HP moves to the following entry.
- [ ] End the encounter during a reaction and exercise voluntary abandonment. Verify overlays clear, input closes, and the next battle starts with its own state. Re-enter an ordinary stage and the Chapter 1 boss stage to check their presentation.
- [ ] Review the stage 2299 content difference before changing the connection. The current detail includes ordinary enemies, deployment cells, terrain, railway, rockfall, haboob and wall corner-cut settings. The standalone draft uses the shared field defaults. Obtain encounter-content approval for the intended combination and update the asset test that currently asserts the live Chapter 1 boss binding.
