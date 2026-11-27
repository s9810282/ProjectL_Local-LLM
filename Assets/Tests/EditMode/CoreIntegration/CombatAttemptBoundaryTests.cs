using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class CombatAttemptBoundaryTests
    {
        [Test]
        public void ChangedVisitRejectsRestartWithoutWritingAnyStore()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var buffers = battle.Buffers;
            var combat = buffers.CombatStateReadSink;
            buffers.CombatViewWriteSink.AcknowledgePresented(combat.LatestResultSequence);
            var visit = buffers.CurrentProgressReadSink.CurrentStage;
            buffers.CurrentProgressWriteSink.SelectStage(new StageNodeId(visit.NodeId + 1),
                new StageKey(visit.StageKey), visit.StageName);
            var before = new CoreIntegrationSnapshot(buffers);

            long oldId = combat.BattleInstanceId;
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(oldId).Accepted, Is.False);
            before.AssertUnchanged(buffers);

            buffers.CurrentProgressWriteSink.SelectStage(new StageNodeId(visit.NodeId),
                new StageKey(visit.StageKey), visit.StageName);
            var retry = battle.Core.BattleAttempt.RestartCurrentBattle(oldId);
            Assert.That(retry.Accepted, Is.True);
            Assert.That(retry.BattleInstanceId, Is.GreaterThan(oldId));
            battle.Submit(CombatViewCommandData.PlaceMainCharacter(CellCoord.Zero, Rotation4.R0));
        }

        [Test]
        public void DirectBattlePreparationHasNoRestartableOpeningEvenWhenTheVisitIsSelected()
        {
            using var game = new TraitGrowthTestRuntime();
            var buffers = game.Buffers;
            buffers.StageProgressWriteSink.RegisterStages(1, new[] {
                new StageProgressData(1, 0, 0, 0, new[] { 2 }),
                new StageProgressData(2, 1101, 1, 0, System.Array.Empty<int>()) });
            buffers.CurrentProgressWriteSink.SelectMap(1);
            buffers.CurrentProgressWriteSink.SelectStage(new StageNodeId(2), new StageKey(1101), "Stage 1101");
            game.InjectBattleDuringDefinitionRead();
            Assert.That(buffers.CombatStateReadSink.HasBattle, Is.True);
            long id = buffers.CombatStateReadSink.BattleInstanceId;
            var before = new CoreIntegrationSnapshot(buffers);

            Assert.That(buffers.BattleWriteSink.TryRestartBattle(id, false), Is.False);
            Assert.That(game.Core.BattleAttempt.RestartCurrentBattle(id).FailureReason,
                Is.EqualTo(BattleAttemptFailure.CheckpointUnavailable));
            before.AssertUnchanged(buffers);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RestartDuringDefeatLookupDiscardsOldResult(bool voluntaryAbandonment)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new CombatCompletionPublicationTests.LethalEnemySource(), allowOrdinaryDefeatChoice: true);
            var buffers = battle.Buffers;
            var combat = buffers.CombatStateReadSink;
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            long oldId = combat.BattleInstanceId;
            buffers.CombatViewWriteSink.AcknowledgePresented(combat.LatestResultSequence);
            CoreIntegrationSnapshot afterRestart = null;
            battle.Database.BeforeStageRead = _ =>
            {
                Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(oldId).Accepted, Is.True);
                afterRestart = new CoreIntegrationSnapshot(buffers);
            };

            if (voluntaryAbandonment)
                Assert.That(battle.Core.BattleCompletion.AbandonBattle(),
                    Is.EqualTo(BattleAbandonResult.NoActiveBattle));
            else
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.False);
            Assert.That(afterRestart, Is.Not.Null);
            Assert.That(combat.PendingDefeat, Is.Null);
            afterRestart.AssertUnchanged(buffers);
        }

        [Test]
        public void RunResetDiscardsPendingChoiceAndOpeningTogether()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new CombatCompletionPublicationTests.LethalEnemySource(), allowOrdinaryDefeatChoice: true);
            var buffers = battle.Buffers;
            var combat = buffers.CombatStateReadSink;
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(combat.PendingDefeat, Is.Not.Null);
            long oldId = combat.BattleInstanceId;

            buffers.RunProgressWriteSink.ResetRunProgress();
            Assert.That(combat.HasBattle, Is.False);
            Assert.That(combat.PendingDefeat, Is.Null);
            Assert.That(combat.Completion, Is.Null);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(oldId, DefeatChoice.EndRun).Accepted, Is.False);
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(oldId).Accepted, Is.False);
        }
    }
}
