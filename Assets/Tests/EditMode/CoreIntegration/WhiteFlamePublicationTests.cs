using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class WhiteFlamePublicationTests
    {
        [Test]
        public void FirstPickupPublishesOnlyAtFactionEndAndPreviewPreservesState()
        {
            using var battle = Open();
            var initial = battle.Buffers.CombatStateReadSink.Current.CommandState;
            var first = initial.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single().Flames.Single();
            Assert.That(first.Cell, Is.EqualTo(battle.Actor.Anchor.Value));
            Assert.That(first.IsBlack, Is.False);
            Assert.That(first.Heading.HasValue, Is.True);
            Assert.That(battle.Actor.StatusEffects.Entries.OfType<WhiteFlameStatus>(), Is.Empty);
            for (int read = 0; read < 2; read++)
                battle.PreviewMove(battle.Actor, battle.Actor.Anchor.Value, new CellCoord(1, 1));
            Assert.That(battle.Buffers.CombatStateReadSink.Current.CommandState.SameValues(initial), Is.True);
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Actor.StatusEffects.Entries.OfType<WhiteFlameStatus>().Count(), Is.EqualTo(1));
            Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var events = result.Events.OfType<CombatWhiteFlameEvent>().ToArray();
            Assert.That(events.Select(e => e.Boundary.Phase), Is.EqualTo(new[]
                { StageGimmickBoundaryPhase.EndOccupancy, StageGimmickBoundaryPhase.Warning }));
            Assert.That(events[0].Contacts.Single(c => c.IsPickup).RecipientId, Is.EqualTo(battle.Actor.EntityId));
            var current = battle.Buffers.CombatStateReadSink.Current.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single();
            Assert.That(current.SameValues(events[1].Final), Is.True);
            Assert.That(current.Flames[0].Cell, Is.EqualTo(first.Cell + first.Heading.Value + first.Heading.Value));
            Assert.That(current.Flames[0].RemainingCooldown, Is.EqualTo(3));
            battle.AdvanceToPlayerOrDay();
            var active = battle.Actor.StatusEffects.Entries.OfType<WhiteFlameStatus>().Single();
            Assert.That(active.HasStartedOwnTurn, Is.True);
            Assert.That(active.RemainingOwnTurnEnds, Is.EqualTo(2));
            battle.Submit(battle.EndPlayerTurn());
            var afterOwnEnd = battle.Actor.StatusEffects.Entries.OfType<WhiteFlameStatus>().Single();
            Assert.That(afterOwnEnd.RemainingOwnTurnEnds, Is.EqualTo(1));
            Assert.That(afterOwnEnd.HasStartedOwnTurn, Is.False);
        }

        [Test]
        public void WalkingOntoStationaryBlackFlamePublishesFireAndRejectsUndo()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new StationarySource());
            var cell = battle.Actor.Anchor.Value;
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            var flame = battle.Buffers.CombatStateReadSink.Current.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single();
            Assert.That(flame.Flames.Single().Cell, Is.EqualTo(cell));
            Assert.That(flame.Flames.Single().IsBlack, Is.True);
            battle.Move(battle.Actor, new CellCoord(1, 1));
            battle.Move(battle.Main, cell);
            var fire = battle.Main.StatusEffects.Entries.OfType<FireStatus>().Single();
            Assert.That(fire.RemainingAffectedSideStarts, Is.EqualTo(3));
            Assert.That(fire.Origin.Value.DefinitionKey, Is.EqualTo((int)StageGimmickKey.WhiteFlame));
            var buffers = battle.Buffers;
            var state = buffers.CombatStateReadSink.Current.CommandState;
            var revision = buffers.CombatStateReadSink.QueryRevision;
            var burned = battle.Main;
            var other = battle.Actor;
            Assert.That(state.MovementUndo.TryGet(burned.EntityId, out _), Is.False);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var move), Is.True);
            buffers.CombatViewWriteSink.Submit(CombatViewCommandData.UndoMove(burned.EntityId,
                buffers.CombatStateReadSink.BattleInstanceId, state.Turn.ControllerTurnSequence, move.CommandNumber));
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var rejected), Is.True);
            Assert.That(rejected.Accepted, Is.False);
            Assert.That(rejected.Events, Is.Empty);
            Assert.That(buffers.CombatStateReadSink.QueryRevision, Is.EqualTo(revision));
            Assert.That(buffers.CombatStateReadSink.Current.CommandState.SameValues(state), Is.True);
            Assert.That(battle.Main.SameValues(burned), Is.True);
            Assert.That(battle.Actor.SameValues(other), Is.True);
        }

        [TestCase("contact")]
        [TestCase("grant")]
        [TestCase("warning")]
        [TestCase("rng")]
        [TestCase("stale")]
        public void ForgedEndRejectedBeforeAnyStoreChanges(string corruption)
        {
            using var battle = Open();
            var input = HaboobPublicationTests.EndInput(battle);
            var valid = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            var resolved = valid.Events.OfType<CombatWhiteFlameEvent>().First();
            var warned = valid.Events.OfType<CombatWhiteFlameEvent>().Last();
            var events = valid.Events.ToList();
            var forged = valid;
            switch (corruption)
            {
                case "contact":
                    events[events.IndexOf(resolved)] = new CombatWhiteFlameEvent(resolved.Boundary, resolved.Expected,
                        resolved.Final, Array.Empty<WhiteFlameContact>(), resolved.ExpectedRandomState.Value, resolved.FinalRandomState.Value);
                    forged = CombatCommandComposition.WithEvents(valid, events);
                    break;
                case "grant":
                    events.RemoveAt(events.IndexOf(resolved) + 1);
                    forged = CombatCommandComposition.WithEvents(valid, events);
                    break;
                case "warning":
                    var alternative = new WhiteFlameGimmickState(warned.Final.Id, warned.Final.NextBoundaryCount,
                        warned.Final.Flames.Select(f => new WhiteFlameMember(f.FlameId, f.Cell, f.RemainingCooldown)).ToArray());
                    Assert.That(alternative.SameValues(warned.Final), Is.False);
                    events[events.IndexOf(warned)] = new CombatWhiteFlameEvent(warned.Boundary, warned.Expected, alternative,
                        warned.Contacts, warned.ExpectedRandomState.Value, warned.FinalRandomState.Value);
                    forged = CombatCommandComposition.WithEvents(valid, events)
                        .WithFinalState(valid.FinalState.With(gimmicks: valid.FinalState.Gimmicks.Replace(alternative)));
                    break;
                default:
                    var state = corruption == "rng" ? valid.FinalState : input.State;
                    var progress = state.EnvironmentProgress;
                    var different = state.With(environmentProgress: new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal,
                        progress.NextSourceId, progress.RandomState ^ 1u));
                    forged = corruption == "rng" ? valid.WithFinalState(different) : CombatCommandCalculator.Calculate(
                        input.WithWorld(different, input.Characters, input.Main, input.SoulCounts, input.Souls, input.EnvironmentBindings),
                        Array.Empty<IMovementTileRule>());
                    break;
            }
            var stores = battle.CaptureStores();
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            Assert.That(battle.CaptureStores(), Is.EqualTo(stores));
            battle.Buffers.BattleWriteSink.Apply(valid);
            Assert.That(battle.Actor.StatusEffects.Entries.OfType<WhiteFlameStatus>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void InvalidExplicitPlacementLeavesExistingBattleAndStoresUntouched()
        {
            using var battle = Open();
            var buffers = battle.Buffers;
            var before = battle.CaptureStores();
            Assert.That(buffers.RunDeckReadSink.TryGetCurrent(out var deck), Is.True);
            var owned = deck.OrderedIds.Select(id => buffers.CharacterReadSink.TryGetOwned(id, out var record) ? record : null).ToArray();
            Assert.That(buffers.CharacterReadSink.TryGetMainState(deck.MainId, out var main), Is.True);
            var definition = new HaboobPublicationTests.Source(new StageGimmickSpec[] { new WhiteFlameGimmickSpec(2,
                new[] { new CellCoord(0, 1), new CellCoord(99, 99) }) }).Read(battle.Database, 1, new StageKey(1101));
            Assert.Throws<InvalidOperationException>(() => BattlePreparationCalculator.Prepare(definition, owned, main,
                owned.ToDictionary(o => o.Id, o => buffers.CharacterReadSink.GetSoulCount(o.Id)),
                new InitialDrawPlan(owned.Where(o => o.Role == CharacterOwnershipRole.Sub).Select(o => o.Id).ToArray()),
                Array.Empty<CharacterCombatFacts>(), deck));
            Assert.That(battle.CaptureStores(), Is.EqualTo(before));
        }

        private sealed class StationarySource : IBattleInitializationSource
        {
            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var source = new HaboobPublicationTests.Source(new StageGimmickSpec[] {
                    new WhiteFlameGimmickSpec(1, new[] { new CellCoord(0, 1) }) }).Read(database, chapterKey, stageKey);
                var walls = new[] { new CellCoord(2, 1), new CellCoord(0, 3) }.Select((cell, i) =>
                    new StaticTerrainFact(i + 1, cell, StaticTerrainKind.Wall, true, new[] { Owner.Player, Owner.Enemy })).ToArray();
                return new BattleInitialization(source.Stage, source.MainAnchor, source.MainRotation, source.Units,
                    source.Structures, source.Categories, source.AttackProfiles, new MovementEnvironmentFacts(walls),
                    new EnvironmentSemanticBindings(walls.Select(w => w.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>()),
                    clearRewards: source.ClearRewards);
            }
        }

        private static ConfiguredMovementBattle Open() => new(ConfiguredMovementBattle.Config,
            new HaboobPublicationTests.Source(new StageGimmickSpec[] { new WhiteFlameGimmickSpec(1, new[] { new CellCoord(0, 1) }) }));
    }
}
