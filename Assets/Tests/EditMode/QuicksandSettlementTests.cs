using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class QuicksandSettlementTests
    {
        private static readonly CellCoord Entry = new(1, 3);
        private static readonly CellCoord EmptyExit = new(6, 1);
        private static readonly CellCoord EnemyExit = new(4, 3);

        [TestCase(false)]
        [TestCase(true)]
        public void LonePitOrInactiveExitLeavesPositionsAndRandomUnchanged(bool inactiveExit)
        {
            var tiles = inactiveExit ? new[] { Pit(41, Entry), Pit(42, EmptyExit, false) } : new[] { Pit(41, Entry) };
            var result = End(Board(CombatCommandTestData.Input(), 17, tiles));
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(Entry));
            Assert.That(result.Events.OfType<CombatQuicksandEvent>(), Is.Empty);
            Assert.That(result.Events.Where(e => e.Kind == CombatEventKind.Moved), Is.Empty);
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(17u));
        }

        [Test]
        public void SingleLegalExitTeleportsWithoutADrawOrReturnTrip()
        {
            var input = Board(ImmuneParticipants(CombatCommandTestData.Input()), 17, Pit(42, EmptyExit), Pit(41, Entry));
            var result = End(input);
            var teleport = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(teleport.PartnerMove, Is.Null);
            Assert.That(teleport.LegalExitSourceIds, Is.EqualTo(new[] { 42L }));
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(EmptyExit));
            Assert.That(result.Events.Count(e => e.Kind == CombatEventKind.Moved), Is.EqualTo(1));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(17u));
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void ImmuneAlliesAndOpponentsExchangeOnceOnEitherTurnEnd(bool friendly, bool endPlayer)
        {
            var world = ImmuneParticipants(CombatCommandTestData.Input(friendly: friendly));
            var partner = world.Characters.Single(c => c.EntityId.Value == 2);
            var input = Board(world, 23, Pit(41, Entry), Pit(42, partner.Anchor.Value));
            var result = End(input, endPlayer);
            var swap = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(swap.PartnerMove, Is.Not.Null);
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(partner.Anchor));
            Assert.That(Unit(result, 2).Anchor, Is.EqualTo(Entry));
            Assert.That(result.Events.Count(e => e.Kind == CombatEventKind.Moved), Is.EqualTo(2));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(23u));
        }

        [Test]
        public void ThreeOccupiedPitsTransportExactlyOnePairInEntityOrder()
        {
            var world = CombatCommandTestData.Input();
            world = CombatCommandTestData.With(world, characters: world.Characters.OrderByDescending(c => c.EntityId).ToArray());
            var third = new CellCoord(4, 4);
            var result = End(Board(world, 0, Pit(70, third), Pit(90, Entry), Pit(60, EnemyExit)));
            var swap = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(swap.Entry.Id, Is.EqualTo(90));
            Assert.That(swap.LegalExitSourceIds, Is.EqualTo(new[] { 60L, 70L }));
            Assert.That((swap.ChoiceIndex, swap.Exit.Id), Is.EqualTo((1, 70L)));
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(third));
            Assert.That(Unit(result, 2).Anchor, Is.EqualTo(EnemyExit));
            Assert.That(Unit(result, 3).Anchor, Is.EqualTo(Entry));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(1013904223u));
        }

        [TestCase(0, 1, 1013904223u)]
        [TestCase(1, 0, 1015568748u)]
        public void EmptyAndOccupiedExitsShareOneDrawAndLaterUnitsSeeVacatedPits(int seed, int index, uint after)
        {
            var input = Board(CombatCommandTestData.Input(), (uint)seed, Pit(70, EmptyExit), Pit(90, Entry), Pit(60, EnemyExit));
            var result = End(input);
            var choices = result.Events.OfType<CombatQuicksandEvent>().ToArray();
            Assert.That(choices[0].LegalExitSourceIds, Is.EqualTo(new[] { 60L, 70L }));
            Assert.That((choices[0].ChoiceIndex, choices[0].ExpectedRandomState, choices[0].FinalRandomState),
                Is.EqualTo((index, (uint?)seed, (uint?)after)));
            Assert.That(Unit(result, 2).Anchor, Is.EqualTo(Entry));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(after));
            if (index == 0)
            {
                Assert.That(choices.Length, Is.EqualTo(1));
                Assert.That(choices[0].PartnerMove, Is.Not.Null);
                Assert.That(Unit(result, 1).Anchor, Is.EqualTo(EnemyExit));
            }
            else
            {
                Assert.That(choices.Length, Is.EqualTo(2));
                Assert.That(choices.All(c => c.PartnerMove == null), Is.True);
                Assert.That(choices[1].LegalExitSourceIds, Is.EqualTo(new[] { 90L }));
                Assert.That(Unit(result, 1).Anchor, Is.EqualTo(EmptyExit));
            }
        }

        [Test]
        public void LowestSourceUnderTheBodyMovesBothOffsetFootprintsWithoutRotating()
        {
            var world = OffsetBodies();
            var result = End(Board(world, 57, Pit(81, new CellCoord(1, 2)), Pit(41, Entry), Pit(42, EnemyExit)));
            var swap = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That((swap.Entry.Id, swap.Entry.Cell, swap.Exit.Id, swap.Exit.Cell), Is.EqualTo((41L, Entry, 42L, EnemyExit)));
            Assert.That(swap.LegalExitSourceIds, Is.EqualTo(new[] { 42L }));
            var actor = Unit(result, 1);
            var partner = Unit(result, 2);
            Assert.That(actor.Rotation, Is.EqualTo(Rotation4.R90));
            Assert.That(actor.Anchor, Is.EqualTo(new CellCoord(4, 2)));
            Assert.That(actor.OccupiedCells, Is.EquivalentTo(new[] { new CellCoord(4, 2), EnemyExit }));
            Assert.That(partner.Rotation, Is.EqualTo(Rotation4.R0));
            Assert.That(partner.Anchor, Is.EqualTo(new CellCoord(0, 3)));
            Assert.That(partner.OccupiedCells, Is.EquivalentTo(new[] { new CellCoord(0, 3), Entry }));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(57u));
        }

        [Test]
        public void WallUnderOnlyThePartnersFinalFootprintRejectsTheWholeExchange()
        {
            var world = OffsetBodies();
            var wall = new StaticTerrainFact(50, new CellCoord(0, 3), StaticTerrainKind.Wall, true, Array.Empty<Owner>());
            var result = End(Board(world, 31, Pit(41, Entry), Pit(42, EnemyExit), wall));
            foreach (int id in new[] { 1, 2 })
            {
                var before = world.Characters.Single(c => c.EntityId.Value == id);
                Assert.That(Unit(result, id).Anchor, Is.EqualTo(before.Anchor));
                Assert.That(Unit(result, id).OccupiedCells, Is.EqualTo(before.OccupiedCells));
            }
            Assert.That(result.Events.OfType<CombatQuicksandEvent>(), Is.Empty);
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(31u));
        }

        [Test]
        public void OverlappingFinalFootprintsCannotExchangeEvenWhenBothParticipantsVacateTheirCells()
        {
            var input = CombatCommandTestData.Input();
            var characters = input.Characters.ToDictionary(c => c.EntityId.Value);
            var exit = new CellCoord(2, 3);
            var left = new CellCoord(0, 3);
            characters[1] = characters[1].WithPlacement(CharacterRuntimeArea.Field, null, left, Rotation4.R0, new[] { left, Entry });
            characters[2] = characters[2].WithPlacement(CharacterRuntimeArea.Field, null, exit, Rotation4.R0, new[] { exit, new CellCoord(3, 3) });
            var result = End(Board(CombatCommandTestData.With(input, characters: characters.Values.ToArray()), 19,
                Pit(41, Entry), Pit(42, exit)));
            Assert.That(result.Events.OfType<CombatQuicksandEvent>(), Is.Empty);
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(left));
            Assert.That(Unit(result, 2).Anchor, Is.EqualTo(exit));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(19u));
        }

        [Test]
        public void OutOfBoundsExitIsFilteredBeforeTheSingleLegalChoice()
        {
            var input = OffsetBodies();
            var result = End(Board(input, 71, Pit(41, Entry), Pit(42, EmptyExit), Pit(43, new CellCoord(2, 0))));
            var teleport = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(teleport.LegalExitSourceIds, Is.EqualTo(new[] { 42L }));
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(new CellCoord(6, 0)));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(71u));
        }

        [Test]
        public void ModifierUnderOnlyOneTranslatedBodyCellExcludesThatExitBeforeDrawing()
        {
            var unsupportedExit = new CellCoord(6, 5);
            var modifier = new DestinationTileModifierFact(50, new CellCoord(6, 4), true, new[] { Owner.Player }, 3, 0);
            var result = End(Board(OffsetBodies(), 45, Pit(41, Entry), Pit(42, EmptyExit), Pit(43, unsupportedExit), modifier));
            var teleport = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(teleport.LegalExitSourceIds, Is.EqualTo(new[] { 42L }));
            Assert.That(Unit(result, 1).OccupiedCells, Is.EquivalentTo(new[] { new CellCoord(6, 0), EmptyExit }));
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(45u));
        }

        [Test]
        public void FirstArrivalKillingTheMainPreservesBothPlacementsAndSkipsThePartnerMine()
        {
            var world = CombatCommandTestData.Input();
            var main = world.Characters.Single(c => c.EntityId.Value == 10);
            var fragile = CombatCommandTestData.With(main, hp: 10, position: new CellCoord(4, 2));
            world = CombatCommandTestData.With(world, characters: world.Characters.Select(c => c.EntityId == main.EntityId ? fragile : c).ToArray(),
                main: world.Main.WithCurrentHealth(10));
            var input = Board(world, 27, Pit(41, Entry), Pit(42, EnemyExit),
                MineEnvironmentTests.Mine(51, 1, 7, cell: Entry), MineEnvironmentTests.Mine(52, 2, 10, cell: EnemyExit));
            var result = End(input, rules: new IMovementTileRule[] { new MineMovementTileRule() });
            var events = result.Events.ToList();
            var swap = events.OfType<CombatQuicksandEvent>().Single();
            var first = swap.Arrivals.Single();
            Assert.That(first.ParticipantId.Value, Is.EqualTo(1));
            Assert.That(events.Skip(events.IndexOf(swap) + 1).Take(2), Is.EqualTo(new[] { swap.InitiatorMove, swap.PartnerMove }));
            Assert.That(first.Events.OfType<CombatCharacterEvent>().Any(e => e.Kind == CombatEventKind.Died && e.Final.EntityId == main.EntityId), Is.True);
            Assert.That(events.OfType<CombatObjectActivationEvent>().Single().Source.Id, Is.EqualTo(52));
            Assert.That(result.Outcome.IsStageEnded, Is.True);
            Assert.That(Unit(result, 10).Health.IsDead, Is.True);
            Assert.That(Unit(result, 1).Anchor, Is.EqualTo(EnemyExit));
            Assert.That(Unit(result, 2).Anchor, Is.EqualTo(Entry));
            Assert.That(Unit(result, 2).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(result.FinalState.Environment.Tiles.Single(t => t.Id == 51).Active, Is.True);
            QuicksandPublication.Validate(result, CombatCommandComposition.Project(result).Characters);
        }

        [Test]
        public void DeathTraitTriggeredByFirstLandingEndsBattleBeforeThePartnerArrival()
        {
            var world = CombatCommandTestData.Input();
            var bomber = CombatCommandTestData.With(CombatCommandTestData.Character(3, EntityKey.Unit_Gravekeeper,
                new CellCoord(4, 4), Owner.Enemy, 20), hp: 5,
                traits: new TraitStatusSnapshot[] { new SelfDestructTraitStatusSnapshot(1) });
            var main = world.Characters.Single(c => c.EntityId.Value == 10);
            var fragile = CombatCommandTestData.With(main, hp: 10, position: new CellCoord(5, 5));
            var profile = new CombatAttackProfile(CombatCommandTestData.Spec(EntityKey.Unit_Gravekeeper, 20,
                CategoryKey.Main, new SelfDestructTraitSpec(1)), world.Profiles.First().Method);
            world = CombatCommandTestData.With(world, characters: world.Characters.Select(c =>
                c.EntityId == bomber.EntityId ? bomber : c.EntityId == main.EntityId ? fragile : c).ToArray(),
                profiles: world.Profiles.Append(profile).ToArray(), main: world.Main.WithCurrentHealth(10));
            var input = Board(world, 27, Pit(41, Entry), Pit(42, EnemyExit),
                MineEnvironmentTests.Mine(51, 1, 7, cell: Entry), MineEnvironmentTests.Mine(52, 2, 5, cell: EnemyExit));

            var result = End(input, rules: new IMovementTileRule[] { new MineMovementTileRule() });
            var exchange = result.Events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(result.Outcome.IsStageEnded, Is.True);
            Assert.That(exchange.Arrivals.Select(a => a.ParticipantId.Value), Is.EqualTo(new[] { 1 }));
            Assert.That(exchange.Arrivals[0].Events.OfType<CombatCharacterEvent>().Any(e =>
                e.Kind == CombatEventKind.Died && e.Final.EntityId == main.EntityId), Is.True);
            Assert.That(result.FinalState.Environment.Tiles.Single(t => t.Id == 51).Active, Is.True);
            Assert.That(Unit(result, 2).Anchor, Is.EqualTo(Entry));
            QuicksandPublication.Validate(result, CombatCommandComposition.Project(result).Characters);
        }

        [Test]
        public void BothPlacementsPrecedeEndpointMinesAndDoNotGrantVoluntarySwapShields()
        {
            var world = TraitCombatFixtures.Equip(CombatCommandTestData.Input(), EntityKey.Unit_Akimbo, new PositionSwapTraitSpec(16));
            var input = Board(world, 17, Pit(41, Entry), Pit(42, EnemyExit),
                MineEnvironmentTests.Mine(51, 1, 7, cell: Entry), MineEnvironmentTests.Mine(52, 2, 5, cell: EnemyExit),
                MineEnvironmentTests.Mine(53, 3, 99, cell: new CellCoord(2, 3)));
            var result = End(input, rules: new IMovementTileRule[] { new MineMovementTileRule() });
            var events = result.Events.ToList();
            var pair = events.OfType<CombatQuicksandEvent>().Single();
            Assert.That(events.Skip(events.IndexOf(pair) + 1).Take(2), Is.EqualTo(new[] { pair.InitiatorMove, pair.PartnerMove }));
            Assert.That(pair.Arrivals.Select(a => a.ParticipantId.Value), Is.EqualTo(new[] { 1, 2 }));
            var activations = pair.Arrivals.Select(a => a.Events.OfType<CombatObjectActivationEvent>().Single()).ToArray();
            Assert.That(activations.Select(a => a.ActivatorId.Value), Is.EqualTo(new[] { 1, 2 }));
            int next = events.IndexOf(pair.PartnerMove) + 1;
            foreach (var arrival in pair.Arrivals)
            {
                Assert.That(events.Skip(next).Take(arrival.Events.Count), Is.EqualTo(arrival.Events));
                next += arrival.Events.Count;
                Assert.That(events[next++], Is.SameAs(arrival));
            }
            Assert.That(result.FinalState.Environment.Tiles.Single(t => t.Id == 53).Active, Is.True);
            Assert.That(Unit(result, 1).Health.CurrentHealth, Is.EqualTo(95));
            Assert.That(Unit(result, 2).Health.CurrentHealth, Is.EqualTo(93));
            Assert.That(Unit(result, 1).TraitEffects.ActiveShieldTotal, Is.Zero);
            Assert.That(Unit(result, 2).TraitEffects.ActiveShieldTotal, Is.Zero);
            Assert.That(pair.InitiatorMove.Final.ActionUse, Is.EqualTo(pair.InitiatorMove.Expected.ActionUse));
            Assert.That(pair.PartnerMove.Final.ActionUse, Is.EqualTo(pair.PartnerMove.Expected.ActionUse));
        }

        private static CombatCommandInput OffsetBodies()
        {
            var input = CombatCommandTestData.Input();
            var characters = input.Characters.ToDictionary(c => c.EntityId.Value);
            var a = characters[1];
            var b = characters[2];
            var aAnchor = new CellCoord(1, 2);
            var bAnchor = new CellCoord(3, 3);
            characters[1] = a.WithPlacement(a.Area, null, aAnchor, Rotation4.R90, new[] { aAnchor, Entry });
            characters[2] = b.WithPlacement(b.Area, null, bAnchor, Rotation4.R0, new[] { bAnchor, EnemyExit });
            return CombatCommandTestData.With(input, characters: characters.Values.ToArray());
        }

        private static CombatCommandInput ImmuneParticipants(CombatCommandInput input)
        {
            var profiles = input.Profiles.Select(p =>
            {
                var d = p.Definition;
                var spec = new UnitSpec(d.Key, d.Role, d.FootprintWidth, d.FootprintHeight, d.FootprintLocalCells.ToArray(),
                    d.MaxHealth, d.MoveMethod, d.AttackRange, d.CategoryKey, d.AttackPower, d.PhysicalDefense, d.Priority,
                    d.Traits.ToArray(), d.OwnerEligibility, behavior: new UnitBehaviorSpec(true, true, true), killReward: d.KillReward);
                return new CombatAttackProfile(spec, p.Method);
            }).ToArray();
            return CombatCommandTestData.With(input, profiles: profiles);
        }

        private static StaticTerrainFact Pit(long id, CellCoord cell, bool active = true) =>
            new(id, cell, StaticTerrainKind.Quicksand, active, Array.Empty<Owner>());

        private static CombatCommandInput Board(CombatCommandInput input, uint seed, params MovementTileFact[] tiles)
        {
            var environment = new MovementEnvironmentFacts(tiles);
            return input.WithWorld(input.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment, seed)),
                input.Characters, input.Main, input.SoulCounts, input.Souls,
                new EnvironmentSemanticBindings(tiles.OfType<StaticTerrainFact>().Select(t => t.Id).ToArray(),
                    tiles.OfType<ObjectSourceFact>().Select(t => t.Id).ToArray(), Array.Empty<EntityId>()));
        }

        private static CombatCommandTransition End(CombatCommandInput input, bool player = true, IMovementTileRule[] rules = null)
        {
            rules ??= Array.Empty<IMovementTileRule>();
            var result = player
                ? CombatTurnCalculator.EndPlayerTurn(CombatCommandTestData.FreshCommand(input, CombatCommandKind.EndPlayerTurn), rules)
                : CombatTurnCalculator.EndEnemyPhase(EnemyControllerPhaseTests.Input(input, CombatControllerPhase.Enemy), rules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            return result;
        }

        private static CharacterCombatFacts Unit(CombatCommandTransition result, int id) =>
            CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId.Value == id);
    }
}
