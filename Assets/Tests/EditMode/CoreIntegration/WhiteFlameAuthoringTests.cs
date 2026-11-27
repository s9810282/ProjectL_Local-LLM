using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class WhiteFlameAuthoringTests
    {
        [Test]
        public void AbsentDisabledAndExplicitListsRoundTripThroughStageAdapter()
        {
            using var fixture = new CoreAuthoringFixture();
            var stage = fixture.Create<CombatStageData>();
            CoreAuthoringFixture.Set(stage, "whiteFlame", null);
            Assert.That(((CombatStageDetail)stage.GetData()).WhiteFlame, Is.Null);
            var settings = new WhiteFlameGimmickAuthoring();
            CoreAuthoringFixture.Set(stage, "whiteFlame", settings);
            Assert.That(((CombatStageDetail)stage.GetData()).WhiteFlame, Is.Null);
            CoreAuthoringFixture.Set(settings, "enabled", true);
            CoreAuthoringFixture.Set(settings, "flameCount", 2);
            var cells = new[] { new CellInput(1, 2), new CellInput(0, 1) };
            CoreAuthoringFixture.Set(settings, "startingCells", cells);
            var data = ((CombatStageDetail)stage.GetData()).WhiteFlame;
            Assert.That(data, Is.Not.SameAs(((CombatStageDetail)stage.GetData()).WhiteFlame));
            cells[0] = new CellInput(0, 3);
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Regular,
                new CombatStageDetail(42, "field", 1, 0, 1, Array.Empty<EntityPlacement>(), Array.Empty<EntityKey>(),
                    Array.Empty<EntityPlacement>(), EntityKey.Structure_Headquarters, new CellCoord(1, 0), Rotation4.R0,
                    new CellCoord(3, 5), Rotation4.R180, null, whiteFlame: data)));
            using var baseline = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var definition = CoreIntegrationTestData.DatabaseSource(baseline.Buffers).Read(database, 1, new StageKey(1101));
            var spec = definition.Stage.StageGimmicks.ToArray().OfType<WhiteFlameGimmickSpec>().Single();
            Assert.That(spec.FlameCount, Is.EqualTo(2));
            Assert.That(spec.StartingCells, Is.EqualTo(new[] { new CellCoord(1, 2), new CellCoord(0, 1) }));
        }

        [TestCase(0)]
        [TestCase(4)]
        public void EnabledCountMustBeBetweenOneAndThree(int count)
        {
            var settings = new WhiteFlameGimmickAuthoring();
            CoreAuthoringFixture.Set(settings, "enabled", true);
            CoreAuthoringFixture.Set(settings, "flameCount", count);
            Assert.Throws<ArgumentOutOfRangeException>(() => settings.ToData());
        }

        [TestCase("color")]
        [TestCase("start")]
        [TestCase("heading")]
        [TestCase("rng")]
        public void FreshPublicationReplaysAuthoredStartWarningAndRandom(string corruption)
        {
            var white = new WhiteFlameGimmickSpec(1, new[] { new CellCoord(0, 1) });
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var prepared = Prepare(battle, new StageGimmickSpec[] { white });
            var state = prepared.CommandState;
            var original = state.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single();
            var flame = original.Flames.Single();
            Assert.That(flame.Heading.HasValue, Is.True);
            var changed = new WhiteFlameMember(flame.FlameId,
                corruption == "start" ? new CellCoord(1, 2) : flame.Cell,
                corruption == "color" ? 1 : 0, corruption == "heading" || corruption == "start" ? null : flame.Heading);
            var progress = state.EnvironmentProgress;
            var forgedState = state.With(gimmicks: state.Gimmicks.Replace(new WhiteFlameGimmickState(original.Id,
                original.NextBoundaryCount, new[] { changed })), environmentProgress: new EnvironmentProgressFacts(
                progress.NextObjectEntryOrdinal, progress.NextSourceId, corruption == "rng" ? progress.RandomState ^ 1u : progress.RandomState));
            var forged = new BattlePreparation(prepared.Characters, prepared.Combat, prepared.Structures,
                state.Allocation.NextEntityId, forgedState, state.Objective, membership: prepared.Membership);
            battle.Buffers.BattleWriteSink.EndBattle();
            var store = (ICombatStateBufferStore)battle.Buffers.CombatStateReadSink;
            var before = battle.CaptureStores();
            Assert.Throws<InvalidOperationException>(() => store.PrepareBattle(forged));
            Assert.That(battle.CaptureStores(), Is.EqualTo(before));
            Assert.DoesNotThrow(() => store.PrepareBattle(prepared));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RandomTornadoAndWhiteFlamePrepareInEitherDefinitionOrder(bool flameFirst)
        {
            var white = new WhiteFlameGimmickSpec(2);
            var tornado = new TornadoGimmickSpec(new[] { new TornadoMemberSpec(301, new[] { Owner.Player, Owner.Enemy }) });
            var definitions = flameFirst ? new StageGimmickSpec[] { white, tornado } : new StageGimmickSpec[] { tornado, white };
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var prepared = Prepare(battle, definitions);
            battle.Buffers.BattleWriteSink.EndBattle();
            Assert.DoesNotThrow(() => ((ICombatStateBufferStore)battle.Buffers.CombatStateReadSink).PrepareBattle(prepared));
        }

        [Test]
        public void RandomFlamesUseTheStageSeedAndReplayTheSamePlacement()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var definitions = new StageGimmickSpec[] { new WhiteFlameGimmickSpec(3) };
            var first = Prepare(battle, definitions, 13).CommandState;
            var repeated = Prepare(battle, definitions, 13).CommandState;
            var other = Prepare(battle, definitions, 91).CommandState;
            Assert.That(repeated.Gimmicks.SameValues(first.Gimmicks), Is.True);
            Assert.That(repeated.EnvironmentProgress.RandomState, Is.EqualTo(first.EnvironmentProgress.RandomState));
            Assert.That(other.Gimmicks.SameValues(first.Gimmicks), Is.False);
            Assert.That(other.EnvironmentProgress.RandomState, Is.Not.EqualTo(first.EnvironmentProgress.RandomState));
        }

        private static BattlePreparation Prepare(ConfiguredMovementBattle battle, StageGimmickSpec[] definitions, int? seed = null)
        {
            var buffers = battle.Buffers;
            Assert.That(buffers.RunDeckReadSink.TryGetCurrent(out var deck), Is.True);
            var owned = deck.OrderedIds.Select(id => buffers.CharacterReadSink.TryGetOwned(id, out var record) ? record : null).ToArray();
            Assert.That(buffers.CharacterReadSink.TryGetMainState(deck.MainId, out var main), Is.True);
            var definition = new HaboobPublicationTests.Source(definitions).Read(battle.Database, 1, new StageKey(1101));
            if (seed.HasValue)
            {
                var stage = definition.Stage;
                var seeded = new StageConfig(stage.MapWidth, stage.MapHeight, stage.ReserveCapacity, stage.PlayerZone,
                    seed.Value, stage.InitialEnemyPlacements.ToArray(), stage.RailCells.ToArray(), definitions,
                    stage.InitialEnemyStructurePlacements.ToArray());
                definition = new BattleInitialization(seeded, definition.MainAnchor, definition.MainRotation,
                    definition.Units, definition.Structures, definition.Categories, definition.AttackProfiles,
                    definition.Environment, definition.EnvironmentBindings, definition.ObstaclePlacements,
                    definition.WallBlocking, definition.ObjectiveKind, definition.ItemDefinitions, definition.Progression,
                    definition.InitialRandomTornadoPlacements, definition.ClearRewards, definition.TraitGrowth);
            }
            return BattlePreparationCalculator.Prepare(definition, owned, main,
                owned.ToDictionary(o => o.Id, o => buffers.CharacterReadSink.GetSoulCount(o.Id)),
                new InitialDrawPlan(owned.Where(o => o.Role == CharacterOwnershipRole.Sub).Select(o => o.Id).ToArray()),
                Array.Empty<CharacterCombatFacts>(), deck);
        }
    }
}
