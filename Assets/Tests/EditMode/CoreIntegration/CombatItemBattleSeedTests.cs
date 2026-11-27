using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class CombatItemBattleSeedTests
    {
        [Test]
        public void FirstEntryUsesTheRunIdentityEvenWhenTheStageAndBattleNumberMatch()
        {
            uint first = FirstBattleSeed("11111111-2222-3333-4444-555555555555");
            uint replay = FirstBattleSeed("11111111-2222-3333-4444-555555555555");
            uint otherRun = FirstBattleSeed("11111111-2222-3333-4444-555555555556");
            Assert.That(replay, Is.EqualTo(first));
            Assert.That(otherRun, Is.Not.EqualTo(first));
        }

        private static uint FirstBattleSeed(string runId)
        {
            using var game = new PlayerSkillRuntimeFixture(new CoreIntegrationTestData(ConfiguredMovementBattle.Config));
            ((IRunProgressBufferStore)game.Buffers.RunProgressReadSink).InstallRunId(new RunId(new Guid(runId)));
            CoreIntegrationTestData.InstallDeck(game.Buffers);
            game.Enter(2);
            return game.Buffers.CombatStateReadSink.Current.CommandState.ItemRandomState;
        }

        [Test]
        public void ReenteringSameStageDefinition_StartsANewItemStreamAndKeepsOtherStreams()
        {
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config, headquartersHealth: 1);
            database.SetStage(new StageRootData(1101, 1, StageMapRole.Regular,
                new CombatStageDetail(42, "field", 1, 0, 1,
                    new[] { new EntityPlacement(EntityKey.Unit_Demon, new CellCoord(2, 5), Rotation4.R180) },
                    Array.Empty<EntityKey>(), Array.Empty<EntityPlacement>(), EntityKey.Structure_Headquarters,
                    new CellCoord(1, 0), Rotation4.R0, new CellCoord(0, 1), Rotation4.R180, null,
                    playerDeploymentCells: new[] { CellCoord.Zero, new CellCoord(1, 0) })));
            using var game = new PlayerSkillRuntimeFixture(database);
            var combat = game.Buffers.CombatStateReadSink;
            game.Enter(2);
            var first = combat.Current;
            game.FindMainPlacement();
            Assert.Throws<InvalidOperationException>(() => game.Core.BattleEntry.EnterBattle(1, new StageNodeId(2)));
            Assert.That(combat.Current.CommandState.ItemRandomState, Is.EqualTo(first.CommandState.ItemRandomState));

            game.DeployMain();
            var main = game.Buffers.CharacterReadSink.Characters.Single(c => c.CharacterKey == EntityKey.Unit_Akimbo);
            game.Submit(CombatViewCommandData.Attack(main.EntityId, AttackAim.ForCell(new CellCoord(0, 1)),
                combat.BattleInstanceId, combat.Current.CommandState.Turn.ControllerTurnSequence));
            Assert.That(combat.Completion, Is.Not.Null);
            game.Core.BattleCompletion.EndBattle();
            game.Enter(3);

            var second = combat.Current;
            Assert.That(second.CommandState.ItemRandomState, Is.Not.EqualTo(first.CommandState.ItemRandomState));
            Assert.That(second.TimelineSeed, Is.EqualTo(first.TimelineSeed));
            Assert.That(second.DrawOrder, Is.EqualTo(first.DrawOrder));
            Assert.That(second.CommandState.EnvironmentProgress.RandomState, Is.EqualTo(first.CommandState.EnvironmentProgress.RandomState));
            Assert.That(second.CommandState.Allocation.SummonRandomState, Is.EqualTo(first.CommandState.Allocation.SummonRandomState));
        }
    }
}
