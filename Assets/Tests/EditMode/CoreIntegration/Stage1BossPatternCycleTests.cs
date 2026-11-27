using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class Stage1BossPatternCycleTests
    {
        [Test]
        public void DirectBossHealthWritesAt70Then30ResolveTwoSeparateRoars()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                database: SoundWaveBossEntryTests.Database(mainHealth: 100));
            var state = battle.Buffers.CombatStateReadSink;
            var history = battle.Buffers.CombatResultHistoryReadSink;
            foreach (var (hp, mask) in new[] { (70, 1), (30, 3) })
            {
                var wave = state.Current.SoundWave;
                Assert.That(wave.IsActive, Is.True);
                int start = history.Results.Count;
                long revision = state.QueryRevision;
                var change = BossHealthChange(battle, hp);
                battle.Buffers.BattleWriteSink.Apply(change);
                Assert.That(battle.Character(EntityKey.Unit_Stage1Boss).Health.CurrentHealth, Is.EqualTo(hp));
                Assert.That(state.QueryRevision, Is.EqualTo(revision + 1));
                Assert.That(state.Current.Stage1Pattern.Phase, Is.EqualTo(Stage1RoarPhase.StompPending));
                Assert.That(state.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(mask));
                Assert.That(state.Current.SoundWave.SameValues(wave), Is.True);
                Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(change));
                Assert.That(state.QueryRevision, Is.EqualTo(revision + 1));

                battle.Submit(battle.EndPlayerTurn());
                battle.AdvanceToPlayerOrDay();
                var roar = state.Current.Stage1Pattern.Roar;
                Assert.That(roar.IsActive, Is.True);
                battle.Submit(battle.EndPlayerTurn());
                battle.AdvanceToPlayerOrDay();

                var events = history.Results.Skip(start).SelectMany(r => r.Events).ToArray();
                Assert.That(events.Where(e => e is CombatSoundWaveImpactEvent or CombatStage1StompEvent
                        or CombatStage1RoarWarningEvent or CombatStage1RoarImpactEvent or CombatSoundWaveWarningEvent)
                    .Select(e => e.Kind), Is.EqualTo(new[] { CombatEventKind.SoundWaveImpact, CombatEventKind.Stage1Stomp,
                        CombatEventKind.Stage1RoarWarning, CombatEventKind.Stage1RoarImpact, CombatEventKind.SoundWaveWarning }));
                Assert.That(events.OfType<CombatSoundWaveImpactEvent>().Single().Reservation.SameValues(wave), Is.True);
                Assert.That(events.OfType<CombatStage1RoarImpactEvent>().Single().Reservation.SameValues(roar), Is.True);
                Assert.That(state.Current.Stage1Pattern.Phase, Is.EqualTo(Stage1RoarPhase.Wave));
                Assert.That(state.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(mask));
            }
            battle.Buffers.BattleWriteSink.Apply(BossHealthChange(battle, 100));
            battle.Buffers.BattleWriteSink.Apply(BossHealthChange(battle, 25));
            Assert.That(state.Current.Stage1Pattern.Phase, Is.EqualTo(Stage1RoarPhase.Wave));
        }

        [Test]
        public void DirectCrossingBeforeFirstWaveSurvivesPlayerStart()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, startPlayerTurn: false,
                database: SoundWaveBossEntryTests.Database());
            var state = battle.Buffers.CombatStateReadSink;
            Assert.That(state.Current.SoundWave.IsActive, Is.False);
            var field = state.SoulField;
            battle.Buffers.BattleWriteSink.Apply(new SoulActionChanges(BossHealthChange(battle, 25),
                new SoulFieldChange(field, field), Array.Empty<long>()));
            Assert.That(state.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(3));
            battle.AdvanceToPlayerOrDay();
            Assert.That(state.Current.SoundWave.IsActive, Is.True);
            Assert.That(state.Current.Stage1Pattern.Phase, Is.EqualTo(Stage1RoarPhase.StompPending));
        }

        private static CharacterChanges BossHealthChange(ConfiguredMovementBattle battle, int hp)
        {
            var boss = battle.Character(EntityKey.Unit_Stage1Boss);
            return new CharacterChanges(new[] { new CharacterStateChange(boss,
                boss.WithHealth(new HealthStateSnapshot(hp, boss.Health.MaxHealth))) }, Array.Empty<SoulCountChange>());
        }

        [Test]
        public void CrossingBothThresholdsResolvesWaveThenStompThenOneRoar()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 75, enemyArea: true);
            var buffer = battle.Buffers.CombatStateReadSink;
            var first = buffer.Current.SoundWave;
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(0, 3)));
            Assert.That(buffer.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(buffer.Current.Stage1Pattern.Phase, Is.EqualTo(Stage1RoarPhase.StompPending));
            Assert.That(buffer.Current.SoundWave.SameValues(first), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var history = battle.Buffers.CombatResultHistoryReadSink;
            var opening = history.Results.SelectMany(r => r.Events).ToList();
            var wave = opening.OfType<CombatSoundWaveImpactEvent>().Single();
            var stomp = opening.OfType<CombatStage1StompEvent>().Single();
            var roar = buffer.Current.Stage1Pattern.Roar;
            var warning = opening.OfType<CombatStage1RoarWarningEvent>().Single();
            Assert.That(wave.Reservation.SameValues(first), Is.True);
            Assert.That(opening.IndexOf(stomp), Is.GreaterThan(opening.IndexOf(wave)));
            Assert.That(opening.IndexOf(warning), Is.GreaterThan(opening.IndexOf(stomp)));
            Assert.That(warning.Reservation.SameValues(roar), Is.True);
            Assert.That(stomp.Created.Count, Is.EqualTo(2));
            Assert.That(buffer.Current.SoundWave.IsActive, Is.False);

            var debris = buffer.Current.Structures.First(s => s.IsStage1Debris && s.Anchor == new CellCoord(1, 0));
            var brace = debris.Anchor + CellCoord.Up;
            Assert.That(roar.Cells.Contains(brace), Is.True);
            battle.Move(battle.Actor, brace);
            Assert.That(buffer.Current.Stage1Pattern.Roar.SameValues(roar), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            bool areaHit = false;
            for (int i = 0; i < 32 && buffer.Current.Stage1Pattern.Roar.IsActive; i++)
            {
                var hp = battle.Actor.Health.CurrentHealth;
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
                if (result.Attack.HasValue && result.Attack.Value.AttackerId == battle.Character(EntityKey.Unit_Gravekeeper).EntityId)
                {
                    Assert.That(result.Attack.Value.AffectedCells.ToArray(), Does.Contain(debris.Anchor));
                    Assert.That(buffer.Current.Structures.Single(s => s.EntityId == debris.EntityId).Health.CurrentHealth, Is.EqualTo(1));
                    areaHit = true;
                }
                var strike = result.Events.OfType<CombatStage1RoarImpactEvent>().SingleOrDefault();
                if (strike == null) continue;
                Assert.That(areaHit, Is.True);
                Assert.That(strike.Reservation.SameValues(roar), Is.True);
                Assert.That(battle.Actor.Health.CurrentHealth, Is.EqualTo(hp - 10));
                Assert.That(battle.Actor.Anchor, Is.EqualTo(brace));
                Assert.That(result.Events.OfType<CombatStage1RoarSettledEvent>().Single().BracingDebrisIds, Does.Contain(debris.EntityId));
                Assert.That(buffer.Current.Structures.Any(s => s.EntityId == debris.EntityId), Is.False);
            }
            battle.AdvanceToPlayerOrDay();
            Assert.That(buffer.Current.Stage1Pattern.Roar.IsActive, Is.False);
            Assert.That(buffer.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(buffer.Current.SoundWave.Columns.Count, Is.EqualTo(3));
            Assert.That(history.Results.SelectMany(r => r.Events).OfType<CombatStage1RoarImpactEvent>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void CrossingSecondThresholdDuringWarningUsesSameRoar()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 35);
            var state = battle.Buffers.CombatStateReadSink;
            var corner = new CellCoord(0, 3);
            battle.Submit(battle.Attack(battle.Actor, corner));
            Assert.That(state.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(1));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var roar = state.Current.Stage1Pattern.Roar;
            Assert.That(roar.IsActive, Is.True);
            battle.Submit(battle.Attack(battle.Actor, corner));
            Assert.That(state.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(3));
            Assert.That(state.Current.Stage1Pattern.Roar.SameValues(roar), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            Assert.That(state.Current.SoundWave.IsActive, Is.True);
            Assert.That(battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatStage1StompEvent>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void PlayerHitRemovesPublishedDebrisDuringTheResponseTurn()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 35);
            var buffer = battle.Buffers.CombatStateReadSink;
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(0, 3)));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var locked = buffer.Current.Stage1Pattern.Roar;
            var piece = buffer.Current.Structures.First(s => s.IsStage1Debris);
            battle.Submit(battle.Attack(battle.Main, piece.Anchor));
            Assert.That(buffer.Current.Structures.Any(s => s.EntityId == piece.EntityId), Is.False);
            Assert.That(buffer.Current.Stage1Pattern.Roar.SameValues(locked), Is.True);
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var hit), Is.True);
            Assert.That(hit.Events.OfType<CombatStage1DebrisRemovedEvent>().Single().Removed.Single().EntityId, Is.EqualTo(piece.EntityId));
        }

        [Test]
        public void PublishedAttackCannotDropOrInventAThresholdCrossing()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 35);
            var state = battle.Buffers.CombatStateReadSink;
            var initial = state.Current;
            var definition = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(battle.Database, 1, new StageKey(1101));
            var services = new ConfiguredMovementBattle.PublicationServices(battle, definition, battle.Core.ChapterProgression);
            var input = services.Attack(battle.Actor, new CellCoord(0, 3));
            var actual = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            foreach (var pattern in new[] { Stage1PatternState.Empty, Stage1PatternState.Empty.ObserveCrossings(3) })
            {
                var forged = actual.WithFinalState(actual.FinalState.With(stage1Pattern: pattern));
                Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
                Assert.That(state.Current, Is.SameAs(initial));
            }
            var stripped = new CombatCommandInput(input.Number, input.Kind, input.ActorId, input.Aim, input.State,
                input.Characters, input.Profiles.Where(p => p.Definition.Key != EntityKey.Unit_Stage1Boss).ToArray(), input.Main, input.Owned,
                input.SoulCounts, input.Souls, input.Artifacts, input.TargetCell, input.Rotation, input.Battle,
                input.ProcessingKind, input.Path, input.MovementContext, input.BattleInstanceId, input.ArtifactItems,
                input.EnvironmentBindings, input.ObstacleContents, input.ItemKey, input.ItemInventory, input.ItemDefinitions,
                input.GoldBalance, input.FameBalance, input.Membership, input.ExpectedBattleInstanceId,
                input.ExpectedControllerTurnSequence, input.ExpectedMoveCommandNumber, input.SweepSide);
            var missingCrossing = actual.WithFinalState(actual.FinalState.With(stage1Pattern: Stage1PatternState.Empty));
            var missingProfile = CombatCommandComposition.Merge(stripped, new[] { missingCrossing });
            var error = Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(missingProfile));
            Assert.That(error.Message, Does.Contain("음파 정의"));
            Assert.That(state.Current, Is.SameAs(initial));
            battle.Buffers.BattleWriteSink.Apply(actual);
            Assert.That(state.Current.Stage1Pattern.ConsumedThresholdMask, Is.EqualTo(1));
        }

        [Test]
        public void BossDeathDuringRoarWarningCancelsTheStrike()
        {
            using var battle = SoundWaveCycleTests.Open(actorPower: 50);
            var state = battle.Buffers.CombatStateReadSink;
            var corner = new CellCoord(0, 3);
            battle.Submit(battle.Attack(battle.Actor, corner));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            Assert.That(state.Current.Stage1Pattern.Roar.IsActive, Is.True);
            battle.Submit(battle.Attack(battle.Actor, corner));
            Assert.That(state.Current.Phase, Is.EqualTo(CombatFlowPhase.Finished));
            Assert.That(state.Current.Stage1Pattern, Is.SameAs(Stage1PatternState.Empty));
            Assert.That(battle.Buffers.CombatResultHistoryReadSink.Results.SelectMany(r => r.Events)
                .OfType<CombatStage1RoarImpactEvent>(), Is.Empty);
        }
    }
}
