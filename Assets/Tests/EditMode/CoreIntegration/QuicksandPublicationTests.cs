using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class QuicksandPublicationTests
    {
        private static readonly CellCoord CowboyCell = new(0, 1);
        private static readonly CellCoord HammerCell = new(2, 0);
        private static readonly CellCoord EmptyExit = new(6, 3);

        [TestCase(StaticTerrainKind.Quicksand)]
        [TestCase(StaticTerrainKind.Fumarole)]
        public void PreparedTurnEndPlacementCanChangeVisibilityOnly(StaticTerrainKind kind)
        {
            var tuning = kind == StaticTerrainKind.Fumarole
                ? TurnEndTerrainDefinition.ForFumarole(new FumaroleRoll[3]) : null;
            StaticTerrainFact Tile(long id, CellCoord cell, bool active = true) =>
                new(id, cell, kind, active, new[] { Owner.Player }, endOccupancy: tuning);
            var original = Tile(41, EmptyExit);
            using var battle = Battle(original);
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            var progress = valid.FinalState.EnvironmentProgress;
            foreach (var tiles in new[]
            {
                new[] { Tile(41, HammerCell) }, new[] { Tile(41, EmptyExit, false) },
                Array.Empty<StaticTerrainFact>(), new[] { original, Tile(progress.NextSourceId, HammerCell) }
            })
            {
                var next = tiles.Length == 2 ? new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal,
                    progress.NextSourceId + 1, progress.RandomState) : progress;
                var forged = valid.WithFinalState(valid.FinalState.With(environment: new MovementEnvironmentFacts(tiles), environmentProgress: next));
                Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
                before.AssertUnchanged(battle.Buffers);
            }
            var revealed = original.WithKnownTo(new[] { Owner.Player, Owner.Enemy });
            battle.Buffers.BattleWriteSink.Apply(valid.WithFinalState(valid.FinalState.With(
                environment: new MovementEnvironmentFacts(new[] { revealed }))));
            Assert.That(battle.Buffers.CombatStateReadSink.Current.CommandState.Environment.Tiles.Single().SameValues(revealed), Is.True);
        }

        [Test]
        public void ConsecutiveOpposingTurnEndsPublishOneAtomicExchangeEach()
        {
            using var battle = Battle(Pit(41, CowboyCell), Pit(42, HammerCell));
            var state = battle.Buffers.CombatStateReadSink;
            uint random = state.Current.CommandState.EnvironmentProgress.RandomState;
            for (int boundary = 1; boundary <= 2; boundary++)
            {
                var cowboy = battle.Actor;
                var hammer = battle.Character(EntityKey.Unit_DynamiteHammer);
                if (boundary == 1) battle.Submit(battle.EndPlayerTurn());
                else
                {
                    for (int step = 0; state.Current.CommandState.Turn.CompletedControllerTurnCount < boundary; step++)
                    {
                        Assert.That(step, Is.LessThan(64));
                        Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                    }
                }
                Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
                var events = result.Events.ToList();
                var pair = events.OfType<CombatQuicksandEvent>().Single();
                var endKind = boundary == 1 ? CombatEventKind.PlayerTurnEnded : CombatEventKind.EnemyPhaseEnded;
                int start = events.IndexOf(pair);
                Assert.That(events.FindIndex(e => e.Kind == endKind), Is.InRange(0, start - 1));
                Assert.That(pair.InitiatorMove.Final.EntityId.Value, Is.LessThan(pair.PartnerMove.Final.EntityId.Value));
                Assert.That(events.Skip(start + 1).Take(2), Is.EqualTo(new[] { pair.InitiatorMove, pair.PartnerMove }));
                Assert.That(pair.InitiatorMove.Expected.OccupiedCells, Does.Contain(pair.Entry.Cell));
                Assert.That(pair.PartnerMove.Expected.OccupiedCells, Does.Contain(pair.Exit.Cell));
                Assert.That(battle.Actor.Anchor, Is.EqualTo(hammer.Anchor));
                Assert.That(battle.Character(EntityKey.Unit_DynamiteHammer).Anchor, Is.EqualTo(cowboy.Anchor));
                Assert.That(state.Current.CommandState.EnvironmentProgress.RandomState, Is.EqualTo(random));
            }
        }

        [Test]
        public void PublishedLandingIncludesMineActivationAndFinalHealth()
        {
            var mine = new MineSourceFact(51, EmptyExit, 1, 2, true, new[] { Owner.Player, Owner.Enemy });
            using var battle = Battle(Pit(41, CowboyCell), Pit(42, EmptyExit), mine);
            var before = battle.Actor;
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var events = result.Events.ToList();
            var teleport = events.OfType<CombatQuicksandEvent>().Single();
            var mineActivation = events.OfType<CombatObjectActivationEvent>().Single();
            var arrival = teleport.Arrivals.Single();
            Assert.That(teleport.PartnerMove, Is.Null);
            Assert.That(arrival.ParticipantId, Is.EqualTo(before.EntityId));
            Assert.That(mineActivation.ActivatorId, Is.EqualTo(before.EntityId));
            Assert.That(arrival.Events, Does.Contain(mineActivation));
            Assert.That(events.Skip(events.IndexOf(teleport) + 2).Take(arrival.Events.Count), Is.EqualTo(arrival.Events));
            Assert.That(events[events.IndexOf(teleport) + 2 + arrival.Events.Count], Is.SameAs(arrival));
            Assert.That(battle.Actor.Anchor, Is.EqualTo(EmptyExit));
            Assert.That(battle.Actor.Health.CurrentHealth, Is.EqualTo(before.Health.CurrentHealth - 2));
            Assert.That(battle.Buffers.CombatStateReadSink.Current.CommandState.Environment.Tiles.Single(t => t.Id == 51).Active, Is.False);
        }

        [Test]
        public void LastArrivalCannotHideItsMineEffectsEvenWhenTheirIndependentEvidenceIsIntact()
        {
            var mine = new MineSourceFact(51, EmptyExit, 1, 2, true, new[] { Owner.Player, Owner.Enemy });
            using var battle = Battle(Pit(41, CowboyCell), Pit(42, EmptyExit), mine);
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), new IMovementTileRule[] { new MineMovementTileRule() });
            var events = valid.Events.ToList();
            var header = events.OfType<CombatQuicksandEvent>().Single();
            var actual = header.Arrivals.Single();
            Assert.That(actual.Events.OfType<CombatObjectActivationEvent>().Single().ActivatorId, Is.EqualTo(battle.Actor.EntityId));
            var trimmed = new QuicksandArrival(actual.ParticipantId, Array.Empty<CombatEvent>());
            events[events.IndexOf(actual)] = trimmed;
            events[events.IndexOf(header)] = new CombatQuicksandEvent(header.Entry, header.Exit, header.InitiatorMove,
                header.PartnerMove, header.LegalExitSourceIds, header.ChoiceIndex, header.ExpectedRandomState,
                header.FinalRandomState, new[] { trimmed });
            var forged = CombatCommandComposition.WithEvents(valid, events);
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            before.AssertUnchanged(battle.Buffers);
            battle.Buffers.BattleWriteSink.Apply(valid);
            Assert.That(battle.Actor.Anchor, Is.EqualTo(EmptyExit));
        }

        [TestCase("partner-move")]
        [TestCase("partner-placement")]
        [TestCase("declaration")]
        [TestCase("exit-set")]
        [TestCase("index")]
        [TestCase("arrivals")]
        public void ForgedExchangeLeavesEveryBufferStoreUntouched(string missing)
        {
            using var battle = Battle(Pit(41, CowboyCell), Pit(42, HammerCell));
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var pair = valid.Events.OfType<CombatQuicksandEvent>().Single();
            var events = valid.Events.ToList();
            if (missing == "partner-move") events.Remove(pair.PartnerMove);
            else if (missing == "declaration") events.Remove(pair);
            else if (missing != "partner-placement")
            {
                events[events.IndexOf(pair)] = new CombatQuicksandEvent(pair.Entry, pair.Exit, pair.InitiatorMove,
                    pair.PartnerMove, missing == "exit-set" ? new[] { 900L } : pair.LegalExitSourceIds,
                    missing == "index" ? 1 : pair.ChoiceIndex, pair.ExpectedRandomState, pair.FinalRandomState,
                    missing == "arrivals" ? pair.Arrivals.Take(1).ToArray() : pair.Arrivals);
            }
            var forged = CombatCommandComposition.WithEvents(valid, events);
            if (missing == "partner-placement")
            {
                var delta = valid.Characters;
                var partial = new CharacterChanges(delta.Characters.Where(c => c.Final.EntityId != pair.PartnerMove.Final.EntityId).ToArray(),
                    delta.Souls, delta.Main, delta.Created, delta.Owned);
                forged = new CombatCommandTransition(valid.Input, valid.Accepted, valid.Reason, partial, valid.Field, valid.FinalState,
                    valid.Outcome, valid.Attack, valid.ConsumedSoulIds, valid.Completion, valid.Movement, events, valid.PathMovement,
                    valid.EnvironmentBindings, valid.BlockedContacts, valid.InventoryChange, valid.RewardChange, valid.RewardSettlement,
                    valid.ActionUseSettlement, valid.UndoMovement, valid.MovementEffectUses, valid.HealthExecutions, valid.HealthClaims, valid.PlayerSkill);
            }
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            before.AssertUnchanged(battle.Buffers);
            battle.Buffers.BattleWriteSink.Apply(valid);
            Assert.That(battle.Actor.Anchor, Is.EqualTo(HammerCell));
            Assert.That(battle.Character(EntityKey.Unit_DynamiteHammer).Anchor, Is.EqualTo(CowboyCell));
        }

        [Test]
        public void MultipleLegalExitsPublishSeededChoiceAndRejectAnIncorrectFinalRandomState()
        {
            using var battle = Battle(Pit(41, CowboyCell), Pit(43, EmptyExit), Pit(42, HammerCell));
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var first = valid.Events.OfType<CombatQuicksandEvent>().First();
            var candidates = new[] { 41L, 42L, 43L }.Where(id => id != first.Entry.Id).ToArray();
            uint initial = valid.Input.State.EnvironmentProgress.RandomState;
            uint random = initial;
            int index = EnvironmentRandomSequence.NextIndex(ref random, 2);
            Assert.That(first.LegalExitSourceIds, Is.EqualTo(candidates));
            Assert.That((first.Exit.Id, first.ChoiceIndex), Is.EqualTo((candidates[index], index)));
            Assert.That((first.ExpectedRandomState, first.FinalRandomState), Is.EqualTo(((uint?)initial, (uint?)random)));
            var progress = valid.FinalState.EnvironmentProgress;
            var forged = valid.WithFinalState(valid.FinalState.With(environmentProgress:
                new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, random ^ 1u)));
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            before.AssertUnchanged(battle.Buffers);
            battle.Buffers.BattleWriteSink.Apply(valid);
            Assert.That(battle.Buffers.CombatStateReadSink.Current.CommandState.EnvironmentProgress.RandomState, Is.EqualTo(random));
        }

        private static ConfiguredMovementBattle Battle(params MovementTileFact[] tiles) =>
            new(ConfiguredMovementBattle.Config, new Source(tiles));

        private static StaticTerrainFact Pit(long id, CellCoord cell) =>
            new(id, cell, StaticTerrainKind.Quicksand, true, new[] { Owner.Player, Owner.Enemy });

        private sealed class Source : IBattleInitializationSource
        {
            private readonly MovementTileFact[] _tiles;
            internal Source(MovementTileFact[] tiles) => _tiles = tiles;

            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var d = new ConfiguredMovementBattle.EncounterSource().Read(database, chapterKey, stageKey);
                return new BattleInitialization(d.Stage, d.MainAnchor, d.MainRotation, d.Units, d.Structures, d.Categories,
                    d.AttackProfiles, new MovementEnvironmentFacts(_tiles), new EnvironmentSemanticBindings(
                        _tiles.OfType<StaticTerrainFact>().Select(t => t.Id).ToArray(),
                        _tiles.OfType<ObjectSourceFact>().Select(t => t.Id).ToArray(), Array.Empty<EntityId>()),
                    clearRewards: d.ClearRewards);
            }
        }
    }
}
