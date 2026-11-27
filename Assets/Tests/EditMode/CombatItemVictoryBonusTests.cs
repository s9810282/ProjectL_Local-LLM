using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Rewards;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class CombatItemVictoryBonusTests
    {
        private static readonly ItemDefinition Bag = new(5, new MoneyBagItemSpec(2));
        private static readonly ItemDefinition StrongBag = new(15, new MoneyBagItemSpec(3));
        private static readonly ItemDefinition Whiskey = new(1, new WhiskeyItemSpec(50, 10));

        [TestCase(CombatCommandKind.UnequipItem, 0)]
        [TestCase(CombatCommandKind.ReplaceItem, 1)]
        [TestCase(CombatCommandKind.ReplaceItem, 15)]
        public void LockedBagRejectsRemovalWithoutRefundOrSlotChange(CombatCommandKind kind, int key)
        {
            var equipped = DeploymentEquipment(EmptyActorSlot(Input(40, false)), CombatCommandKind.EquipItem, Bag.Key);
            var command = DeploymentInput(equipped, kind, key);
            var result = CombatCommandCalculator.Calculate(command, CombatItemDirectDamageTests.NoRules);
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reason, Is.EqualTo("MoneyBagLocked"));
            Assert.That(result.InventoryChange, Is.Null);
            Assert.That(result.Characters.Characters, Is.Empty);
            Assert.That(result.Events.OfType<CombatItemEvent>(), Is.Empty);
            Assert.That(command.Characters.Single(c => c.EntityId == command.ActorId).Items.MoneyBagKillGoldAtEquip, Is.EqualTo(40));
        }

        [Test]
        public void DeploymentReturnRefundsBagOnceAndRedeploymentLeavesTheSlotFree()
        {
            var equipped = DeploymentEquipment(EmptyActorSlot(Input(40, false)), CombatCommandKind.EquipItem, StrongBag.Key);
            var returned = CombatCommandCalculator.Calculate(equipped.WithIntent(CombatCommandKind.ReturnUnit,
                default, default, null, null), CombatItemDirectDamageTests.NoRules);
            Assert.That(returned.Accepted, Is.True, returned.Reason);
            Assert.That(returned.InventoryChange, Is.Not.Null);
            Assert.That(returned.InventoryChange.Final.GetCount(StrongBag.Key), Is.EqualTo(1));
            Assert.That(returned.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.ReturnedToHand));
            var hand = CombatCommandComposition.Project(returned);
            var holder = hand.Characters.Single(c => c.EntityId == equipped.ActorId);
            Assert.That(holder.Area, Is.EqualTo(CharacterRuntimeArea.Hand));
            Assert.That(holder.Items.EquippedItemKey, Is.Null);
            Assert.That(holder.Items.MoneyBagKillGoldAtEquip, Is.Zero);
            var placed = CombatCommandCalculator.Calculate(hand.WithIntent(CombatCommandKind.PlaceUnit,
                default, CellCoord.Zero, null, null), CombatItemDirectDamageTests.NoRules);
            Assert.That(placed.Accepted, Is.True, placed.Reason);
            var field = CombatCommandComposition.Project(placed);
            var items = field.Characters.Single(c => c.EntityId == equipped.ActorId).Items;
            Assert.That(items.EquippedItemKey, Is.Null);
            Assert.That(field.ItemInventory.GetCount(StrongBag.Key), Is.EqualTo(1));
            var whiskey = DeploymentEquipment(field, CombatCommandKind.EquipItem, Whiskey.Key);
            Assert.That(whiskey.Characters.Single(c => c.EntityId == equipped.ActorId).Items.EquippedItemKey, Is.EqualTo(Whiskey.Key));
            Assert.That(whiskey.ItemInventory.GetCount(StrongBag.Key), Is.EqualTo(1));
        }

        [TestCase(false, false, false, 0)]
        [TestCase(true, false, false, 0)]
        [TestCase(false, true, false, 80)]
        [TestCase(true, false, true, 40)]
        public void VictoryUsesFinalFieldPresenceBeforeSelectingThePayingBag(
            bool startsOnField, bool finishesOnField, bool mainHasBag, int expectedBonus)
        {
            var seed = Input(40, false, mainHasBag: mainHasBag);
            var actor = seed.Characters.Single(c => c.EntityId == seed.ActorId);
            var field = CombatItemDirectDamageTests.Equip(actor, actor.Health.CurrentHealth, StrongBag.Key);
            var hand = CombatPlacementCalculator.Location(field, CharacterRuntimeArea.Hand, 0, null, null);
            var input = CombatCommandTestData.With(seed, characters: seed.Characters.Select(c =>
                c.EntityId == actor.EntityId ? (startsOnField ? field : hand) : c).ToArray());
            var result = HeadquartersVictory(input, finishesOnField ? field : hand);
            Assert.That(result.RewardSettlement.ItemBonusGold, Is.EqualTo(expectedBonus));
            var payment = result.Events.OfType<CombatItemEvent>().SingleOrDefault(e => e.Stage == ItemEventStage.VictorySettlement);
            if (expectedBonus == 0)
                Assert.That(payment, Is.Null);
            else
                Assert.That(payment.HolderId, Is.EqualTo(finishesOnField ? actor.EntityId : new EntityId(10)));
            Assert.That(CombatRewardConsistency.Validate(result), Is.SameAs(result.RewardChange));
        }

        [TestCase(CombatCommandKind.EquipItem, 5, false, 80)]
        [TestCase(CombatCommandKind.ReplaceItem, 5, true, 120)]
        [TestCase(CombatCommandKind.ReplaceItem, 15, true, 160)]
        [TestCase(CombatCommandKind.UnequipItem, 5, false, 80)]
        public void DeploymentEquipmentCountsOnlyGoldSinceTheSelectedBagWasEquipped(
            CombatCommandKind kind, int key, bool mainHasBag, int expectedBonus)
        {
            var seed = Input(40, false, boss: 3, mainHasBag: mainHasBag);
            if (kind == CombatCommandKind.EquipItem)
                seed = EmptyActorSlot(seed);
            else if (kind == CombatCommandKind.UnequipItem || key != Bag.Key)
                seed = CombatCommandTestData.With(seed, characters: seed.Characters.Select(c => c.EntityId == seed.ActorId
                    ? CombatItemDirectDamageTests.Equip(c, c.Health.CurrentHealth, Whiskey.Key) : c).ToArray());

            var equipped = DeploymentEquipment(seed, kind, key);
            if (kind == CombatCommandKind.UnequipItem)
                equipped = DeploymentEquipment(equipped, CombatCommandKind.EquipItem, key);
            var attack = CombatCommandTestData.With(seed, characters: equipped.Characters.ToArray());
            var first = CombatCommandCalculator.Calculate(attack, CombatItemDirectDamageTests.NoRules);
            var winning = CombatCommandTestData.Reaction(CombatCommandComposition.Intent(CombatCommandComposition.Project(first),
                CombatCommandKind.Attack, AttackAim.ForCell(new CellCoord(4, 4))), CombatItemDirectDamageTests.NoRules);
            var merged = CombatCommandComposition.Merge(attack, new[] { first, winning });

            Assert.That(merged.FinalState.Rewards.KillGoldEarned, Is.EqualTo(120));
            Assert.That(merged.RewardSettlement.ItemBonusGold, Is.EqualTo(expectedBonus));
            Assert.That(merged.RewardChange.FinalGold - attack.GoldBalance, Is.EqualTo(80 + expectedBonus));
            Assert.That(merged.Events.OfType<CombatItemEvent>().Single(e => e.Stage == ItemEventStage.VictorySettlement).HolderId,
                Is.EqualTo(attack.ActorId));
            Assert.That(CombatRewardConsistency.Validate(merged), Is.SameAs(merged.RewardChange));
        }

        [Test]
        public void EqualMultipliersPreferTheSurvivorWhoCarriedTheBagForMoreKills()
        {
            var seed = Input(40, false, mainHasBag: true);
            var equipped = DeploymentEquipment(EmptyActorSlot(seed), CombatCommandKind.EquipItem, Bag.Key);
            var result = HeadquartersVictory(CombatCommandTestData.With(seed, characters: equipped.Characters.ToArray()));
            Assert.That(result.RewardSettlement.ItemBonusGold, Is.EqualTo(40));
            var payout = result.Events.OfType<CombatItemEvent>().Single(e => e.Stage == ItemEventStage.VictorySettlement);
            Assert.That(payout.HolderId, Is.EqualTo(new EntityId(10)));
            Assert.That(CombatRewardConsistency.Validate(result), Is.SameAs(result.RewardChange));
        }

        [Test]
        public void HeadquartersVictoryWithoutPostEquipKillsPaysNoBagBonus()
        {
            var seed = Input(40, false);
            var equipped = DeploymentEquipment(EmptyActorSlot(seed), CombatCommandKind.EquipItem, Bag.Key);
            var result = HeadquartersVictory(CombatCommandTestData.With(seed, characters: equipped.Characters.ToArray()));
            Assert.That(result.RewardSettlement.ItemBonusGold, Is.Zero);
            Assert.That(result.Events.OfType<CombatItemEvent>().Any(e => e.Stage == ItemEventStage.VictorySettlement), Is.False);
            Assert.That(CombatRewardConsistency.Validate(result), Is.Null);
        }

        private static CombatCommandInput EmptyActorSlot(CombatCommandInput seed) =>
            CombatCommandTestData.With(seed, characters: seed.Characters.Select(c => c.EntityId == seed.ActorId
                ? c.With(items: CharacterItemState.Empty) : c).ToArray());

        private static CombatCommandInput DeploymentEquipment(CombatCommandInput seed, CombatCommandKind kind, int key)
        {
            var result = ItemEquipmentCalculator.Calculate(DeploymentInput(seed, kind, key));
            Assert.That(result.Accepted, Is.True, result.Reason);
            return CombatCommandComposition.Project(result);
        }

        private static CombatCommandInput DeploymentInput(CombatCommandInput seed, CombatCommandKind kind, int key)
        {
            var state = seed.State.With(phase: CombatFlowPhase.PlayerInput, turn: new CombatTurnFacts(StagePhase.Deployment));
            return new CombatCommandInput(seed.Number, kind, seed.ActorId, default, state, seed.Characters, seed.Profiles,
                seed.Main, seed.Owned, seed.SoulCounts, seed.Souls, seed.Artifacts, battle: seed.Battle,
                itemDefinitions: seed.ItemDefinitions, itemKey: kind == CombatCommandKind.UnequipItem ? null : key,
                itemInventory: seed.ItemInventory,
                goldBalance: seed.GoldBalance, fameBalance: seed.FameBalance,
                battleInstanceId: seed.BattleInstanceId, expectedBattleInstanceId: seed.ExpectedBattleInstanceId,
                expectedControllerTurnSequence: state.Turn.ControllerTurnSequence);
        }

        [Test]
        public void WinningBossKillAddsItsBaseGoldAndAppliesTheTeamBonusOnceInComposition()
        {
            var input = Input(earned: 0, clear: true, boss: 3, mainHasBag: true);
            var first = CombatCommandCalculator.Calculate(input, CombatItemDirectDamageTests.NoRules);
            Assert.That(first.Outcome.Outcome, Is.EqualTo(StageOutcome.InProgress));
            Assert.That(first.RewardSettlement.ItemBonusGold, Is.Zero);
            Assert.That(first.RewardChange.FinalGold - input.GoldBalance, Is.EqualTo(40));

            var current = CombatCommandComposition.Project(first);
            var winning = CombatCommandTestData.Reaction(CombatCommandComposition.Intent(current,
                CombatCommandKind.Attack, AttackAim.ForCell(new CellCoord(4, 4))), CombatItemDirectDamageTests.NoRules);

            Assert.That(winning.Outcome.Reason, Is.EqualTo(StageOutcomeReason.DesignatedBossDefeated));
            Assert.That(winning.RewardSettlement.KillGold, Is.EqualTo(40));
            Assert.That(winning.RewardSettlement.ItemBonusGold, Is.EqualTo(80));
            Assert.That(winning.RewardChange.FinalGold - current.GoldBalance, Is.EqualTo(220));

            var merged = CombatCommandComposition.Merge(input, new[] { first, winning });
            var receipt = BattleRewardReceiptCalculator.Create(merged, 1, 0);
            var progress = ChapterProgressionResult.FinishStage(1, new StageNodeId(1), new StageKey(1), true);
            var completed = merged.WithCompletion(new BattleCompletionChanges(merged.Characters, merged.Outcome, progress, receipt));
            Assert.That(CombatRewardConsistency.Validate(completed), Is.SameAs(merged.RewardChange));
            Assert.That(merged.RewardSettlement.ItemBonusGold, Is.EqualTo(80));
            Assert.That(merged.RewardChange.FinalGold - input.GoldBalance, Is.EqualTo(260));
            Assert.That(receipt.KillGoldEarned, Is.EqualTo(80));
            Assert.That(receipt.ItemBonusGold, Is.EqualTo(80));
            Assert.That(receipt.TotalGoldEarned, Is.EqualTo(260));
            Assert.That(merged.Events.OfType<CombatItemEvent>().Count(item => item.Stage == ItemEventStage.VictorySettlement), Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => CombatCommandComposition.Merge(input, new[] { first, winning, winning }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DestroyingHeadquartersUsesEarlierKillGoldEvenWithoutNewKills(bool clear)
        {
            var result = HeadquartersVictory(Input(40, clear));
            Assert.That(result.RewardSettlement.KillGold, Is.Zero);
            Assert.That(result.FinalState.Rewards.KillGoldEarned, Is.EqualTo(40));
            Assert.That(result.RewardSettlement.ItemBonusGold, Is.EqualTo(40));
            Assert.That(result.RewardChange.FinalGold - result.RewardChange.ExpectedGold, Is.EqualTo(clear ? 140 : 40));
            Assert.That(result.RewardSettlement.HasClearReward, Is.EqualTo(clear));
            if (!clear)
            {
                Assert.That(result.Completion?.Rewards, Is.Null);
                Assert.That(CombatRewardConsistency.Validate(result), Is.SameAs(result.RewardChange));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeadHolderOnVictoryOrLivingHolderOnDefeatPaysNoBonus(bool defeat)
        {
            var input = Input(40, false);
            var holder = input.Characters.Single(c => c.EntityId.Value == (defeat ? 10 : 1));
            var dead = CombatCommandCalculator.Hurt(holder, holder.Health.CurrentHealth);
            var result = defeat ? IntimidationScheduleTests.Finish(input, dead) : HeadquartersVictory(input, dead);
            Assert.That(result.Outcome.Outcome, Is.EqualTo(defeat ? StageOutcome.Defeat : StageOutcome.Victory));
            Assert.That(result.RewardSettlement.ItemBonusGold, Is.Zero);
            Assert.That(result.RewardChange, Is.Null);
            Assert.That(result.Events.OfType<CombatItemEvent>().Any(item => item.Stage == ItemEventStage.VictorySettlement), Is.False);
        }

        [Test]
        public void AbandoningClearsTheMainBagWithoutReward()
        {
            var input = Input(40, false, mainHasBag: true);
            var main = input.Characters.Single(c => c.EntityId.Value == 10);
            var completion = new BattleCompletionCalculator(default).Abandon(main, input.Main,
                ChapterProgressionResult.Defeat(1, new StageNodeId(2), new StageKey(10)));
            Assert.That(completion.Outcome.Reason, Is.EqualTo(StageOutcomeReason.VoluntaryAbandonment));
            Assert.That(completion.Rewards, Is.Null);
            Assert.That(completion.Characters.Characters.Single().Final.Items.EquippedItemKey, Is.Null);
        }

        private static CombatCommandInput Input(int earned, bool clear, int? boss = null, bool mainHasBag = false)
        {
            var seed = CombatKillRewardTests.Input(new UnitKillRewardSpec(40, 0));
            var rewards = new CombatRewardFacts(true, seed.Owned.Select(c => c.Id).ToArray(), earned);
            var state = new CombatCommandState(seed.State.BoardWidth, seed.State.BoardHeight, seed.State.Phase,
                seed.State.Structures, seed.State.Turn,
                objective: boss.HasValue ? BattleObjective.DesignatedBoss(new EntityId(boss.Value)) : seed.State.Objective,
                rewards: rewards);
            var characters = seed.Characters.Select(c => c.EntityId == seed.ActorId || mainHasBag && c.EntityId.Value == 10
                ? CombatItemDirectDamageTests.Equip(c, c.Health.CurrentHealth, Bag.Key) : c).ToArray();
            return new CombatCommandInput(seed.Number, seed.Kind, seed.ActorId, seed.Aim, state, characters, seed.Profiles,
                seed.Main, seed.Owned, seed.SoulCounts, seed.Souls, seed.Artifacts,
                battle: new CombatBattleFacts(10, 37, 1, 0, Array.Empty<CharacterInstanceId>(), 0,
                    clearRewards: clear ? new StageClearRewardSpec(100, 0, 0) : null),
                itemDefinitions: new[] { Bag, StrongBag, Whiskey },
                itemInventory: new ItemInventorySnapshot(new Dictionary<int, int> { [Bag.Key] = 1, [StrongBag.Key] = 1, [Whiskey.Key] = 1 }),
                goldBalance: 7 + earned, fameBalance: 0,
                battleInstanceId: seed.BattleInstanceId, expectedBattleInstanceId: seed.ExpectedBattleInstanceId,
                expectedControllerTurnSequence: seed.ExpectedControllerTurnSequence);
        }

        private static CombatCommandTransition HeadquartersVictory(CombatCommandInput input, CharacterCombatFacts changed = null)
        {
            var cell = new CellCoord(7, 0);
            var destroyed = new StructureCombatFacts(new EntityId(20), new StructureSpec(EntityKey.Structure_Headquarters,
                1, 1, new[] { CellCoord.Zero }, 100, false, 0), new HealthStateSnapshot(0, 100), cell, Rotation4.R0, new[] { cell });
            var state = input.State.With(structures: new[] { destroyed });
            return IntimidationScheduleTests.Finish(CombatCommandTestData.With(input, state: state),
                changed ?? input.Characters[0]);
        }
    }
}
