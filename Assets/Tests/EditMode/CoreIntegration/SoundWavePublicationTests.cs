using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class SoundWavePublicationTests
    {
        [Test]
        public void PlayerStartRequiresTheSelectedColumnsWarningAndRandomProgressTogether()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                startPlayerTurn: false, database: SoundWaveBossEntryTests.Database());
            var read = battle.Buffers.CombatStateReadSink;
            var input = Publication(battle).Assembler.Assemble(new CombatActionRequest(0,
                CombatCommandKind.StartControllerTurn, default, default, processingKind: CombatProcessingKind.Advance,
                expectedBattleInstanceId: read.BattleInstanceId, expectedControllerTurnSequence: 0));
            var result = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            var warning = result.Events.OfType<CombatSoundWaveWarningEvent>().Single();
            var state = result.FinalState;
            var initial = read.Current;

            Reject(result.WithFinalState(state.With(soundWave: SoundWaveReservation.Empty)));
            Reject(result.WithFinalState(state.With(environmentProgress: input.State.EnvironmentProgress)));
            Reject(CombatCommandComposition.WithEvents(result, result.Events.Where(e => e != warning).ToArray()));
            Reject(CombatCommandComposition.WithEvents(result, result.Events.Concat(new[] { warning }).ToArray()));
            Reject(CombatCommandComposition.WithEvents(result, new[] { (CombatEvent)warning }
                .Concat(result.Events.Where(e => e != warning)).ToArray()));
            var different = new SoundWaveReservation(warning.Reservation.BossId, warning.Reservation.ControllerTurnSequence,
                new[] { Enumerable.Range(0, state.BoardWidth).First(x => !warning.Reservation.ContainsColumn(x)),
                    warning.Reservation.Columns[0] });
            var swapped = new CombatSoundWaveWarningEvent(different, warning.ExpectedRandomState, warning.FinalRandomState);
            Reject(CombatCommandComposition.WithEvents(result.WithFinalState(state.With(soundWave: different)),
                result.Events.Select(e => e == warning ? swapped : e).ToArray()));

            battle.Buffers.BattleWriteSink.Apply(result);
            var committed = read.Current;
            Assert.That(committed.SoundWave.SameValues(warning.Reservation), Is.True);
            Assert.That(committed.SoundWave.IsActive, Is.True);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(result));
            Assert.That(read.Current, Is.SameAs(committed));

            void Reject(CombatCommandTransition forged)
            {
                Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
                Assert.That(read.Current, Is.SameAs(initial));
            }
        }

        [Test]
        public void AttackCannotClearWarningOrReplayItsWarningEvent()
        {
            using var battle = SoundWaveBossEntryTests.Open();
            var read = battle.Buffers.CombatStateReadSink;
            var prior = read.Current;
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var start), Is.True);
            var warning = start.Events.OfType<CombatSoundWaveWarningEvent>().Single();
            var input = Publication(battle).Attack(battle.Actor, new CellCoord(0, 3));
            var attack = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(attack.Accepted, Is.True, attack.Reason);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(
                attack.WithFinalState(attack.FinalState.With(soundWave: SoundWaveReservation.Empty))));
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(
                CombatCommandComposition.WithEvents(attack, attack.Events.Concat(new[] { warning }).ToArray())));
            var premature = new CombatSoundWaveImpactEvent(prior.SoundWave);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(
                CombatCommandComposition.WithEvents(attack, attack.Events.Prepend(premature).ToArray())));
            Assert.That(read.Current, Is.SameAs(prior));
            battle.Buffers.BattleWriteSink.Apply(attack);
            Assert.That(read.Current.SoundWave.SameValues(warning.Reservation), Is.True);
        }

        [Test]
        public void EnemyEndCannotSkipImpactOrRetainTheConsumedReservation()
        {
            using var battle = SoundWaveBossEntryTests.Open();
            var read = battle.Buffers.CombatStateReadSink;
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            var before = read.Current;
            Assert.That(before.CommandState.Turn.ControllerPhase, Is.EqualTo(CombatControllerPhase.Enemy));
            var input = Publication(battle).EnemyStep();
            var result = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            var impact = result.Events.OfType<CombatSoundWaveImpactEvent>().Single();
            var end = result.Events.OfType<CombatTurnEvent>().Single(e => e.Kind == CombatEventKind.EnemyPhaseEnded);
            Assert.That(impact.Reservation.SameValues(before.SoundWave), Is.True);
            var skipped = CombatTurnCalculator.Changed(input, input.Characters.ToDictionary(c => c.EntityId),
                result.FinalState, new[] { end });
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(skipped));
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(
                result.WithFinalState(result.FinalState.With(soundWave: before.SoundWave))));
            Assert.That(read.Current, Is.SameAs(before));
            battle.Buffers.BattleWriteSink.Apply(result);
            Assert.That(read.Current.SoundWave.IsActive, Is.False);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(result));
        }

        [Test]
        public void AbandoningClearsThePublishedWarningAndKeepsThePreviousSnapshotImmutable()
        {
            using var battle = SoundWaveBossEntryTests.Open();
            var read = battle.Buffers.CombatStateReadSink;
            var before = read.Current;
            Assert.That(before.SoundWave.IsActive, Is.True);
            Assert.That(battle.Core.BattleCompletion.AbandonBattle(), Is.EqualTo(BattleAbandonResult.Abandoned));
            Assert.That(read.Current.SoundWave.IsActive, Is.False);
            Assert.That(before.SoundWave.IsActive, Is.True);
        }

        private static ConfiguredMovementBattle.PublicationServices Publication(ConfiguredMovementBattle battle)
        {
            var definition = CoreIntegrationTestData.DatabaseSource(battle.Buffers).Read(
                battle.Database, 1, new StageKey(1101));
            return new ConfiguredMovementBattle.PublicationServices(battle, definition, battle.Core.ChapterProgression);
        }
    }
}
