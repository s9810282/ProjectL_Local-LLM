using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Fame;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class CombatStageRestartTests
    {
        [Test]
        public void LaterVisitRestoresItsOriginalOpeningAndPriorRunTotalsOnBothRetries()
        {
            var encounter = new RestartEncounter();
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, encounter, stages: new[]
            {
                new StageProgressData(1, 0, 0, 0, new[] { 2 }),
                new StageProgressData(2, 1101, 1, 0, new[] { 3 }),
                new StageProgressData(3, 1101, 2, 0, Array.Empty<int>())
            });
            var b = battle.Buffers;
            var combat = b.CombatStateReadSink;
            battle.Submit(battle.Attack(battle.Actor, battle.Character(EntityKey.Unit_Demon).Anchor.Value));
            battle.Submit(battle.EndPlayerTurn());
            battle.AdvanceToPlayerOrDay();
            battle.Submit(battle.Attack(battle.Actor, new CellCoord(1, 3)));
            battle.Core.BattleCompletion.EndBattle();
            Assert.That(b.StageProgressReadSink.IsCleared(1, 2), Is.True);
            Assert.That(b.RunProgressReadSink.EnemiesDefeated, Is.EqualTo(1));

            var currency = (ICurrencyBufferStore)b.CurrencyReadSink;
            currency.InstallAmount(currency.PrepareAmount(b.CurrencyReadSink.Amount, b.CurrencyReadSink.Amount - 4));
            var fame = (IFameBufferStore)b.FameReadSink;
            var mainId = b.CharacterReadSink.Owned.Single(c => c.Role == CharacterOwnershipRole.Main).Id;
            Assert.That(b.CharacterReadSink.TryGetMainState(mainId, out var main), Is.True);
            var characters = (ICharacterBufferStore)b.CharacterReadSink;
            characters.InstallChanges(characters.PrepareChanges(new CharacterChanges(Array.Empty<CharacterStateChange>(),
                new[] { new SoulCountChange(mainId, b.CharacterReadSink.GetSoulCount(mainId), 3) },
                new MainCharacterPersistentChange(mainId, main, main.WithCurrentHealth(4))), null));
            var grant = ItemInventoryCalculator.Grant(b.ItemInventoryReadSink.Current, new[] { encounter.Soup }, encounter.Soup.Key, 1);
            b.ItemInventoryWriteSink.PublishGrant(grant.Change);
            Assert.That(battle.Core.BattleEntry.EnterBattle(1, new StageNodeId(3)).Accepted, Is.True);

            // 두 번째 노드에 실제로 진입한 직후, 아무것도 배치하기 전의 조회값을 보관한다.
            var opening = combat.Current;
            var field = combat.SoulField;
            var orderedCharacters = b.CharacterReadSink.Characters.Select(c => c.ToFacts()).ToArray();
            var owned = b.CharacterReadSink.Owned.ToArray();
            var inventory = b.ItemInventoryReadSink.Current;
            var runId = b.RunProgressReadSink.RunId;
            int openingGold = b.CurrencyReadSink.Amount;
            int openingFame = b.FameReadSink.Amount;
            int openingEarned = b.FameReadSink.RunEarned;
            Assert.That(openingEarned, Is.Positive);
            Assert.That(battle.Main.Health.CurrentHealth, Is.EqualTo(4));
            Assert.That(b.CharacterReadSink.GetSoulCount(mainId), Is.EqualTo(3));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                battle.Deploy();
                battle.Submit(CombatViewCommandData.EquipItem(battle.Actor.EntityId, encounter.Soup.Key));
                battle.Submit(CombatViewCommandData.EnterCombat());
                battle.AdvanceToPlayerOrDay();
                var actor = battle.Actor;
                b.BattleWriteSink.Apply(new CharacterChanges(new[] { new CharacterStateChange(actor,
                    actor.WithHealth(new HealthStateSnapshot(1, actor.Health.MaxHealth))) }, Array.Empty<SoulCountChange>()));
                battle.Submit(battle.Attack(battle.Actor, battle.Character(EntityKey.Unit_Demon).Anchor.Value));
                Assert.That(battle.Actor.Items.EquippedItemKey, Is.Null);
                Assert.That(b.ItemInventoryReadSink.Current.GetCount(encounter.Soup.Key), Is.Zero);
                Assert.That(b.RunProgressReadSink.EnemiesDefeated, Is.EqualTo(2));
                Assert.That(b.CurrencyReadSink.Amount, Is.EqualTo(openingGold + 40));
                currency.InstallAmount(currency.PrepareAmount(b.CurrencyReadSink.Amount, b.CurrencyReadSink.Amount - 9));
                fame.InstallAmount(fame.PrepareAmount(openingFame, openingFame + 5));
                long oldId = combat.BattleInstanceId;
                long revision = b.CharacterReadSink.RosterRevision;
                b.CombatViewWriteSink.AcknowledgePresented(combat.LatestResultSequence);
                var result = battle.Core.BattleAttempt.RestartCurrentBattle(oldId);
                Assert.That(result.Accepted, Is.True);
                Assert.That(result.FailureReason, Is.EqualTo(BattleAttemptFailure.None));
                Assert.That(result.BattleInstanceId, Is.EqualTo(combat.BattleInstanceId).And.GreaterThan(oldId));
                Assert.That(b.CharacterReadSink.RosterRevision, Is.GreaterThan(revision));
                Assert.That(combat.Current.CommandState.SameValues(opening.CommandState), Is.True);
                Assert.That(combat.Current.DrawCursor, Is.EqualTo(opening.DrawCursor));
                Assert.That(combat.Current.DrawOrder, Is.EqualTo(opening.DrawOrder));
                Assert.That(combat.SoulField.SameValues(field), Is.True);
                Assert.That(b.CharacterReadSink.Characters.Select(c => c.EntityId), Is.EqualTo(orderedCharacters.Select(c => c.EntityId)));
                foreach (var c in orderedCharacters)
                    Assert.That(b.CharacterReadSink.TryGet(c.EntityId, out var restored) && c.SameValues(restored.ToFacts()), Is.True);
                foreach (var record in owned)
                    Assert.That(b.CharacterReadSink.TryGetOwned(record.Id, out var restored) && record.SameValues(restored), Is.True);
                Assert.That(b.CharacterReadSink.GetSoulCount(mainId), Is.EqualTo(3));
                Assert.That(b.CharacterReadSink.TryGetMainState(mainId, out var restoredMain) && restoredMain.CurrentHealth == 4, Is.True);
                Assert.That(b.ItemInventoryReadSink.Current.SameValues(inventory), Is.True);
                Assert.That((b.CurrencyReadSink.Amount, b.CurrencyReadSink.RunSpent, b.FameReadSink.Amount,
                    b.FameReadSink.RunEarned, b.RunProgressReadSink.EnemiesDefeated),
                    Is.EqualTo((openingGold, 4, openingFame, openingEarned, 1)));
                Assert.That(b.RunProgressReadSink.RunId, Is.EqualTo(runId));
                Assert.That(b.CurrentProgressReadSink.CurrentStage.NodeId, Is.EqualTo(3));
                Assert.That(b.StageProgressReadSink.IsCleared(1, 2), Is.True);
                Assert.That(b.StageProgressReadSink.IsCleared(1, 3), Is.False);
                Assert.That(b.RunDeckReadSink.TryGetCurrent(out var deck), Is.True);
                Assert.That(deck.OrderedIds, Is.EqualTo(opening.Membership.OrderedIds));
            }
            Assert.That(encounter.ReadCount, Is.EqualTo(2));
        }

        [Test]
        public void RestartCutsOffOldInputsWithoutChangingTheViewQueueOrReusingResultNumbers()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var b = battle.Buffers;
            var combat = b.CombatStateReadSink;
            long oldId = combat.BattleInstanceId;
            int sequence = combat.LatestResultSequence;
            b.CombatViewWriteSink.SetPreview(CombatViewPreviewData.MoveRange(battle.Actor.EntityId));
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.True);
            int queued = b.CombatViewWriteSink.Submit(CombatViewCommandData.PlaceMainCharacter(CellCoord.Zero, Rotation4.R0));
            int pendingPreview = b.CombatViewWriteSink.SetPreview(CombatViewPreviewData.MainCharacterPlacement(CellCoord.Zero, Rotation4.R0));
            var before = new CoreIntegrationSnapshot(b);
            var early = battle.Core.BattleAttempt.RestartCurrentBattle(oldId);
            Assert.That((early.Accepted, early.FailureReason, early.BattleInstanceId),
                Is.EqualTo((false, BattleAttemptFailure.PresentationPending, 0L)));
            Assert.That(battle.Core.BattleAttempt.ResolveOrdinaryDefeat(oldId, DefeatChoice.RestartStage).FailureReason,
                Is.EqualTo(BattleAttemptFailure.NoPendingDefeat));
            before.AssertUnchanged(b);
            b.CombatViewWriteSink.AcknowledgePresented(sequence);
            var originalQueue = b.CombatViewReadSink.Commands.ToArray();
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(oldId).Accepted, Is.True);
            Assert.That(combat.HandledCommandNumber, Is.EqualTo(queued));
            Assert.That(combat.AnsweredPreviewNumber, Is.EqualTo(pendingPreview));
            Assert.That(b.CombatViewReadSink.Commands, Is.EqualTo(originalQueue));
            Assert.That(b.CombatViewReadSink.HasPreview, Is.True);
            Assert.That(combat.LatestResultSequence, Is.EqualTo(sequence));
            Assert.That(combat.TryGetLatestPreview(out _), Is.False);
            Assert.That(b.CombatResultReadSink.TryGetLatest(out _), Is.False);
            Assert.That(b.CombatResultHistoryReadSink.Results, Is.Empty);
            var fresh = new CoreIntegrationSnapshot(b);
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(oldId).FailureReason, Is.EqualTo(BattleAttemptFailure.StaleBattle));
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.False);
            Assert.That(battle.Core.CombatPreview.ProcessLatestPreview(), Is.False);
            Assert.Throws<InvalidOperationException>(() => battle.Core.BattleEntry.EnterBattle(1, new StageNodeId(2)));
            fresh.AssertUnchanged(b);
            battle.Submit(CombatViewCommandData.PlaceMainCharacter(CellCoord.Zero, Rotation4.R0));
            Assert.That(combat.LatestResultSequence, Is.EqualTo(sequence + 1));
            Assert.That(battle.Core.CombatCommands.ProcessNextCommand(), Is.False);
        }

        [Test]
        public void ARunEndedOutsideTheLiveBattleCannotRestartThatAttempt()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config);
            var combat = battle.Buffers.CombatStateReadSink;
            battle.Buffers.CombatViewWriteSink.AcknowledgePresented(combat.LatestResultSequence);
            battle.EndRun();
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(combat.BattleInstanceId).FailureReason,
                Is.EqualTo(BattleAttemptFailure.RunEnded));
            before.AssertUnchanged(battle.Buffers);
        }

        [Test]
        public void EnemyDecisionPreparedForTheOldInstanceCannotPublishOnTheSameEnemyTurnAfterRestart()
        {
            using var preparation = new EnemyAdvancePreparationTests.Fixture();
            var battle = preparation.Source.Battle;
            var b = battle.Buffers;
            preparation.Ready();
            var combat = b.CombatStateReadSink;
            long turn = combat.Current.CommandState.Turn.ControllerTurnSequence;
            b.CombatViewWriteSink.AcknowledgePresented(combat.LatestResultSequence);
            Assert.That(battle.Core.BattleAttempt.RestartCurrentBattle(combat.BattleInstanceId).Accepted, Is.True);
            battle.Deploy();
            battle.Submit(CombatViewCommandData.EnterCombat());
            battle.AdvanceToPlayerOrDay();
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(combat.Current.CommandState.Turn.ControllerTurnSequence, Is.EqualTo(turn));
            var before = new CoreIntegrationSnapshot(b);
            Assert.That(preparation.Service.AdvancePreparedCombat(), Is.EqualTo(PreparedAdvanceResult.Stale));
            before.AssertUnchanged(b);
        }
    }

    internal sealed class RestartEncounter : IBattleInitializationSource
    {
        internal ItemDefinition Soup { get; } = new(8, new SoupItemSpec(100));
        internal ItemDefinition Chest { get; } = new(10, new TreasureChestItemSpec(100, 5, 1, 100, 0, new[] { 0, 0, 0, 1, 0 }));
        internal int ReadCount { get; private set; }

        public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
        {
            ReadCount++;
            var source = new ConfiguredMovementBattle.EncounterSource(new CellCoord(0, 3), terminalHeadquarters: true)
                .Read(database, chapterKey, stageKey);
            var units = source.Units.Select(s => s.Key == EntityKey.Unit_Demon
                ? new UnitSpec(s.Key, s.Role, s.FootprintWidth, s.FootprintHeight, s.FootprintLocalCells.ToArray(),
                    1, s.MoveMethod, 3, s.CategoryKey, 100, 0, s.Priority, s.Traits.ToArray(), s.OwnerEligibility,
                    s.Occlusion, s.Behavior, killReward: new UnitKillRewardSpec(40, 0)) : s).ToArray();
            var profiles = units.Select(u => new CombatAttackProfile(u, source.AttackProfiles.First().Method)).ToArray();
            return new BattleInitialization(source.Stage, source.MainAnchor, source.MainRotation, units,
                source.Structures, source.Categories, profiles, itemDefinitions: new[] { Soup, Chest }, clearRewards: source.ClearRewards);
        }
    }
}
