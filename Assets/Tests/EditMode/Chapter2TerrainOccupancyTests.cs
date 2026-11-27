using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.Core
{
    public sealed class Chapter2TerrainOccupancyTests
    {
        private static readonly IMovementTileRule[] Rules = Array.Empty<IMovementTileRule>();

        [TestCase(Owner.Player)]
        [TestCase(Owner.Enemy)]
        public void BoundaryUsesBothFactionsAndDeduplicatesTheWholeFootprint(Owner side)
        {
            var input = CombatCommandTestData.Input();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            actor = actor.WithPlacement(actor.Area, null, actor.Anchor, actor.Rotation, new[]
            {
                actor.Anchor.Value, new CellCoord(2, 3), new CellCoord(1, 4), new CellCoord(2, 4)
            });
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c)
                .OrderByDescending(c => c.EntityId).ToArray());
            input = WithTiles(input,
                Pit(20, new CellCoord(1, 4)), Pit(21, new CellCoord(5, 5)), Vent(40, new CellCoord(2, 3)),
                Vent(30, new CellCoord(2, 4)), Vent(50, new CellCoord(4, 3)));

            var candidates = End(input, side, out _);

            Assert.That(candidates, Is.EqualTo(new[] { (actor.EntityId, 30L), (new EntityId(2), 50L), (actor.EntityId, 20L) }));
        }

        [Test]
        public void QuicksandIsSkippedWhenFumaroleKillsTheUnit()
        {
            var input = CombatCommandTestData.Input();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var adjacent = actor.Anchor.Value + CellCoord.Right;
            actor = actor.WithPlacement(actor.Area, null, actor.Anchor, actor.Rotation,
                new[] { actor.Anchor.Value, adjacent });
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray());
            input = WithTiles(input, Vent(30, actor.Anchor.Value), Pit(20, adjacent), Pit(21, new CellCoord(5, 5)),
                Vent(50, new CellCoord(4, 3)));

            var candidates = End(input, Owner.Player, out var settled, resolve: (current, recipient, terrain) =>
            {
                if (recipient != actor.EntityId || terrain.Kind != StaticTerrainKind.Fumarole) return null;
                var characters = current.Characters.ToDictionary(c => c.EntityId);
                var target = characters[recipient];
                characters[recipient] = CombatCommandCalculator.Hurt(target, target.Health.CurrentHealth);
                return CombatTurnCalculator.Changed(current, characters, current.State);
            });

            Assert.That(CombatCommandComposition.Project(settled).Characters.Single(c => c.EntityId == actor.EntityId).Health.IsDead, Is.True);
            Assert.That(candidates, Is.EqualTo(new[] { (actor.EntityId, 30L), (new EntityId(2), 50L) }));
        }

        [Test]
        public void FumaroleIsSkippedWhenAnEarlierVentPushesTheUnitOff()
        {
            // 앞 분기공의 결과(예: 사망 폭발 넉백)로 밀려난 유닛은 서 있지 않은 분기공을 내지 않는다(현재 접촉 재확인, 모래지옥과 같은 기준).
            var input = CombatCommandTestData.Input();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var pushed = new EntityId(2);
            var away = new CellCoord(6, 3);
            input = WithTiles(input, Vent(30, actor.Anchor.Value), Vent(50, new CellCoord(4, 3)));

            var candidates = End(input, Owner.Player, out var settled, resolve: (current, recipient, terrain) =>
            {
                if (recipient != actor.EntityId) return null;
                var characters = current.Characters.ToDictionary(c => c.EntityId);
                var unit = characters[pushed];
                characters[pushed] = unit.WithPlacement(unit.Area, unit.ReserveSlotIndex, away, unit.Rotation, new[] { away });
                return CombatTurnCalculator.Changed(current, characters, current.State);
            });

            Assert.That(candidates, Is.EqualTo(new[] { (actor.EntityId, 30L) }));
            Assert.That(CombatCommandComposition.Project(settled).Characters.Single(c => c.EntityId == pushed).Anchor, Is.EqualTo(away));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScheduledEruptionUsesTheActualLandingInsteadOfTheDepartureCell(bool terrainAtLanding)
        {
            var start = new CellCoord(3, 3);
            var landing = new CellCoord(5, 3);
            var input = LavaEruptionGimmickTests.RestrictTo(LavaEruptionGimmickTests.Warned(start, start),
                LavaEruptionGimmickTests.Cross(start).Concat(new[] { landing, new CellCoord(7, 7) }).ToArray());
            input = WithTiles(input, Vent(91, terrainAtLanding ? landing : start));

            var candidates = End(input, Owner.Player, out var settled, count: 3);

            Assert.That(LavaEruptionGimmickTests.Actor(settled).Anchor, Is.EqualTo(landing));
            Assert.That(candidates.Select(c => c.SourceId), Is.EqualTo(terrainAtLanding ? new[] { 91L } : Array.Empty<long>()));
        }

        [Test]
        public void TraversalWithoutFinalOccupancyDoesNotActivateTerrain()
        {
            var end = new CellCoord(2, 0);
            var input = WithTiles(MovementTestData.SafeRoute(CellCoord.Zero, CellCoord.Right, end),
                Vent(71, CellCoord.Right));
            var moved = CombatCommandCalculator.Calculate(input, Rules);
            Assert.That(moved.Accepted, Is.True, moved.Reason);
            Assert.That(MovementTestData.Actor(moved).Anchor, Is.EqualTo(end));

            Assert.That(End(CombatCommandComposition.Project(moved), Owner.Player, out _), Is.Empty);
        }

        private static List<(EntityId Recipient, long SourceId)> End(CombatCommandInput input, Owner side,
            out CombatCommandTransition settled, long count = 1,
            Func<CombatCommandInput, EntityId, StaticTerrainFact, CombatCommandTransition> resolve = null)
        {
            var turn = new CombatTurnFacts(StagePhase.Combat,
                controllerPhase: side == Owner.Player ? CombatControllerPhase.StartingEnemy : CombatControllerPhase.StartingPlayer,
                controllerTurnSequence: count, completedPlayerTurnCount: (count + 1) / 2, completedControllerTurnCount: count);
            var ended = CombatTurnCalculator.Changed(input, input.Characters.ToDictionary(c => c.EntityId),
                input.State.With(turn: turn, phase: CombatFlowPhase.Automatic));
            var candidates = new List<(EntityId, long)>();
            settled = CombatTurnCalculator.ResolveEndBoundary(ended, side, StageGimmickComposition.WithMovementRules(Rules),
                Rules, (current, recipient, terrain) =>
                {
                    candidates.Add((recipient, terrain.Id));
                    return resolve?.Invoke(current, recipient, terrain);
                });
            Assert.That(settled.Accepted, Is.True, settled.Reason);
            return candidates;
        }

        private static CombatCommandInput WithTiles(CombatCommandInput input, params StaticTerrainFact[] added)
        {
            var environment = new MovementEnvironmentFacts(input.State.Environment.Tiles.Concat(added).ToArray());
            var progress = EnvironmentProgressFacts.Initial(environment, input.State.EnvironmentProgress.RandomState);
            var bindings = new EnvironmentSemanticBindings(input.EnvironmentBindings.TerrainSourceIds.Concat(added.Select(t => t.Id)).ToArray(),
                input.EnvironmentBindings.ObjectSourceIds, input.EnvironmentBindings.ObstacleEntityIds);
            return input.WithWorld(input.State.With(environment: environment, environmentProgress: progress),
                input.Characters, input.Main, input.SoulCounts, input.Souls, bindings);
        }

        private static StaticTerrainFact Vent(long id, CellCoord cell) =>
            new(id, cell, StaticTerrainKind.Fumarole, true, Array.Empty<Owner>(),
                endOccupancy: TurnEndTerrainDefinition.ForFumarole(new FumaroleRoll[] { new(10, 15), new(20, 30), new(30, 45) }));

        private static StaticTerrainFact Pit(long id, CellCoord cell) =>
            new(id, cell, StaticTerrainKind.Quicksand, true, Array.Empty<Owner>());
    }
}
