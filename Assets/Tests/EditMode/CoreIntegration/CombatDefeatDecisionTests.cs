using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Enhancements;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class CombatDefeatDecisionTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void LethalEnemyStepPublishesOnceAndOnlyChoiceCapableRuntimesDeferSettlement(bool canChoose)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new CombatCompletionPublicationTests.LethalEnemySource(), configureOwned: SeedPreviousSummary,
                allowOrdinaryDefeatChoice: canChoose);
            var b = battle.Buffers;
            var combat = b.CombatStateReadSink;
            long id = combat.BattleInstanceId;
            var previous = b.RunProgressReadSink.LastSummary;
            Assert.That(previous.RunId, Is.Not.EqualTo(b.RunProgressReadSink.RunId));
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            int sequence = combat.LatestResultSequence + 1;
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(b.CombatResultReadSink.TryGetLatest(out var final), Is.True);
            Assert.That(final.Outcome.Value.Outcome, Is.EqualTo(StageOutcome.Defeat));
            Assert.That(final.Attack.HasValue, Is.True);
            Assert.That(final.Sequence, Is.EqualTo(sequence));
            if (!canChoose)
            {
                Assert.That(combat.PendingDefeat, Is.Null);
                Assert.That(combat.Completion.Outcome.Outcome, Is.EqualTo(StageOutcome.Defeat));
                Assert.That(b.RunProgressReadSink.LastSummary.RunId, Is.EqualTo(b.RunProgressReadSink.RunId));
                Assert.That(b.RunProgressReadSink.Outcome, Is.EqualTo(RunOutcome.Defeat));
                return;
            }

            var pending = combat.PendingDefeat;
            Assert.That(pending, Is.Not.Null);
            Assert.That((pending.BattleInstanceId, pending.ChapterKey, pending.NodeId.Value, pending.StageKey.Value),
                Is.EqualTo((id, 1, 2, 1101)));
            Assert.That((pending.FinalResultSequence, pending.Outcome, pending.Reason),
                Is.EqualTo((sequence, StageOutcome.Defeat, final.Outcome.Value.Reason)));
            Assert.That(combat.HasBattle, Is.True);
            Assert.That(combat.Completion, Is.Null);
            Assert.That(b.RunProgressReadSink.Outcome, Is.EqualTo(RunOutcome.InProgress));
            Assert.That(b.RunProgressReadSink.Completion, Is.Null);
            Assert.That(b.RunProgressReadSink.LastSummary, Is.SameAs(previous));
            b.CombatViewWriteSink.Submit(CombatViewCommandData.EnterCombat());
            b.CombatViewWriteSink.SetPreview(CombatViewPreviewData.MoveRange(battle.Actor.EntityId));
            var before = new CoreIntegrationSnapshot(b);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.RestartStage).Accepted, Is.False);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.EndRun).Accepted, Is.False);
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.False);
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.False);
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.False);
            Assert.That(battle.Core.BattleCompletion.AbandonBattle(), Is.EqualTo(BattleAbandonResult.DefeatDecisionPending));
            Assert.That(battle.Core.Characters.AcquireSub(EntityKey.Unit_Cowboy).FailureReason,
                Is.EqualTo(RosterAcquireFailureReason.DefeatDecisionPending));
            Assert.That(b.CharacterWriteSink.Acquire(new[] {
                new RosterAcquireRequest(EntityKey.Unit_Cowboy, CharacterOwnershipRole.Sub)
            }).FailureReason, Is.EqualTo(RosterAcquireFailureReason.DefeatDecisionPending));
            Assert.Throws<InvalidOperationException>(() => battle.Core.BattleCompletion.EndBattle());
            Assert.Throws<InvalidOperationException>(() => b.BattleWriteSink.EndBattle());
            Assert.Throws<InvalidOperationException>(() => b.BattleWriteSink.Apply(
                new CharacterChanges(Array.Empty<CharacterStateChange>(), Array.Empty<SoulCountChange>())));
            before.AssertUnchanged(b);
            b.CombatViewWriteSink.AcknowledgePresented(sequence);
            var afterPlayback = new CoreIntegrationSnapshot(b);
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(id).FailureReason, Is.EqualTo(BattleAttemptFailure.DefeatDecisionRequired));
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id + 1, DefeatChoice.EndRun).FailureReason,
                Is.EqualTo(BattleAttemptFailure.StaleBattle));
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id, (DefeatChoice)99).FailureReason,
                Is.EqualTo(BattleAttemptFailure.InvalidChoice));
            afterPlayback.AssertUnchanged(b);
            Assert.That(combat.PendingDefeat, Is.SameAs(pending));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RestartingAfterAnItemEndsTheTurnRestoresItsInventoryAndDiscardsTheLostAttemptsKill(bool finalStage)
        {
            var encounter = new RestartEncounter();
            var database = new CoreIntegrationTestData(ConfiguredMovementBattle.Config);
            var role = finalStage ? StageMapRole.Boss : StageMapRole.Regular;
            database.SetStage(new StageRootData(1101, 1, role, database.Stage.StageData));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, encounter,
                database: database, enterCombat: false, configureOwned: buffers =>
                {
                    var grant = ItemInventoryCalculator.Grant(buffers.ItemInventoryReadSink.Current,
                        new[] { encounter.Chest }, encounter.Chest.Key, 1);
                    buffers.ItemInventoryWriteSink.PublishGrant(grant.Change);
                }, allowOrdinaryDefeatChoice: true, stages: new[]
                {
                    new StageProgressData(1, 0, 0, 0, new[] { 2 }),
                    new StageProgressData(2, 1101, 1, 0, Array.Empty<int>(), stageType: StageType.Combat, mapRole: role)
                });
            var b = battle.Buffers;
            var combat = b.CombatStateReadSink;
            long failedId = combat.BattleInstanceId;
            uint openingRandom = combat.Current.CommandState.ItemRandomState;
            battle.Submit(CombatViewCommandData.EquipItem(battle.Main.EntityId, encounter.Chest.Key));
            battle.Submit(CombatViewCommandData.EnterCombat());
            battle.AdvanceToPlayerOrDay();
            battle.Submit(battle.Attack(battle.Actor, battle.Character(EntityKey.Unit_Demon).Anchor.Value));
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(b.CombatResultReadSink.TryGetLatest(out var loss), Is.True);
            Assert.That(loss.Kind, Is.EqualTo(CombatProcessingKind.Command));
            Assert.That(loss.Events.OfType<CombatItemEvent>().Single(e => e.Activated).ItemKey, Is.EqualTo(encounter.Chest.Key));
            Assert.That(combat.PendingDefeat.Reason, Is.EqualTo(StageOutcomeReason.PlayerMainCharacterDied));
            Assert.That(combat.Current.CommandState.ItemRandomState, Is.Not.EqualTo(openingRandom));
            Assert.That(b.RunProgressReadSink.EnemiesDefeated, Is.EqualTo(1));
            Assert.That(b.CurrencyReadSink.Amount, Is.EqualTo(40));
            Assert.That(b.ItemInventoryReadSink.Current.GetCount(encounter.Chest.Key), Is.Zero);
            Assert.That(b.TryReadPendingDefeatStatistics(failedId, out var statistics), Is.True);
            Assert.That(statistics, Is.EqualTo((0, 0, 1)));
            Assert.That(b.TryReadPendingDefeatStatistics(failedId + 1, out _), Is.False);
            b.CombatViewWriteSink.AcknowledgePresented(loss.Sequence);
            var restart = battle.Core.BattleAttempt.ResolveOrdinaryDefeat(failedId, DefeatChoice.RestartStage);
            Assert.That(restart.Accepted, Is.True);
            Assert.That(restart.BattleInstanceId, Is.GreaterThan(failedId));
            Assert.That(combat.Current.CommandState.ItemRandomState, Is.EqualTo(openingRandom));
            Assert.That(combat.PendingDefeat, Is.Null);
            Assert.That(b.TryReadPendingDefeatStatistics(failedId, out _), Is.False);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(failedId, DefeatChoice.EndRun).Accepted, Is.False);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(failedId, DefeatChoice.RestartStage).Accepted, Is.False);
            Assert.That(b.ItemInventoryReadSink.Current.GetCount(encounter.Chest.Key), Is.EqualTo(1));
            Assert.That(b.CurrencyReadSink.Amount, Is.Zero);
            Assert.That(b.RunProgressReadSink.EnemiesDefeated, Is.Zero);
            Assert.That(battle.Main.Health.IsDead, Is.False);
            battle.Deploy();
            battle.Submit(CombatViewCommandData.EnterCombat());
            battle.AdvanceToPlayerOrDay();
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(1, 3)));
            Assert.That(combat.PendingDefeat, Is.Null);
            Assert.That(combat.Completion.Outcome.Outcome, Is.EqualTo(StageOutcome.Victory));
            Assert.That(b.CurrencyReadSink.Amount, Is.EqualTo(7));
            Assert.That(b.RunProgressReadSink.EnemiesDefeated, Is.Zero);
            battle.Core.BattleCompletion.EndBattle();
            if (finalStage)
                Assert.That(battle.Core.ChapterProgression.CompleteChapter(1, new StageNodeId(2)).Accepted, Is.True);
            Assert.That(b.RunProgressReadSink.Outcome, Is.EqualTo(finalStage ? RunOutcome.Victory : RunOutcome.InProgress));
        }

        [Test]
        public void EndRunAfterALossOnTheSecondAttemptCommitsOnceWithoutReplayingTheFinalAction()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config,
                new CombatCompletionPublicationTests.LethalEnemySource(), configureOwned: SeedPreviousSummary,
                allowOrdinaryDefeatChoice: true);
            var b = battle.Buffers;
            var combat = b.CombatStateReadSink;
            var previous = b.RunProgressReadSink.LastSummary;
            LoseToEnemy();
            long firstId = combat.BattleInstanceId;
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(firstId, DefeatChoice.RestartStage).Accepted, Is.True);
            battle.Deploy();
            battle.Submit(CombatViewCommandData.EnterCombat());
            battle.AdvanceToPlayerOrDay();
            // 해제 주체와 시점을 확인하기 위해 기존 성장 원본에 전투 종료 전 제안을 남긴다.
            var growth = (ITraitGrowthStateStore)b.TraitGrowthStateReadSink;
            var offer = growth.PublishOffer(b.RunProgressReadSink.RunId, battle.Actor.OwnedId.Value, 10, TraitGrowthKind.Acquire,
                new[] { new TraitGrowthChoice(TraitKey.SoloAction, TraitGrowthKind.Acquire, "solo", "normal"),
                    new TraitGrowthChoice(TraitKey.HuntersMark, TraitGrowthKind.Acquire, "mark", "normal"),
                    new TraitGrowthChoice(TraitKey.TrackingShot, TraitGrowthKind.Acquire, "tracking", "normal") });
            LoseToEnemy();
            long id = combat.BattleInstanceId;
            var terminal = b.CombatResultHistoryReadSink.Results.Last();
            var terminalFacts = b.CharacterReadSink.Characters.Select(c => c.ToFacts()).ToArray();
            var soulCounts = b.CharacterReadSink.Owned.Select(c => b.CharacterReadSink.GetSoulCount(c.Id)).ToArray();
            Assert.That(b.TraitGrowthStateReadSink.ActiveOffer, Is.SameAs(offer));
            Assert.That(b.RunProgressReadSink.LastSummary, Is.SameAs(previous));
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(firstId, DefeatChoice.EndRun).Accepted, Is.False);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.EndRun).Accepted, Is.True);
            Assert.That(combat.PendingDefeat, Is.Null);
            Assert.That(combat.Completion.Outcome.Outcome, Is.EqualTo(StageOutcome.Defeat));
            Assert.That(b.TraitGrowthStateReadSink.ActiveOffer, Is.Null);
            Assert.That(combat.HasBattle, Is.True);
            Assert.That(combat.LatestResultSequence, Is.EqualTo(terminal.Sequence));
            Assert.That(b.CombatResultReadSink.TryGetLatest(out var stillFinal) && ReferenceEquals(terminal, stillFinal), Is.True);
            foreach (var c in terminalFacts)
                Assert.That(b.CharacterReadSink.TryGet(c.EntityId, out var current) && c.SameValues(current.ToFacts()), Is.True);
            Assert.That(b.CharacterReadSink.Owned.Select(c => b.CharacterReadSink.GetSoulCount(c.Id)), Is.EqualTo(soulCounts));
            var summary = b.RunProgressReadSink.LastSummary;
            Assert.That(summary.Completion, Is.SameAs(b.RunProgressReadSink.Completion));
            Assert.That((summary.RunId, summary.Outcome, summary.GoldSpent, summary.FameEarned, summary.EnemiesDefeated),
                Is.EqualTo((b.RunProgressReadSink.RunId, RunOutcome.Defeat, b.CurrencyReadSink.RunSpent,
                    b.FameReadSink.RunEarned, b.RunProgressReadSink.EnemiesDefeated)));
            var committed = new CoreIntegrationSnapshot(b);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.RestartStage).Accepted, Is.False);
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(id, DefeatChoice.EndRun).FailureReason,
                Is.EqualTo(BattleAttemptFailure.AlreadyCompleted));
            committed.AssertUnchanged(b);
            battle.Core.BattleCompletion.EndBattle();
            Assert.That(combat.HasBattle, Is.False);
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(id).FailureReason, Is.EqualTo(BattleAttemptFailure.NoBattle));
            Assert.That(b.RunProgressReadSink.LastSummary, Is.SameAs(summary));

            void LoseToEnemy()
            {
                battle.Submit(battle.EndPlayerTurn());
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                Assert.That(combat.PendingDefeat, Is.Not.Null);
                b.CombatViewWriteSink.AcknowledgePresented(combat.PendingDefeat.FinalResultSequence);
            }
        }

        [Test]
        public void ExplicitAbandonmentEndsAChoiceCapableRunImmediately()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, allowOrdinaryDefeatChoice: true);
            var b = battle.Buffers;
            Assert.That(battle.Core.BattleCompletion.AbandonBattle(), Is.EqualTo(BattleAbandonResult.Abandoned));
            Assert.That(b.CombatStateReadSink.PendingDefeat, Is.Null);
            Assert.That(b.CombatStateReadSink.Completion.Outcome.Reason, Is.EqualTo(StageOutcomeReason.VoluntaryAbandonment));
            Assert.That(b.RunProgressReadSink.Outcome, Is.EqualTo(RunOutcome.Defeat));
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(b.CombatStateReadSink.BattleInstanceId).Accepted, Is.False);
        }

        private static void SeedPreviousSummary(IBufferQuery buffers)
        {
            var run = (IRunProgressBufferStore)buffers.RunProgressReadSink;
            var current = run.RunId;
            run.InstallRunId(new RunId(new Guid("0382a390-cd44-47b0-9fb3-751ac218ac67")));
            run.InstallCompletion(run.PrepareCompletion(new RunCompletionReceipt(RunOutcome.Defeat,
                1, new StageNodeId(2), new StageKey(1101))), 14, 23);
            run.Reset();
            run.InstallRunId(current);
        }
    }
}
