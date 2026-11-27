using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class SoundWaveWarningTests
    {
        private static readonly CellCoord BossAnchor = new(3, 4);
        private static readonly CellCoord[] Body = (from y in Enumerable.Range(0, 3)
                                                   from x in Enumerable.Range(0, 3)
                                                   select new CellCoord(x, y)).ToArray();

        [TestCase(51, new int[] { 6, 7 }, 3524153451u)]
        [TestCase(50, new int[] { 2, 6, 7 }, 1973856974u)]
        [TestCase(49, new int[] { 2, 6, 7 }, 1973856974u)]
        public void DistinctEdgeAndNeighborColumnsReplayFromTheBattleRandomState(int hp, int[] columns, uint finalRandom)
        {
            var state = State();
            var characters = new[] { Boss(hp), Ally(1, 0), Ally(2, 1), Ally(3, 7) };
            var profiles = Profiles();
            uint random = 17;
            var warning = SoundWaveWarning.Select(state, characters, profiles, ref random);
            Assert.That(warning.BossId, Is.EqualTo(state.Objective.TargetEntityId));
            Assert.That(warning.ControllerTurnSequence, Is.EqualTo(3));
            Assert.That(warning.Columns, Is.EqualTo(columns));
            Assert.That(random, Is.EqualTo(finalRandom));

            uint replay = 17;
            var second = SoundWaveWarning.Select(state, characters.Reverse().ToArray(), profiles, ref replay);
            Assert.That(second.SameValues(warning), Is.True);
            Assert.That(replay, Is.EqualTo(random));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ForcedOrEmptyPoolKeepsRandomAndIgnoresDeadOffFieldAndEnemyUnits(bool empty)
        {
            var characters = new[]
            {
                Boss(40), Ally(2, 3).With(health: new HealthStateSnapshot(0, 100)),
                Ally(3, 4).WithPlacement(CharacterRuntimeArea.Hand, 0, null, null, Array.Empty<CellCoord>()),
                CombatCommandTestData.Character(4, EntityKey.Unit_Demon, new CellCoord(5, 2), Owner.Enemy)
            };
            if (!empty) characters = characters.Append(Ally(1, 0)).ToArray();
            uint random = 17;
            var warning = SoundWaveWarning.Select(State(), characters, Profiles(), ref random);
            Assert.That(warning.IsActive, Is.True);
            Assert.That(warning.Columns, Is.EqualTo(empty ? Array.Empty<int>() : new[] { 0, 1 }));
            Assert.That(random, Is.EqualTo(17u));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MissingOrDeadWaveBossCannotReserve(bool dead)
        {
            uint random = 17;
            var characters = new[] { Boss(dead ? 0 : 100), Ally(1, 3) };
            var profiles = dead ? Profiles() : Array.Empty<CombatAttackProfile>();
            var warning = SoundWaveWarning.Select(State(), characters, profiles, ref random);
            Assert.That(warning.IsActive, Is.False);
            Assert.That(random, Is.EqualTo(17u));
        }

        [Test]
        public void PlayerStartAppendsWarningAndPreservesNonRandomProgressAndStartEffects()
        {
            var original = CombatCommandTestData.Input(empty: true);
            var characters = original.Characters.Select(c => c.With(actionUse: UnitActionUse.Attacked))
                .Append(Boss(51)).ToArray();
            var state = State().With(environmentProgress: new EnvironmentProgressFacts(23, 41, 17));
            var source = CombatCommandTestData.With(original, characters, state, original.Profiles.Concat(Profiles()).ToArray());
            var input = EnemyControllerPhaseTests.Input(source, CombatControllerPhase.StartingPlayer, sequence: 2);
            var started = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());

            Assert.That(started.Accepted, Is.True, started.Reason);
            var warning = started.Events.Last() as CombatSoundWaveWarningEvent;
            Assert.That(warning, Is.Not.Null);
            Assert.That(started.Events.OfType<CombatTurnEvent>().Single().Kind, Is.EqualTo(CombatEventKind.ControllerTurnStarted));
            Assert.That(warning.Reservation.Columns, Is.EqualTo(new[] { 6, 7 }));
            Assert.That(warning.Reservation.ControllerTurnSequence, Is.EqualTo(3));
            Assert.That((warning.ExpectedRandomState, warning.FinalRandomState), Is.EqualTo(((uint?)17, (uint?)3524153451)));
            var committed = CombatCommandComposition.Project(started);
            var progress = committed.State.EnvironmentProgress;
            Assert.That((progress.NextObjectEntryOrdinal, progress.NextSourceId, progress.RandomState), Is.EqualTo((23L, 41L, 3524153451u)));
            Assert.That(committed.Characters.Where(c => c.Owner == Owner.Player).All(c => c.ActionUse == UnitActionUse.Available), Is.True);
            Assert.That(committed.State.SoundWave.SameValues(warning.Reservation), Is.True);
            Assert.That(SoundWaveWarning.Reserve(started), Is.SameAs(started));
        }

        [Test]
        public void WarningContinuesFromHunterSelectionDuringPlayerStart()
        {
            var original = HunterTraitTests.Input();
            var characters = original.Characters.Where(c => c.Owner == Owner.Player || c.EntityId == new EntityId(2))
                .Append(Boss(1)).ToArray();
            var source = CombatCommandTestData.With(original, characters, State(), original.Profiles.Concat(Profiles()).ToArray());
            var input = EnemyControllerPhaseTests.Input(source, CombatControllerPhase.StartingPlayer, sequence: 2);
            var result = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            var wave = result.Events.OfType<CombatSoundWaveWarningEvent>().Single();
            uint afterHunter = input.State.EnvironmentProgress.RandomState;
            EnvironmentRandomSequence.NextIndex(ref afterHunter, 2);
            var trace = new EnvironmentRandomTrace(input.State.EnvironmentProgress.RandomState, declaredDrawsOnly: true);
            foreach (var occurrence in result.Events.TakeWhile(e => e != wave)) trace.Observe(occurrence);
            Assert.That(trace.Matches(afterHunter), Is.True);
            Assert.That(wave.ExpectedRandomState, Is.EqualTo(afterHunter));
            Assert.That(wave.FinalRandomState, Is.EqualTo(result.FinalState.EnvironmentProgress.RandomState));
        }

        private static CharacterCombatFacts Ally(int id, int column) =>
            CombatCommandTestData.Character(id, EntityKey.Unit_Akimbo, new CellCoord(column, 0), Owner.Player);

        private static CharacterCombatFacts Boss(int hp) =>
            CombatCommandTestData.Character(30, EntityKey.Unit_Stage1Boss, BossAnchor, Owner.Enemy)
                .WithPlacement(CharacterRuntimeArea.Field, null, BossAnchor, Rotation4.R0,
                    Body.Select(cell => cell + BossAnchor).ToArray(), new HealthStateSnapshot(hp, 100));

        internal static CombatAttackProfile[] Profiles() =>
            UnitSpecTestFactory.Profiles(new UnitSpec(EntityKey.Unit_Stage1Boss, UnitRole.Regular, 3, 3, Body,
                100, MoveMethod.LiftAndPlace, 7, CategoryKey.Boss, 10, 0, 1,
                new TraitSpec[] { new SoundWaveTraitSpec(5, 2) }, UnitOwnerEligibility.EnemyOnly,
                behavior: new UnitBehaviorSpec(false, false, true)));

        private static CombatCommandState State() =>
            new(8, 8, CombatFlowPhase.PlayerInput, Array.Empty<StructureCombatFacts>(),
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.Player, controllerTurnSequence: 3),
                objective: BattleObjective.DesignatedBoss(new EntityId(30)));
    }
}
