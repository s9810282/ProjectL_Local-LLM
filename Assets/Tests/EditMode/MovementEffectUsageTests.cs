using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Tests.Core
{
    public sealed class MovementEffectUsageTests
    {
        [Test]
        public void AccelerationUndo_SubtractsOnlyMoveGain()
        {
            var input = TraitCombatFixtures.Equip(MovementUndoTestData.Route(), EntityKey.Unit_Akimbo, new AccelerationTraitSpec(1));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == input.ActorId
                ? c.With(stats: AccelerationTraitRule.WithHeld(c.Stats, 7)) : c).ToArray());
            var before = input.Characters.Single(c => c.EntityId == input.ActorId);
            var move = MovementUndoTestData.Run(input);
            Assert.That(AccelerationTraitRule.Held(MovementTestData.Actor(move).Stats), Is.EqualTo(10));
            var undo = MovementUndoTestData.Run(MovementUndoTestData.Undo(move));
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            Assert.That(MovementTestData.Actor(undo).SameValues(before), Is.True);
            Assert.That(undo.UndoMovement.RemovedEffects.Single(), Is.TypeOf<MovementAccelerationReceipt>());
        }

        [Test]
        public void TrailUndo_PreservesOverlapAndNeverRewindsAllocation()
        {
            var input = TraitCombatFixtures.Equip(MovementUndoTestData.Route(), EntityKey.Unit_Akimbo,
                new GroundCompactionTraitSpec(1, 1), new DustScreenTraitSpec(1, 20, 1));
            var earlier = TraitTrailTestData.Trail(10, input.Path.Origin, TraitKey.GroundCompaction, source: 9);
            input = TraitTrailTestData.Environment(input, earlier);
            var move = MovementUndoTestData.Run(input);
            var undo = MovementUndoTestData.Run(MovementUndoTestData.Undo(move));
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            Assert.That(undo.FinalState.Environment.Tiles.Single(t => t.Id == 10).SameValues(earlier), Is.True);
            Assert.That(undo.FinalState.Environment.Tiles.OfType<TraitTrailFact>().Where(t => t.Id != 10).All(t => !t.Active), Is.True);
            Assert.That(undo.FinalState.EnvironmentProgress.NextSourceId, Is.EqualTo(move.FinalState.EnvironmentProgress.NextSourceId));
            Assert.That(undo.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(move.FinalState.EnvironmentProgress.RandomState));
            Assert.That(move.FinalState.Environment.Tiles.OfType<TraitTrailFact>().All(t => t.Active), Is.True);
        }

        [Test]
        public void BaseRangeDeparture_LeavesBothMovesIndependentlyUndoable()
        {
            var input = ProducerAcrossAlly();
            var producer = MovementUndoTestData.Run(input);
            Assert.That(producer.FinalState.MovementUndo.TryGet(input.ActorId, out _), Is.True, "Newly created ground must not consume its own move.");
            var request = MovementUndoTestData.Command(MovementUndoTestData.After(producer), CombatCommandKind.Move,
                actor: new EntityId(20), path: new MovementPath(new[] { new CellCoord(1, 2), new CellCoord(2, 2) }));
            var consumer = MovementUndoTestData.Run(request);
            Assert.That(consumer.Accepted, Is.True, consumer.Reason);
            Assert.That(consumer.FinalState.MovementUndo.TryGet(input.ActorId, out _), Is.True);
            var undoProducer = UndoFrom(consumer, producer);
            Assert.That(undoProducer.Accepted, Is.True, undoProducer.Reason);
            Assert.That(undoProducer.FinalState.MovementUndo.TryGet(request.ActorId, out _), Is.True);
            var undoConsumer = MovementUndoTestData.Run(MovementUndoTestData.Undo(consumer));
            Assert.That(undoConsumer.Accepted, Is.True, undoConsumer.Reason);
            Assert.That(undoConsumer.FinalState.MovementUndo.TryGet(input.ActorId, out _), Is.True);
            Assert.That(undoConsumer.FinalState.Environment.SameValues(producer.FinalState.Environment), Is.True);
        }

        [TestCase(0, 2, true)]
        [TestCase(1, 2, false)]
        [TestCase(2, 2, false)]
        [TestCase(1, 3, true)]
        public void ExtendedDeparture_UsesStrongestSurvivingHistoricalTrail(int alternativeBonus, int distance, bool followsProducer)
        {
            var input = ProducerAcrossAlly(new GroundCompactionTraitSpec(2, 1));
            if (alternativeBonus > 0)
                input = TraitTrailTestData.Environment(input, TraitTrailTestData.Trail(20, new CellCoord(1, 2),
                    TraitKey.GroundCompaction, movement: alternativeBonus, source: 99));
            var producer = MovementUndoTestData.Run(input);
            var request = MovementTestData.WithMovement(ConsumerRequest(producer, distance), 1);
            var consumer = MovementUndoTestData.Run(request);
            var undo = UndoFrom(consumer, producer);
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            var after = MovementUndoTestData.After(undo).Characters.Single(c => c.EntityId == request.ActorId);
            Assert.That(after.Anchor, Is.EqualTo(followsProducer ? request.Path.Origin : request.Path.Endpoint));
            Assert.That(undo.FinalState.MovementUndo.TryGet(request.ActorId, out _), Is.EqualTo(!followsProducer));
            var undoConsumer = UndoFrom(consumer, consumer);
            var producerAlone = UndoFrom(undoConsumer, producer);
            Assert.That(producerAlone.Accepted, Is.True, producerAlone.Reason);
            Assert.That(producerAlone.Events.OfType<CombatCharacterEvent>().Count(e => e.Kind == CombatEventKind.Returned), Is.EqualTo(1));
        }

        [Test]
        public void PartiallyExecutedDeparture_UsesDistanceSpentInsteadOfRequestedRoute()
        {
            var producer = MovementUndoTestData.Run(ProducerAcrossAlly());
            var request = MovementTestData.WithMovement(ConsumerRequest(producer), 1);
            var projection = new MovementProjection(request);
            projection.BeginOrdinaryMove();
            projection.Enter(new CellCoord(2, 2));
            projection.Stop(MovementStopReason.NextStepInvalid);
            var partial = MovementUndoPolicy.Reconcile(projection.Transition());
            Assert.That(partial.PathMovement.DistanceSpent, Is.EqualTo(1));
            var undo = UndoFrom(partial, producer);
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            Assert.That(undo.FinalState.MovementUndo.TryGet(request.ActorId, out _), Is.True);
        }

        [Test]
        public void TransitiveDeparture_ReturnsGrandchildBeforeItsProducer()
        {
            var input = ProducerAcrossAlly();
            var grandchild = input.Characters.Single(c => c.CharacterKey == EntityKey.Unit_MainCharacter);
            input = TraitCombatFixtures.Characters(input, input.Characters.Select(c => c.EntityId == grandchild.EntityId
                ? CombatMovementCalculator.MoveTo(c, new CellCoord(2, 2)) : c).ToArray());
            input = TraitCombatFixtures.Equip(input, EntityKey.Unit_Demon, new LeapTraitSpec(), new GroundCompactionTraitSpec(1, 1));
            var first = MovementUndoTestData.Run(input);
            var second = MovementUndoTestData.Run(MovementTestData.WithMovement(ConsumerRequest(first), 1));
            var request = MovementUndoTestData.Command(MovementUndoTestData.After(second), CombatCommandKind.Move,
                actor: grandchild.EntityId, path: new MovementPath(new[] { new CellCoord(2, 2), new CellCoord(2, 3), new CellCoord(2, 4) }));
            var third = MovementUndoTestData.Run(MovementTestData.WithMovement(request, 1));
            var undo = UndoFrom(third, first);
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            Assert.That(undo.Events.OfType<CombatCharacterEvent>().Where(e => e.Kind == CombatEventKind.Returned).Select(e => e.Final.EntityId.Value),
                Is.EqualTo(new[] { 10, 20, 1 }));
        }

        [Test]
        public void CommittedConsumer_RequiresOneOfTwoInterchangeableProducersToRemain()
        {
            var input = ProducerAcrossAlly();
            var alternate = CombatCommandTestData.Character(30, EntityKey.Unit_Akimbo, new CellCoord(2, 3), Owner.Player);
            input = TraitCombatFixtures.Characters(input, input.Characters.Append(alternate).ToArray());
            input = TraitCombatFixtures.Equip(input, EntityKey.Unit_Akimbo, new GroundCompactionTraitSpec(1, 1), new LeapTraitSpec());
            input = TraitTrailTestData.Environment(input,
                new EnvironmentDamageTests.DamageTile(10, new CellCoord(3, 2), true, 5, null));
            var first = MovementUndoTestData.Run(input);
            var otherRequest = MovementUndoTestData.Command(MovementUndoTestData.After(first), CombatCommandKind.Move,
                actor: alternate.EntityId, path: new MovementPath(new[] { new CellCoord(2, 3), new CellCoord(2, 2), new CellCoord(1, 2), new CellCoord(0, 2) }));
            var second = MovementUndoTestData.Run(otherRequest);
            var consumer = MovementUndoTestData.Run(MovementTestData.WithMovement(ConsumerRequest(second), 1), new EnvironmentDamageTests.DamageRule());
            Assert.That(consumer.Accepted, Is.True, consumer.Reason);
            Assert.That(consumer.FinalState.MovementUndo.TryGet(consumer.Input.ActorId, out _), Is.False);
            foreach (var order in new[] { new[] { first, second }, new[] { second, first } })
            {
                var undoOne = UndoFrom(consumer, order[0]);
                Assert.That(undoOne.Accepted, Is.True, undoOne.Reason);
                Assert.That(undoOne.FinalState.MovementUndo.TryGet(order[1].Input.ActorId, out _), Is.True);
                Assert.That(UndoFrom(undoOne, order[1]).Accepted, Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CommittedDeparture_UsesRampageAndSlowAsTheyWereAtDeparture(bool slowedAtDeparture)
        {
            var input = MovementTestData.SafeRoute(new CellCoord(1, 1), new CellCoord(1, 2), new CellCoord(1, 3));
            var producer = CombatCommandTestData.Character(20, EntityKey.Unit_Demon, new CellCoord(1, 1), Owner.Player);
            input = TraitCombatFixtures.Characters(input, input.Characters.Select(c => c.EntityId == input.ActorId
                ? CombatMovementCalculator.MoveTo(c, new CellCoord(1, 2)) : c).Append(producer).ToArray());
            input = TraitCombatFixtures.Equip(input, EntityKey.Unit_Demon, new GroundCompactionTraitSpec(1, 1), new LeapTraitSpec());
            input = RampageTraitTests.Equip(MovementTestData.WithMovement(input, 1), hp: 39);
            if (slowedAtDeparture)
                input = PeriodicStatusTurnTests.WithStatus(input, 1, new StatusEffectSet(new AppliedStatus[]
                    { new MovementRangeDecreaseStatus(PeriodicStatusTurnTests.Origin(), 2) }));
            var first = MovementUndoTestData.Run(MovementUndoTestData.Command(input, CombatCommandKind.Move,
                actor: producer.EntityId, path: input.Path));
            var second = MovementUndoTestData.Run(MovementUndoTestData.Command(MovementUndoTestData.After(first),
                CombatCommandKind.Move, actor: input.ActorId,
                path: new MovementPath(new[] { new CellCoord(1, 2), new CellCoord(2, 2), new CellCoord(3, 2) })));
            var current = MovementUndoTestData.After(second);
            var changed = current.Characters.Select(c => c.EntityId != input.ActorId ? c :
                slowedAtDeparture ? c.WithStatusEffects(StatusEffectSet.Empty) :
                RampageApplication.Reconcile(c.WithHealth(new HealthStateSnapshot(100, 100)), 0)).ToArray();
            var evidence = CombatChangeEvidenceReader.ReadCharacterChanges(current.Characters, changed);
            current = CombatCommandTestData.With(current, characters: changed,
                state: current.State.With(movementUndo: current.State.MovementUndo.WithoutAffected(evidence)));
            Assert.That(current.State.MovementUndo.TryGet(input.ActorId, out _), Is.False);
            var undo = MovementUndoTestData.Run(MovementUndoTestData.Command(current, CombatCommandKind.UndoMove,
                first.Input.Number, producer.EntityId));
            Assert.That(undo.Accepted, Is.EqualTo(!slowedAtDeparture), undo.Reason);
        }

        [Test]
        public void GroupReturn_TemporarilyIsolatedSoloUnitKeepsItsShieldHistoryAndIndependentToken()
        {
            var input = ProducerAcrossAlly(new GroundCompactionTraitSpec(2, 1));
            var solo = input.Characters.Single(c => c.CharacterKey == EntityKey.Unit_MainCharacter);
            var originalNeighbor = CombatCommandTestData.Character(30, EntityKey.Unit_Demon, new CellCoord(5, 0), Owner.Player);
            input = TraitCombatFixtures.Characters(input, input.Characters.Select(c => c.EntityId == solo.EntityId
                ? CombatMovementCalculator.MoveTo(c, new CellCoord(4, 0)) : c).Append(originalNeighbor).ToArray());
            input = TraitCombatFixtures.Equip(input, EntityKey.Unit_MainCharacter, new SoloActionTraitSpec(5, 1, 0, 2));
            var producer = MovementUndoTestData.Run(input);
            var request = MovementUndoTestData.Command(MovementUndoTestData.After(producer), CombatCommandKind.Move,
                actor: new EntityId(20), path: new MovementPath(new[] { new CellCoord(1, 2), new CellCoord(2, 2),
                    new CellCoord(3, 2), new CellCoord(3, 1) }));
            var consumer = MovementUndoTestData.Run(MovementTestData.WithMovement(request, 1));
            var independent = MovementUndoTestData.Run(MovementUndoTestData.Command(MovementUndoTestData.After(consumer),
                CombatCommandKind.Move, actor: solo.EntityId,
                path: new MovementPath(new[] { new CellCoord(4, 0), new CellCoord(3, 0), new CellCoord(2, 0) })));
            var before = MovementUndoTestData.After(independent).Characters.Single(c => c.EntityId == solo.EntityId);
            Assert.That(before.TraitEffects.Shields, Is.Empty);
            Assert.That(independent.FinalState.MovementUndo.TryGet(solo.EntityId, out var originalToken), Is.True);
            // (3,1)의 소비자와 (1,1)로 돌아올 생산자 사이에서만 (2,0)의 유닛이 잠시 고립된다.
            var undo = UndoFrom(independent, producer);
            Assert.That(undo.Accepted, Is.True, undo.Reason);
            Assert.That(undo.UndoMovement.Moves.Count, Is.EqualTo(2));
            var after = MovementUndoTestData.After(undo).Characters.Single(c => c.EntityId == solo.EntityId);
            Assert.That(after.TraitEffects.Shields, Is.Empty);
            Assert.That(after.SameValues(before), Is.True);
            Assert.That(undo.FinalState.MovementUndo.TryGet(solo.EntityId, out var survivingToken), Is.True);
            Assert.That(survivingToken.SameValues(originalToken), Is.True);
        }

        [TestCase(true, MovementUndoFailureReason.StaleBattle)]
        [TestCase(false, MovementUndoFailureReason.StaleTurn)]
        public void StaleRequestIdentityTakesPrecedenceOverCommittedDependent(bool staleBattle, MovementUndoFailureReason expected)
        {
            var input = TraitTrailTestData.Environment(ProducerAcrossAlly(),
                new EnvironmentDamageTests.DamageTile(10, new CellCoord(3, 2), true, 5, null));
            var producer = MovementUndoTestData.Run(input);
            var consumer = MovementUndoTestData.Run(MovementTestData.WithMovement(ConsumerRequest(producer), 1),
                new EnvironmentDamageTests.DamageRule());
            var current = MovementUndoTestData.After(consumer);
            var request = MovementUndoTestData.Command(current, CombatCommandKind.UndoMove, producer.Input.Number, input.ActorId,
                expectedBattle: current.BattleInstanceId + (staleBattle ? 1 : 0),
                expectedTurn: current.State.Turn.ControllerTurnSequence + (staleBattle ? 0 : 1));
            Assert.That(MovementUndoCalculator.Evaluate(request).Failure, Is.EqualTo(expected));
            Assert.That(MovementUndoTestData.Run(request).Reason, Is.EqualTo(expected.ToString()));
        }

        private static CombatCommandTransition UndoFrom(CombatCommandTransition current, CombatCommandTransition move) =>
            MovementUndoTestData.Run(MovementUndoTestData.Command(MovementUndoTestData.After(current), CombatCommandKind.UndoMove,
                move.Input.Number, move.Input.ActorId));

        private static CombatCommandInput ConsumerRequest(CombatCommandTransition previous, int distance = 2) =>
            MovementUndoTestData.Command(MovementUndoTestData.After(previous), CombatCommandKind.Move, actor: new EntityId(20),
                path: new MovementPath(Enumerable.Range(1, distance + 1).Select(x => new CellCoord(x, 2)).ToArray()));

        [Test]
        public void DustDamage_CommitsActualRecipientSources_EvenWithFullShield()
        {
            var input = ProducerAcrossAlly(new DustScreenTraitSpec(1, 20, 1));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId.Value == 20
                ? WeaknessExposureDamageTests.Shield(c, 1000) : c).Append(
                CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(3, 2), Owner.Enemy)).ToArray());
            var move = MovementUndoTestData.Run(input);
            var current = MovementUndoTestData.After(move);
            var enemy = current.Characters.Single(c => c.EntityId.Value == 2);
            var attacked = CombatAttackCalculator.Reaction(current, Array.Empty<IMovementTileRule>(), enemy, AttackAim.ForCell(new CellCoord(1, 2)));
            Assert.That(attacked, Is.Not.Null);
            var committed = MovementUndoPolicy.Reconcile(attacked);
            Assert.That(committed.MovementEffectUses.Any(u => u.Kind == MovementEffectUseKind.DustDefense), Is.True);
            Assert.That(committed.FinalState.MovementUndo.TryGet(input.ActorId, out _), Is.False);
            Assert.That(TraitCombatFixtures.Final(committed, 20).Health.CurrentHealth,
                Is.EqualTo(current.Characters.Single(c => c.EntityId.Value == 20).Health.CurrentHealth));
        }

        [Test]
        public void CapturedGain_NumericHitCommitsEvenWithFullShield()
        {
            var input = TraitCombatFixtures.Equip(MovementUndoTestData.WithEnemy(MovementUndoTestData.Route()), EntityKey.Unit_Akimbo, new AccelerationTraitSpec(1));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId.Value == 2
                ? WeaknessExposureDamageTests.Shield(c, 1000) : c).ToArray());
            var move = MovementUndoTestData.Run(input);
            var request = MovementUndoTestData.Command(MovementUndoTestData.After(move), CombatCommandKind.Attack, aim: AttackAim.ForCell(new CellCoord(2, 2)));
            var attack = MovementUndoTestData.Run(request);
            Assert.That(attack.Accepted, Is.True, attack.Reason);
            Assert.That(attack.MovementEffectUses.Any(u => u.Kind == MovementEffectUseKind.AccelerationDamage), Is.True);
            Assert.That(attack.FinalState.MovementUndo.Checkpoints, Is.Empty);
            Assert.That(TraitCombatFixtures.Final(attack, 2).Health.CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void DustAttackStart_CommitsRestrictedRangeSource_ButPreviewAndRejectionDoNot()
        {
            var input = ProducerAcrossAlly(new DustScreenTraitSpec(1, 20, 1));
            input = TraitCombatFixtures.Characters(input, input.Characters.Append(
                CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(3, 2), Owner.Enemy)).ToArray());
            var move = MovementUndoTestData.Run(input);
            var request = MovementUndoTestData.Command(MovementUndoTestData.After(move), CombatCommandKind.Attack,
                actor: new EntityId(20), aim: AttackAim.ForCell(new CellCoord(3, 2)));
            Assert.That(CombatCommandCalculator.Preview(request, Array.Empty<IMovementTileRule>()).CanAttack, Is.True);
            Assert.That(request.State.MovementUndo.Checkpoints, Has.Count.EqualTo(1));
            var rejected = MovementUndoTestData.Run(CombatAttackQueries.WithAim(request, AttackAim.ForCell(new CellCoord(99, 99))));
            Assert.That(rejected.Accepted, Is.False);
            Assert.That(rejected.FinalState.MovementUndo.Checkpoints, Has.Count.EqualTo(1));
            var attack = MovementUndoTestData.Run(request);
            Assert.That(attack.Accepted, Is.True, attack.Reason);
            Assert.That(attack.MovementEffectUses.Any(u => u.Kind == MovementEffectUseKind.DustAttackRange), Is.True);
            Assert.That(attack.FinalState.MovementUndo.Checkpoints, Is.Empty);
        }

        [Test]
        public void TiedDustMaxima_AllCommit_ButSuppressedTrailIsNotUsed()
        {
            var input = ProducerAcrossAlly(new DustScreenTraitSpec(1, 20, 1));
            input = TraitCombatFixtures.Characters(input, input.Characters.Select(c => c.EntityId.Value == 20
                ? WeaknessExposureDamageTests.Shield(c, 1000) : c).Append(
                CombatCommandTestData.Character(30, EntityKey.Unit_Akimbo, new CellCoord(1, 4), Owner.Player)).Append(
                CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(3, 2), Owner.Enemy)).ToArray());
            input = TraitCombatFixtures.Equip(input, EntityKey.Unit_Akimbo, new DustScreenTraitSpec(1, 20, 1), new LeapTraitSpec());
            input = TraitTrailTestData.Environment(input, TraitTrailTestData.Trail(10, new CellCoord(1, 2), TraitKey.DustScreen, percent: 5, source: 99));
            var first = MovementUndoTestData.Run(input);
            var second = MovementUndoTestData.Run(MovementUndoTestData.Command(MovementUndoTestData.After(first), CombatCommandKind.Move,
                actor: new EntityId(30), path: new MovementPath(new[] { new CellCoord(1, 4), new CellCoord(1, 3), new CellCoord(1, 2), new CellCoord(1, 1) })));
            Assert.That(second.FinalState.MovementUndo.Checkpoints, Has.Count.EqualTo(2));
            var current = MovementUndoTestData.After(second);
            var reaction = CombatAttackCalculator.Reaction(current, Array.Empty<IMovementTileRule>(),
                current.Characters.Single(c => c.EntityId.Value == 2), AttackAim.ForCell(new CellCoord(1, 2)));
            var result = MovementUndoPolicy.Reconcile(reaction);
            var uses = result.MovementEffectUses.Where(u => u.Kind == MovementEffectUseKind.DustDefense).ToArray();
            Assert.That(uses.Select(u => u.Source.Value.OwnerInstanceId), Is.EquivalentTo(new[] { 1, 30 }));
            Assert.That(uses.All(u => u.SourceId != 10), Is.True);
            Assert.That(result.FinalState.MovementUndo.Checkpoints, Is.Empty);
        }

        internal static CombatCommandInput ProducerAcrossAlly(params TraitSpec[] trails)
        {
            var input = MovementTestData.SafeRoute(new CellCoord(1, 1), new CellCoord(1, 2), new CellCoord(1, 3));
            input = TraitCombatFixtures.Characters(input, input.Characters.Append(
                CombatCommandTestData.Character(20, EntityKey.Unit_Demon, new CellCoord(1, 2), Owner.Player)).ToArray());
            return TraitCombatFixtures.Equip(input, EntityKey.Unit_Akimbo,
                (trails.Length == 0 ? new TraitSpec[] { new GroundCompactionTraitSpec(1, 1) } : trails).Append(new LeapTraitSpec()).ToArray());
        }
    }
}
