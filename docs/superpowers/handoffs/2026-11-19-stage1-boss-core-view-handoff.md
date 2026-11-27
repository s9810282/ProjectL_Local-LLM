# Stage 1 boss presentation handoff

**Activation status.** The pattern is implemented against a test-owned Core encounter. Production stage 2135 still uses the legacy boss. Stage 2299 and the unregistered Test2 example retain their existing definitions. For Play Mode acceptance, use a separately configured development encounter with the Sound Wave boss after the View owner connects the presentation.

## Read the committed warning

At combat installation and after each result finishes playing, read `CombatStateReadSink.Current` and the characters from the same `BattleInstanceId` and `QueryRevision`. `CombatDisplayValueReader.Read` already passes both to `CombatSceneDisplay`. Use `CombatSceneDisplay.RefreshCore` for reconciliation. During playback, consume `CombatResult.Events` in order. An early refresh from the final snapshot can remove cover before its blocking animation.

| Published fact | What to display |
| --- | --- |
| `Current.SoundWave` | When `IsActive` is true, shade each published `Columns` value across the field. The boss and player turn are identified by `BossId` and `ControllerTurnSequence`. An active reservation can contain zero columns. Moving a unit, hovering, or crossing 50% HP keeps the current columns. |
| `Current.Stage1Pattern.Roar` | When active, shade exactly `Cells`. `Direction` supplies the fan facing. The eventual push is downward for all three facings. Player or enemy movement during the response turn leaves the displayed cells fixed. |
| `Current.Structures` | Filter live `StructureCombatFacts.IsStage1Debris` entries and bind each piece to its `EntityId` and `Anchor`. Its definition key is `Structure_Stage1Debris` (30) and its durability is one hit. Reconcile surviving IDs on refresh and release removed IDs. |
| `CharacterData.OccupiedCells` | The nine cells refer to one boss ID and health bar. For a single-cell attack retain the clicked cell supplied by the field mapper, including a corner. `CombatCharacterQueries.FindAnyAt` already searches all occupied cells. Continue to use Core's `AttackAims` and `AttackAim.ForCell`. |

Core owns the warning draw, target selection, threshold consumption, damage, displacement and debris lifetime. The pattern phases are `Wave`, `StompPending`, `AwaitingWarning` and `Warned`. Draw a warning only when the relevant reservation is active. Clear the old overlay on consumption, boss death or completion, and release battle-owned visuals on scene detach. Re-entering combat reads a fresh snapshot.

## Play one threshold cycle

1. At a surviving player-turn start, `CombatSoundWaveWarningEvent.Reservation` (79) supplies the columns. Make them visible before enabling input. If a hit and its chain cross 70% or 30%, keep those columns through the rest of this turn. One hit crossing both thresholds schedules one Roar.
2. After ordinary enemy actions, `CombatSoundWaveImpactEvent.Reservation` (80) identifies the warning to consume. Play the published damage, deaths, movement and falls in order. `CombatSoundWaveSettledEvent` (81) closes the impact. A wall or intercepted debris protects cells behind it for the wave. A Heavy and player units farther down its column can take damage and hold position even when the Heavy dies.
3. A scheduled `CombatStage1StompEvent` (82) supplies `BossId` and `Created` after the wave. Show each created structure at its published cell. Zero, one and two pieces are all valid. Keep surviving debris on the board between result sequences.
4. At the next player-turn start, `CombatStage1RoarWarningEvent.Reservation` (84) supplies the locked fan. Give the player the whole turn to respond. A player hit can destroy debris. An ordinary enemy area attack crossing the piece leaves it in place.
5. At the following enemy end, `CombatStage1RoarImpactEvent.Reservation` (85) consumes that fan. Let the character events drive HP changes and each actual movement step. A braced unit takes damage and stops above the blocking piece. `CombatStage1RoarSettledEvent` (86) exposes `Impact` and `BracingDebrisIds`. Hold debris through the last forced move. For each structure in `CombatStage1DebrisRemovedEvent.Removed` (83), release its `EntityId`. Use `Cause` to identify the triggering occurrence. Unused debris outside the fan stays on the field.
6. A surviving next player turn publishes a fresh Sound Wave. If an attack or its chain ends the battle, clear the telegraph on completion. Abandonment also clears the current reservation. Resume from the next encounter's own published state.

For example, a unit that leaves a warned column before impact can escape while a second unit entering the column can be hit. During Roar, a unit that enters a previously empty cell of the published fan can be hit even if a different facing would now cover more units.

## View integration work

- Route the Stage 1 warning, impact, settlement, stomp and removal types in `CombatEventTypeTable` and the corresponding playback handlers. The current table skips unknown types. Apply each ordinary HP change, forced step and fall once. Use settlement to end the sequence after the last hit or push.
- Give the committed warning an overlay with its own lifetime. `CombatRoarForecastTracker` serves existing counter-based bosses and issues background preview requests. `CombatRoarEventHandler` consumes `CombatRoarEvent`. Preserve that path for legacy encounters. The Stage 1 events supply a locked area directly, including when the player is aiming or moving.
- The current View catalog has no unit visual for debris key 30. `FieldUnitPresenter` acquires a visual for every live structure by `Definition.Key`, and `UnitVisualTable.GetUnitVisual` throws on a missing key. Register a debris appearance for this path or give a debris presenter exclusive ownership of those entries. Cover spawn, destruction during a player attack, wave interception, Roar cleanup and detach.
- Check the boss appearance under the actual encounter unit key. The existing `UnitVisual_StageBoss1` row is keyed to 18. The current trait visual table has no row for `TraitKey.SoundWave` (550). `UnitCardTraitContent.Read` requires that row when opening the boss information card. Optional combat VFX lookups skip missing trait visuals. A token-free description works. For editable numeric tokens, bind them to the published `SoundWaveTraitSpec` settings through `TraitDescriptionBindings`.

## Unity playback acceptance

Core calculation and Buffer tests establish gameplay facts. View integration, Unity compilation of the connected presentation, and user-observed playback are pending. The View owner checks these items in the editor after connecting presentation.

- [ ] Enter the Stage 1 encounter, open the boss information card, and target a single corner of the 3×3 body. Verify one boss identity, one HP bar, and matching preview and result.
- [ ] See the wave warning before input. Move one ally out and another into a warned column. Verify the original warning persists, ordinary enemies act, and only the exposed unit takes the wave.
- [ ] Cross a threshold, finish the warned wave, and watch the stomp. Confirm each created piece stays visible through the next player turn and through an ordinary enemy area attack.
- [ ] Move one unit into the locked Roar fan and brace it above debris. Verify damage, downward movement, the stop, and debris removal in order. Check that unused debris outside the fan remains visible when the next wave appears.
- [ ] Kill the boss with a warning active, then exercise abandonment in a fresh encounter. Re-enter an ordinary or legacy counter-Roar stage and confirm the previous overlays and pieces are gone.
