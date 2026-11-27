using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Tests.Core
{
    public sealed class Stage1DebrisTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void StompUsesOnlyFreeOrdinaryCells(int available)
        {
            var input = CombatCommandTestData.Input(empty: true);
            var free = new[] { new CellCoord(2, 2), new CellCoord(4, 2) }.Take(available).ToArray();
            var terrain = (from x in Enumerable.Range(0, 8) from y in Enumerable.Range(0, 8)
                           let cell = new CellCoord(x, y) where !free.Contains(cell)
                           select new StaticTerrainFact(1 + y * 8 + x, cell, StaticTerrainKind.Cliff, true,
                               new[] { Owner.Player, Owner.Enemy })).ToArray();
            var state = input.State.With(environment: new MovementEnvironmentFacts(terrain),
                environmentProgress: new EnvironmentProgressFacts(1, 65, 1));
            input = CombatCommandTestData.With(input, state: state);
            var area = terrain.Select(t => t.Cell).Concat(free).ToArray();
            Assert.That(Stage1Debris.Select(input, area, Array.Empty<CellCoord>()), Is.EquivalentTo(free));
        }

        [Test]
        public void OnlyPlayersCanTargetDebrisIncludingSplash()
        {
            var row = CreateDebris(new EntityId(44), new CellCoord(3, 3));
            var policy = new AttackTargetingPolicy(true, true, true, false);
            var player = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, CellCoord.Zero, Owner.Player);
            var enemy = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, CellCoord.Up, Owner.Enemy);
            Assert.That(AttackTargetEligibility.CanTargetStructure(player, row, false, policy), Is.True);
            Assert.That(AttackTargetEligibility.CanTargetStructure(enemy, row, false, policy), Is.False);
        }

        [Test]
        public void StompPublishesOnlyItsAllocatedRowsAndPreservesUnrelatedStructures()
        {
            var result = Stomp();
            var stomp = result.Events.OfType<CombatStage1StompEvent>().Single();
            Assert.That(stomp.Created.Select(s => s.EntityId.Value), Is.EqualTo(new[] { 100, 101 }));
            Assert.That(stomp.Created.All(s => s.Health.CurrentHealth == 1 && s.Owner == Owner.Neutral), Is.True);
            Assert.That(result.FinalState.Allocation.NextEntityId, Is.EqualTo(102));
            Assert.That(result.FinalState.Stage1Pattern.Phase, Is.EqualTo(Stage1RoarPhase.AwaitingWarning));
            Stage1DebrisPublication.Validate(result, Array.Empty<CellCoord>());
            CombatHealthEvidenceValidator.Validate(result);
            Assert.Throws<InvalidOperationException>(() => Stage1DebrisPublication.Validate(result,
                new[] { stomp.Created[0].Anchor }));
            Assert.Throws<InvalidOperationException>(() => Stage1DebrisPublication.Validate(result.WithFinalState(
                result.FinalState.With(structures: Array.Empty<StructureCombatFacts>())), Array.Empty<CellCoord>()));
        }

        internal static CombatCommandTransition Stomp()
        {
            var original = CombatCommandTestData.Input();
            var state = new CombatCommandState(8, 8, CombatFlowPhase.Automatic, original.State.Structures,
                new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.Enemy, 2),
                objective: BattleObjective.DesignatedBoss(new EntityId(2)), allocation: new CombatAllocationFacts(100, 1),
                stage1Pattern: Stage1PatternState.Empty.ObserveCrossings(1));
            return Stage1Debris.Stomp(CombatCommandTestData.With(original, state: state));
        }

        [Test]
        public void OrdinaryEnemySplashOverDebrisKeepsItsOneHp()
        {
            var target = new CellCoord(1, 3);
            var row = CreateDebris(new EntityId(44), target + CellCoord.Right);
            var source = CombatCommandTestData.Input(aim: AttackAim.ForCell(target));
            var profiles = source.Profiles.Select(p => p.Definition.Key == EntityKey.Unit_Demon
                ? new CombatAttackProfile(p.Definition, source.Profiles[0].Method) : p).ToArray();
            var input = CombatCommandTestData.With(source, profiles: profiles, state: source.State.With(structures: new[] { row }));
            input = CombatCommandTestData.NextEnemyTurn(input.WithActor(new EntityId(2)));
            var result = CombatCommandCalculator.CalculateEnemyAction(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.Attack.Value.AffectedCells.ToArray(), Does.Contain(row.Anchor));
            Assert.That(result.Attack.Value.Hits.ToArray().Any(hit => hit.TargetId == row.EntityId), Is.False);
            Assert.That(result.FinalState.Structures.Single(s => s.EntityId == row.EntityId).Health.CurrentHealth, Is.EqualTo(1));
            Stage1DebrisPublication.Validate(result, Array.Empty<CellCoord>());
        }

        [Test]
        public void NormalPlayerHitRemovesDebrisAndItsOccupancy()
        {
            var result = PlayerBreaksDebris();
            Assert.That(result.Accepted, Is.True, result.Reason);
            CombatHealthEvidenceValidator.Validate(result);
            Stage1DebrisPublication.Validate(result, Array.Empty<CellCoord>());
            var removed = result.Events.OfType<CombatStage1DebrisRemovedEvent>().Single();
            Assert.That(removed.Removed.Single().EntityId.Value, Is.EqualTo(44));
            Assert.That(result.FinalState.Structures.Any(s => s.EntityId.Value == 44), Is.False);
        }

        internal static CombatCommandTransition PlayerBreaksDebris()
        {
            var cell = new CellCoord(3, 3);
            var row = CreateDebris(new EntityId(44), cell);
            var source = CombatCommandTestData.Input(aim: AttackAim.ForCell(cell), empty: true);
            var input = CombatCommandTestData.With(source, state: source.State.With(structures: new[] { row }));
            return CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
        }

        internal static StructureCombatFacts CreateDebris(EntityId id, CellCoord cell) => Stage1Debris.Create(id, cell);
    }
}
