using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class TurnEndTerrainForecastTests
    {
        private static readonly Owner[] Visible = { Owner.Enemy, Owner.Player };
        private static readonly CellCoord ActorCell = new(4, 3);
        private static readonly CellCoord EmptyExit = new(1, 1);

        [TestCase(false)]
        [TestCase(true)]
        public void FumaroleDeathExplosionPreventsAConfirmedQuicksandExit(bool attachedBomb)
        {
            var vent = ActorCell + CellCoord.Up;
            var board = Board(ClosedBoard(ActorCell, EmptyExit).Select(t => t.Cell == vent
                ? Vent(t.Id, vent, 100, 100, 100) : t).ToArray());
            var bomber = CombatCommandTestData.With(CombatCommandTestData.Character(3, EntityKey.Unit_Gravekeeper, vent,
                Owner.Enemy, 20), traits: new TraitStatusSnapshot[] { new SelfDestructTraitStatusSnapshot(1) });
            var profile = new CombatAttackProfile(CombatCommandTestData.Spec(bomber.CharacterKey, 20, CategoryKey.Main,
                new SelfDestructTraitSpec(1)), board.Profiles.First(p => p.Definition.Key == EntityKey.Unit_Demon).Method);
            board = CombatCommandTestData.With(board, characters: board.Characters.Select(c =>
                CombatCommandTestData.With(c, hp: c.EntityId.Value == 2 ? 5 : c.Health.CurrentHealth,
                    actionUse: UnitActionUse.Attacked)).ToArray(),
                profiles: board.Profiles.Append(profile).ToArray());
            var baseline = StageHazardForecast.ReadSet.Capture(board);
            if (attachedBomb)
            {
                CombatCommandInput Attach(EntityId target)
                {
                    var bomb = new ThornBombSnapshot(1, new EntityId(1), Owner.Player, target, CellCoord.Zero, 20, 100, 9);
                    return CombatCommandTestData.With(board, state: board.State.With(thornBombs: new ThornBombStateSet(2, new[] { bomb })));
                }
                Assert.That(baseline.Matches(StageHazardForecast.ReadSet.Capture(Attach(new EntityId(4)))), Is.True);
                board = Attach(bomber.EntityId);
            }
            else board = CombatCommandTestData.With(board, characters: board.Characters.Select(c =>
                c.EntityId == bomber.EntityId ? bomber.With(actionUse: UnitActionUse.Attacked) : c).ToArray());

            var actual = End(board);
            Assert.That(TraitCombatFixtures.Final(actual, 2).Health.IsDead, Is.True);
            Assert.That(actual.Events.OfType<CombatQuicksandEvent>(), Is.Empty);
            var forecast = Evaluate(board).FirstPlacement;
            Assert.That(forecast.Placements.Any(p => p.Actor != null), Is.False);
            Assert.That(forecast.VisibleLanding, Is.Null);
            Assert.That(baseline.Matches(StageHazardForecast.ReadSet.Capture(board)), Is.False);
        }

        [Test]
        public void EarlierDrawGivesTheExchangeAndLaterExitsDifferentWeights()
        {
            var earlier = new CellCoord(1, 3);
            var other = new CellCoord(0, 6);
            var board = PitBoard(Board(), ActorCell, earlier, EmptyExit, other);
            board = CombatCommandTestData.With(board, characters: board.Characters
                .Select(c => c.With(actionUse: UnitActionUse.Attacked)).ToArray());
            var result = Evaluate(board).FirstPlacement;
            Assert.That(result.Complete, Is.True);
            Assert.That(result.VisibleLanding, Is.Null);
            Assert.That(result.CanExchange && result.CanRelocate, Is.True);
            // 먼저 움직이는 1번이 행위자와 바꾸면 1/3, 나머지 두 경로에서는 각 1/6로 같은 칸에 닿는다.
            int Sixths(CellCoord cell) => result.Placements.Where(p => p.Actor.Anchor == cell)
                .Sum(p => (int)(6 * p.Numerator / p.Denominator));
            Assert.That((Sixths(earlier), Sixths(EmptyExit), Sixths(other), Sixths(ActorCell)), Is.EqualTo((4, 1, 1, 0)));
        }

        [Test]
        public void EarlierArrivalChangesBlastVictimMaxHealthBeforeTheActorsFirstPlacement()
        {
            var earlier = new CellCoord(1, 3);
            var adjacentExit = new CellCoord(2, 3);
            var board = PitBoard(Board(), earlier, adjacentExit, ActorCell);
            var modifier = new DestinationTileModifierFact(175, adjacentExit, true, Visible, 0, 50);
            var environment = new MovementEnvironmentFacts(board.State.Environment.Tiles.Append(modifier).ToArray());
            board = board.WithWorld(board.State.With(environment: environment,
                environmentProgress: EnvironmentProgressFacts.Initial(environment, 37)),
                board.Characters.Select(c => c.With(actionUse: UnitActionUse.Attacked)).ToArray(), board.Main,
                board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var actual = End(board);
            var victim = TraitCombatFixtures.Final(actual, 1);
            Assert.That(victim.Anchor, Is.EqualTo(adjacentExit));
            Assert.That(victim.Health.MaxHealth, Is.EqualTo(150));
            Assert.That(TraitCombatFixtures.Final(actual, 2).Anchor, Is.EqualTo(earlier));

            using var builder = new StageHazardForecast.Builder(board);
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            var forecast = EnemyHazardForecastTests.Finish(builder).Evaluate(actor, Array.Empty<CellCoord>(), ActorCell,
                captureOccupants: true).FirstPlacement;
            var outcome = forecast.Placements.Single(p => p.Actor.Anchor == earlier &&
                p.World.Characters.Single(c => c.EntityId == victim.EntityId).Anchor == adjacentExit);
            var predictedHealth = outcome.World.Characters.Single(c => c.EntityId == victim.EntityId).Health;
            Assert.That(predictedHealth.MaxHealth, Is.EqualTo(victim.Health.MaxHealth));
            Assert.That(predictedHealth.CurrentHealth, Is.EqualTo(victim.Health.CurrentHealth));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VentRollMultiplicityKeepsHpOrTerminalMassAtOneExit(bool lethal)
        {
            var secondCell = ActorCell + CellCoord.Down;
            var board = PitBoard(Board(), ActorCell, EmptyExit);
            var tiles = board.State.Environment.Tiles.OfType<StaticTerrainFact>().Select(t => t.Cell == secondCell
                ? Vent(t.Id, t.Cell, 10, lethal ? 100 : 20, lethal ? 100 : 20) : t).ToArray();
            board = OnTiles(board, tiles);
            board = CombatCommandTestData.With(board, characters: board.Characters.Select(c =>
                c.EntityId.Value == 2 ? c.WithPlacement(c.Area, null, ActorCell, c.Rotation, new[] { ActorCell, secondCell }) :
                c.With(actionUse: UnitActionUse.Attacked)).ToArray());
            var result = Evaluate(board).FirstPlacement;
            Assert.That(result.HasHiddenGeometry, Is.True);
            Assert.That(result.Complete, Is.False);
            Assert.That(result.Placements.Where(p => p.Actor != null).All(p => p.Actor.Anchor == EmptyExit), Is.True);
            int Thirds(int hp) => result.Placements.Where(p => (p.Actor?.Health.CurrentHealth ?? 0) == hp)
                .Sum(p => (int)(3 * p.Numerator / p.Denominator));
            Assert.That((Thirds(90), Thirds(lethal ? 0 : 80)), Is.EqualTo((1, 2)));
        }

        [Test]
        public void UnknownPriorArrivalLeavesOnlyWitnessedPlacements()
        {
            var earlier = new CellCoord(1, 3);
            var board = PitBoard(Board(), earlier, ActorCell, EmptyExit);
            var reads = StageHazardForecast.ReadSet.Capture(board);
            var hiddenSource = new MineSourceFact(175, EmptyExit, 1, 10, true, new[] { Owner.Player });
            var hiddenTiles = new MovementEnvironmentFacts(board.State.Environment.Tiles.Append(hiddenSource).ToArray());
            var hiddenBoard = board.WithWorld(board.State.With(environment: hiddenTiles, environmentProgress: EnvironmentProgressFacts.Initial(hiddenTiles)),
                board.Characters, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            Assert.That(reads.Matches(StageHazardForecast.ReadSet.Capture(hiddenBoard)), Is.True);
            var environment = new MovementEnvironmentFacts(board.State.Environment.Tiles.Append(
                new MineSourceFact(175, EmptyExit, 1, 10, true, Visible)).ToArray());
            var visibleBoard = board.WithWorld(board.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment)),
                board.Characters, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            Assert.That(reads.Matches(StageHazardForecast.ReadSet.Capture(visibleBoard)), Is.False);
            board = board.WithWorld(board.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment)),
                board.Characters.Select(c => c.With(actionUse: UnitActionUse.Attacked)).ToArray(), board.Main,
                board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var result = Evaluate(board).FirstPlacement;
            Assert.That(result.Complete, Is.False);
            Assert.That(result.Placements.Select(p => p.Actor.Anchor), Is.EqualTo(new CellCoord?[] { earlier }));
        }

        [Test]
        public void ExhaustedExitBudgetKeepsTheOriginalProbabilityMass()
        {
            var cells = (from x in Enumerable.Range(0, 8) from y in Enumerable.Range(0, 8)
                where x < 3 && new CellCoord(x, y) != new CellCoord(1, 3) select new CellCoord(x, y)).ToArray();
            var board = PitBoard(Board(), cells.Append(ActorCell).ToArray());
            board = CombatCommandTestData.With(board, characters: board.Characters.Select(c => c.With(actionUse: UnitActionUse.Attacked)).ToArray());
            var result = Evaluate(board).FirstPlacement;
            Assert.That(result.Complete, Is.False);
            Assert.That(result.Placements.Count, Is.EqualTo(16));
            Assert.That(result.Placements.All(p => p.Denominator == cells.Length && p.Numerator == 1), Is.True);
        }

        [TestCase(10, 20, 30, 10, 30)]
        [TestCase(41, 7, 19, 7, 41)]
        public void OneVisibleVentUsesTheSelectedDefinitionsRange(int first, int second, int third, int min, int max)
        {
            var input = Board(Vent(55, ActorCell, first, second, third));
            var risk = Evaluate(input);
            Assert.That((risk.KnownHpLoss, risk.PossibleHpLoss), Is.EqualTo((min, max)));
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.RandomOutcome), Is.True);
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.FuturePlayerChoice), Is.True);
        }

        [Test]
        public void EachActualTunedVentRollFallsWithinTheSameObservedRange()
        {
            var board = Board(Vent(55, ActorCell, 7, 41, 19));
            var losses = Enumerable.Range(0, 3).Select(seed =>
            {
                var input = board.WithWorld(board.State.With(environmentProgress: EnvironmentProgressFacts.Initial(
                    board.State.Environment, (uint)seed)), board.Characters, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
                var risk = Evaluate(input);
                var actual = End(input).Events.OfType<CombatFumaroleEvent>().Single().ActualHealthLoss;
                Assert.That(actual, Is.InRange(risk.KnownHpLoss, risk.PossibleHpLoss));
                return actual;
            }).ToArray();
            Assert.That(losses, Is.EquivalentTo(new[] { 7, 41, 19 }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ClosedVisibleTopologyReportsTheSameFirstLandingAsTheBoundary(bool exchange)
        {
            var destination = exchange ? new CellCoord(1, 3) : EmptyExit;
            var input = Board(ClosedBoard(ActorCell, destination));
            Assert.That(Evaluate(input).FirstPlacement.VisibleLanding, Is.Null);
            input = input.WithWorld(input.State, input.Characters.Select(c => CombatCommandTestData.With(c,
                actionUse: UnitActionUse.Attacked)).ToArray(), input.Main, input.SoulCounts, input.Souls, input.EnvironmentBindings);
            var risk = Evaluate(input);
            Assert.That((risk.FirstPlacement.CanRelocate, risk.FirstPlacement.CanExchange), Is.EqualTo((!exchange, exchange)));
            Assert.That(risk.FirstPlacement.VisibleLanding, Is.EqualTo(destination));
            var actual = End(input).Events.OfType<CombatQuicksandEvent>().Single();
            var move = actual.InitiatorMove.Final.EntityId.Value == 2 ? actual.InitiatorMove : actual.PartnerMove;
            Assert.That(risk.FirstPlacement.VisibleLanding, Is.EqualTo(move.Final.Anchor));
            Assert.That(input.Characters.Single(c => c.EntityId.Value == 2).Anchor, Is.EqualTo(ActorCell));
            Assert.That(input.State.EnvironmentProgress.RandomState, Is.EqualTo(37u));
        }

        [Test]
        public void AnUnseenAdditionalPitDoesNotChangeEitherObservedEligibilityOrCertainty()
        {
            var board = new[] { Pit(51, ActorCell), Pit(52, EmptyExit) };
            var before = Evaluate(Board(board));
            var after = Evaluate(Board(board.Append(Pit(53, new CellCoord(1, 3), new[] { Owner.Player })).ToArray()));
            foreach (var risk in new[] { before, after })
            {
                Assert.That(risk.FirstPlacement.CanRelocate, Is.True);
                Assert.That(risk.FirstPlacement.CanExchange, Is.False);
                Assert.That(risk.FirstPlacement.VisibleLanding, Is.Null);
                Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.UnknownPosition), Is.True);
            }
            Assert.That(after.Gaps, Is.EqualTo(before.Gaps));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EarlierForcedTransportConsumesTheLaterUnitsOnlyExit(bool earlierExchange)
        {
            var first = new CellCoord(0, 0);
            var second = new CellCoord(1, 0);
            var third = new CellCoord(3, 0);
            var fourth = new CellCoord(4, 0);
            var tiles = ClosedBoard(first, third).Select(t =>
                t.Cell == (earlierExchange ? second : fourth) ? Pit(t.Id, t.Cell) : t).ToArray();
            var board = Board(tiles);
            var units = board.Characters.Select(c =>
            {
                var unit = CombatCommandTestData.With(c, actionUse: UnitActionUse.Attacked);
                if (unit.EntityId.Value > 3) return unit;
                var anchor = unit.EntityId.Value == 1 ? first : unit.EntityId.Value == 2 ? second : third;
                var cells = unit.EntityId.Value == 3 ? new[] { anchor, earlierExchange ? fourth : new CellCoord(2, 0) }
                    : new[] { anchor };
                return unit.WithPlacement(unit.Area, null, anchor, Rotation4.R0, cells);
            }).ToArray();
            board = board.WithWorld(board.State, units, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var actor = units.Single(c => c.EntityId.Value == 3);
            using var builder = new StageHazardForecast.Builder(board);
            var forecast = EnemyHazardForecastTests.Finish(builder).Evaluate(actor, Array.Empty<CellCoord>(), third).FirstPlacement;
            var actual = End(board).Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(actual.InitiatorMove.Final.EntityId.Value, Is.EqualTo(1));
            Assert.That(actual.PartnerMove?.Final.EntityId.Value, Is.EqualTo(earlierExchange ? (int?)2 : null));
            Assert.That((forecast.CanRelocate, forecast.CanExchange), Is.EqualTo((false, false)));
            Assert.That(forecast.VisibleLanding, Is.Null);
            Assert.That(board.State.EnvironmentProgress.RandomState, Is.EqualTo(37u));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UnobservedCellUnderTheActorCanChangeTheEntryAndEnableAnOtherwiseIllegalExit(bool hasHiddenPit)
        {
            var anchor = new CellCoord(5, 0);
            var otherBodyCell = new CellCoord(6, 0);
            var exit = new CellCoord(7, 0);
            var tiles = ClosedBoard(anchor, exit).Where(t => t.Cell != otherBodyCell).ToList();
            if (hasHiddenPit) tiles.Add(Pit(1, otherBodyCell, new[] { Owner.Player }));
            var board = Board(tiles.ToArray());
            var units = board.Characters.Select(c =>
            {
                var unit = CombatCommandTestData.With(c, actionUse: UnitActionUse.Attacked);
                return unit.EntityId.Value == 2 ? unit.WithPlacement(unit.Area, null, anchor, Rotation4.R0,
                    new[] { anchor, otherBodyCell }) : unit;
            }).ToArray();
            board = board.WithWorld(board.State, units, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var forecast = Evaluate(board).FirstPlacement;
            Assert.That(forecast.HasHiddenGeometry, Is.True);
            Assert.That(forecast.PositionUncertain, Is.True);
            Assert.That(forecast.VisibleLanding, Is.Null);
            var actual = End(board).Events.OfType<CombatQuicksandEvent>().SingleOrDefault();
            Assert.That(actual?.InitiatorMove.Final.Anchor, Is.EqualTo(hasHiddenPit ? (CellCoord?)otherBodyCell : null));
        }

        [TestCase(100, 100, false)]
        [TestCase(10, 100, true)]
        public void VentSurvivalDeterminesWhetherThePitExitIsEmptyOrOccupied(int low, int high, bool mayExchange)
        {
            var partnerCell = new CellCoord(1, 3);
            var partnerVent = partnerCell - CellCoord.Up;
            var tiles = ClosedBoard(ActorCell, partnerCell).Select(t =>
                t.Cell == partnerVent ? Vent(t.Id, t.Cell, low, high, high) : t).ToArray();
            var board = Board(tiles);
            var units = board.Characters.Select(c =>
            {
                var unit = CombatCommandTestData.With(c, actionUse: UnitActionUse.Attacked);
                return unit.EntityId.Value == 1 ? unit.WithPlacement(unit.Area, null, partnerCell, Rotation4.R0,
                    new[] { partnerCell, partnerVent }) : unit;
            }).ToArray();
            board = board.WithWorld(board.State, units, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var risk = Evaluate(board).FirstPlacement;
            Assert.That((risk.CanRelocate, risk.CanExchange), Is.EqualTo((true, mayExchange)));
            var outcomes = Enumerable.Range(0, 3).Select(seed =>
            {
                var state = board.State.With(environmentProgress: EnvironmentProgressFacts.Initial(board.State.Environment, (uint)seed));
                var input = board.WithWorld(state, units, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
                return End(input).Events.OfType<CombatQuicksandEvent>().Single().PartnerMove != null;
            });
            Assert.That(outcomes.Distinct(), Is.EquivalentTo(mayExchange ? new[] { false, true } : new[] { false }));
        }

        [Test]
        public void MovingTheOffsetBodySelectsItsLowestSourceAndDoesNotLeaveItsOldBodyAtTheExit()
        {
            var entry = new CellCoord(3, 3);
            var board = Board(Pit(41, entry), Vent(48, new CellCoord(3, 2), 7, 7, 7), Pit(46, ActorCell),
                Vent(49, new CellCoord(3, 4), 80, 80, 80));
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            var offset = new[] { ActorCell + new CellCoord(0, -1), ActorCell, ActorCell + CellCoord.Up };
            actor = actor.WithPlacement(actor.Area, null, ActorCell, Rotation4.R90, offset);
            board = board.WithWorld(board.State, board.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c)
                .Where(c => c.EntityId.Value != 3).ToArray(), board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var risk = Evaluate(board, entry);
            Assert.That((risk.KnownHpLoss, risk.PossibleHpLoss), Is.EqualTo((7, 7)));
            Assert.That((risk.FirstPlacement.CanRelocate, risk.FirstPlacement.CanExchange), Is.EqualTo((true, false)));
            Assert.That(risk.FirstPlacement.VisibleLanding, Is.Null);
            Assert.That(actor.Anchor, Is.EqualTo(ActorCell));
        }

        [Test]
        public void LethalFumaroleEndsOccupancyBeforeQuicksand()
        {
            var board = Board(Pit(51, ActorCell), Pit(52, EmptyExit), Vent(53, ActorCell + CellCoord.Up, 100, 100, 100));
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            actor = actor.WithPlacement(actor.Area, null, ActorCell, Rotation4.R0, new[] { ActorCell, ActorCell + CellCoord.Up });
            board = board.WithWorld(board.State, board.Characters.Where(c => c.EntityId.Value != 3)
                .Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray(), board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var risk = Evaluate(board);
            Assert.That(risk.KnownHpLoss, Is.EqualTo(100));
            Assert.That(risk.FirstPlacement.AffectsPosition, Is.False);
        }

        [TestCase(20, 80)]
        [TestCase(100, 0)]
        public void VentAfterWarnedRockfallChargesRecoveredHealthOnce(int ventCost, int expectedHp)
        {
            var rock = new RockfallGimmickSpec(maximumHealthLossPercent: 20);
            var input = EnemyHazardForecastTests.WithFragileHolder(EnemyHazardForecastTests.Input(new[] { rock })
                .WithActor(new EntityId(2)));
            var warning = new RockfallGimmickState(new StageGimmickId(1), RockfallGimmickPhase.Warning, 5, new[] { ActorCell });
            input = CombatCommandTestData.With(input, state: input.State.With(gimmicks: input.State.Gimmicks.Replace(warning)));
            input = OnTiles(input, Vent(51, ActorCell, ventCost, ventCost, ventCost));
            var risk = Evaluate(input);
            var live = TraitCombatFixtures.Final(End(input), 2);
            Assert.That(live.Health.CurrentHealth, Is.EqualTo(expectedHp));
            Assert.That(risk.Survivor?.Health.CurrentHealth ?? 0, Is.EqualTo(expectedHp));
            Assert.That((risk.KnownHpLoss, risk.PossibleHpLoss), Is.EqualTo((5, 5)));
            Assert.That(risk.SurvivesLethalLoss, Is.EqualTo(!live.Health.IsDead));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VentReconstructionDoesNotProtectAgainstALaterScheduledInstantKill(bool railway)
        {
            var input = EnemyHazardForecastTests.Input(railway ? new StageGimmickSpec[] { new RailwayGimmickSpec(6, 2) } :
                Array.Empty<StageGimmickSpec>(), rails: new[] { ActorCell });
            var board = OnTiles(input, Vent(51, ActorCell, 10, 20, 30));
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            actor = CombatCommandTestData.With(actor, hp: 10, traits: new TraitStatusSnapshot[] { new ReconstructionTraitStatusSnapshot(1, false) });
            board = board.WithWorld(board.State, board.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray(),
                board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var risk = Evaluate(board);
            Assert.That(risk.KnownHpLoss, Is.EqualTo(10));
            Assert.That(risk.SurvivesLethalLoss, Is.EqualTo(!railway));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingStaticSourceUnderAnotherFootprintCellKeepsVentLossConditional(bool worldUnresolved)
        {
            var board = Board(Vent(45, ActorCell, 10, 20, 30));
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            actor = actor.WithPlacement(actor.Area, null, ActorCell, Rotation4.R0, new[] { ActorCell, ActorCell + CellCoord.Up });
            board = board.WithWorld(board.State, board.Characters.Where(c => c.EntityId.Value != 3)
                .Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray(), board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            using var builder = new StageHazardForecast.Builder(board);
            var risk = EnemyHazardForecastTests.Finish(builder).Evaluate(actor, Array.Empty<CellCoord>(), ActorCell,
                worldUnresolved: worldUnresolved);
            Assert.That((risk.KnownHpLoss, risk.PossibleHpLoss), Is.EqualTo((0, 100)));
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.HiddenEnvironment), Is.True);
        }

        private static StaticTerrainFact[] ClosedBoard(CellCoord first, CellCoord second) =>
            (from x in Enumerable.Range(0, 8)
             from y in Enumerable.Range(0, 8)
             let cell = new CellCoord(x, y)
             let id = 51 + x + 8 * y
             select cell == first || cell == second ? Pit(id, cell) :
                 new StaticTerrainFact(id, cell, StaticTerrainKind.HighGround, true, Visible)).ToArray();

        [Test]
        public void PublicMultipleExitsKeepTheChoiceRandomWithoutRevealingAnyHiddenSource()
        {
            var tiles = ClosedBoard(ActorCell, new CellCoord(1, 3)).Select(t =>
                t.Cell == EmptyExit ? Pit(t.Id, t.Cell) : t).ToArray();
            var risk = Evaluate(Board(tiles));
            Assert.That((risk.FirstPlacement.CanRelocate, risk.FirstPlacement.CanExchange), Is.EqualTo((true, true)));
            Assert.That(risk.FirstPlacement.VisibleLanding, Is.Null);
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.RandomOutcome), Is.True);
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.HiddenEnvironment), Is.False);
        }

        // 다른 유닛의 행동 뒤 배치를 몰라도(추정 행동) 행위자 자신은 종점에 선다. 종점 밖의 분기공은 행위자 손실이 아니다
        // (적 AI 행동 배치 불확실 설계 AU2, 옛 시험 UnresolvedActionConsidersOnePossibleVent…는 반대로 다른 분기공의 최악값을 기대했다).
        [TestCase(false, 0, 0)]
        [TestCase(true, 10, 30)]
        public void UnresolvedWorldKeepsTheActorOnItsOwnVent(bool onVent, int known, int possible)
        {
            var board = Board(Vent(41, ActorCell, 10, 20, 30), Vent(42, EmptyExit, 17, 29, 43));
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            using var builder = new StageHazardForecast.Builder(board);
            var risk = EnemyHazardForecastTests.Finish(builder).Evaluate(actor, Array.Empty<CellCoord>(),
                onVent ? ActorCell : new CellCoord(6, 6), worldUnresolved: true);
            Assert.That((risk.KnownHpLoss, risk.PossibleHpLoss), Is.EqualTo((known, possible)));
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.UnknownPosition), Is.False);
        }

        // 모래지옥 밖에 선 행위자는 추정 행동 뒤에도 모래지옥에 서지 않는다. 다음 기회 공격 추정도 제자리와 같다(설계 AU2·AU4).
        [Test]
        public void UnresolvedWorldDoesNotPutAnOffPitActorOnAPit()
        {
            var board = PitBoard(Board(), EmptyExit, new CellCoord(0, 6));
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            using var builder = new StageHazardForecast.Builder(board);
            var forecast = EnemyHazardForecastTests.Finish(builder);
            var unresolved = forecast.Evaluate(actor, Array.Empty<CellCoord>(), ActorCell, worldUnresolved: true);
            var hold = forecast.Evaluate(actor, Array.Empty<CellCoord>(), ActorCell);
            Assert.That(unresolved.FirstPlacement.AffectsPosition, Is.False);
            Assert.That(unresolved.Gaps.HasFlag(CombatAssessmentGap.UnknownPosition), Is.False);
            Assert.That(unresolved.AllowsNextStrikeEstimate, Is.EqualTo(hold.AllowsNextStrikeEstimate));
        }

        // 승패 대상(메인)은 다른 유닛 배치를 모르면 지금처럼 아무 분기공에나 밀려났을 수 있다(설계 AU3).
        // 메인(1번)의 분기공 정산이 행위자(2번)보다 먼저라, 약한 메인이 먼저 쓰러져 전투가 끝나는 분기가 행위자 손실 0을 만든다.
        [TestCase(false, true, 10)]
        [TestCase(true, true, 0)]
        [TestCase(true, false, 10)]
        public void UnresolvedWorldStillLetsTheMainEndTheBattleOnAnyVent(bool worldUnresolved, bool fragileMain, int known)
        {
            var board = Board(Vent(41, ActorCell, 10, 20, 30), Vent(42, EmptyExit, 10, 20, 30));
            var main = CombatCommandTestData.With(CombatCommandTestData.Character(1, EntityKey.Unit_MainCharacter, new CellCoord(6, 6),
                Owner.Player, main: true), hp: fragileMain ? 5 : 100);
            board = board.WithWorld(board.State, board.Characters
                .Where(c => c.EntityId.Value != 1 && c.OwnershipRole != CharacterOwnershipRole.Main).Prepend(main).ToArray(),
                board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var actor = board.Characters.Single(c => c.EntityId.Value == 2);
            using var builder = new StageHazardForecast.Builder(board);
            var risk = EnemyHazardForecastTests.Finish(builder).Evaluate(actor, Array.Empty<CellCoord>(), ActorCell,
                worldUnresolved: worldUnresolved);
            Assert.That(risk.KnownHpLoss, Is.EqualTo(known));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScheduledBossImpactPrecedesTheTerrainOccupancySnapshot(bool roar)
        {
            var board = Board(Vent(41, EmptyExit, 10, 20, 30));
            var boss = new EntityId(4);
            var turn = board.State.Turn;
            var pattern = roar ? Stage1PatternState.Empty.ObserveCrossings(1).AfterStomp(
                new Stage1RoarReservation(boss, turn.ControllerTurnSequence, Stage1RoarDirection.Straight, new[] { ActorCell })).Advertise() : null;
            var wave = roar ? null : new SoundWaveReservation(boss, turn.ControllerTurnSequence, new[] { ActorCell.X });
            var state = new CombatCommandState(8, 8, board.State.Phase, board.State.Structures, turn, board.State.Environment,
                board.State.EnvironmentProgress, objective: BattleObjective.DesignatedBoss(boss), soundWave: wave, stage1Pattern: pattern);
            var input = board.WithWorld(state, board.Characters, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            var settled = board.WithWorld(state.With(soundWave: SoundWaveReservation.Empty, stage1Pattern: Stage1PatternState.Empty),
                board.Characters, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            Assert.That(StageHazardForecast.ReadSet.Capture(input).Matches(StageHazardForecast.ReadSet.Capture(settled)), Is.False);
            var risk = Evaluate(input);
            Assert.That((risk.KnownHpLoss, risk.PossibleHpLoss), Is.EqualTo((0, 30)));
            Assert.That(risk.Gaps.HasFlag(CombatAssessmentGap.UnknownPosition), Is.True);
        }

        [Test]
        public void ObservedStructureRulesOutAnUnseenExitUnderItsBody()
        {
            var blocked = new CellCoord(6, 6);
            var tiles = ClosedBoard(ActorCell, EmptyExit).Where(t => t.Cell != blocked).ToArray();
            var board = Board(tiles);
            var state = board.State.With(structures: new[] { CellEnvironmentTestData.Structure(21, 10, blocked) });
            var units = board.Characters.Select(c => CombatCommandTestData.With(c, actionUse: UnitActionUse.Attacked)).ToArray();
            var input = board.WithWorld(state, units, board.Main, board.SoulCounts, board.Souls, board.EnvironmentBindings);
            Assert.That(Evaluate(input).FirstPlacement.VisibleLanding, Is.EqualTo(EmptyExit));
        }

        private static CombatCommandTransition End(CombatCommandInput input)
        {
            var result = CombatTurnCalculator.EndEnemyPhase(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.True, result.Reason);
            return result;
        }

        private static StaticTerrainFact Vent(long id, CellCoord cell, int first, int second, int third) =>
            new(id, cell, StaticTerrainKind.Fumarole, true, Visible, endOccupancy: TurnEndTerrainDefinition.ForFumarole(
                new[] { new FumaroleRoll(first, 0), new FumaroleRoll(second, 0), new FumaroleRoll(third, 0) }));

        private static StaticTerrainFact Pit(long id, CellCoord cell, Owner[] visibility = null) =>
            new(id, cell, StaticTerrainKind.Quicksand, true, visibility ?? Visible);

        internal static CombatCommandInput PitBoard(CombatCommandInput input, params CellCoord[] pits) =>
            OnTiles(input, (from x in Enumerable.Range(0, input.State.BoardWidth)
                from y in Enumerable.Range(0, input.State.BoardHeight)
                let cell = new CellCoord(x, y)
                let id = 51 + x + input.State.BoardWidth * y
                select pits.Contains(cell) ? Pit(id, cell) : new StaticTerrainFact(id, cell, StaticTerrainKind.FilledCliff, true, Visible)).ToArray());

        private static CombatCommandInput Board(params StaticTerrainFact[] tiles) =>
            OnTiles(EnemyCombinedHazardAssessmentTests.Input(), tiles);

        private static CombatCommandInput OnTiles(CombatCommandInput input, params StaticTerrainFact[] tiles)
        {
            var environment = new MovementEnvironmentFacts(tiles);
            return input.WithWorld(input.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment, 37)), input.Characters, input.Main,
                input.SoulCounts, input.Souls, new EnvironmentSemanticBindings(tiles.Select(t => t.Id).ToArray(),
                    Array.Empty<long>(), Array.Empty<EntityId>()));
        }

        private static HazardExposure Evaluate(CombatCommandInput input, CellCoord? endpoint = null)
        {
            var actor = input.Characters.Single(c => c.EntityId.Value == 2);
            using var builder = new StageHazardForecast.Builder(input);
            return EnemyHazardForecastTests.Finish(builder).Evaluate(actor, Array.Empty<CellCoord>(), endpoint ?? actor.Anchor.Value);
        }
    }
}
