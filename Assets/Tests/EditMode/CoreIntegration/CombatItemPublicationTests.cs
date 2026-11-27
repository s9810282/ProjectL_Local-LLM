using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class CombatItemPublicationTests
    {
        private static readonly ItemDefinition[] Definitions =
        {
            new(1, new WhiskeyItemSpec(50, 10)), new(2, new LanternItemSpec(5))
        };

        [TestCase("Unchanged")]
        [TestCase("Inventory")]
        [TestCase("Slot")]
        [TestCase("Effect")]
        [TestCase("Random")]
        public void ChangedExpectedItemFacts_RejectBeforeInstallingAnyProposal(string changed)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new ItemSource());
            var b = battle.Buffers;
            Assert.That(battle.Character(EntityKey.Unit_Demon).Items.EquippedItemKey, Is.EqualTo(1));
            // 입력 원본 검사에 실제 아이템 변경 제안을 포함하도록 피격자의 랜턴 상태를 기존 거래로 준비한다.
            var player = battle.Actor;
            b.BattleWriteSink.Apply(new CharacterChanges(new[]
            {
                new CharacterStateChange(player, ItemCharacterChanges.WithItems(player,
                    new CharacterItemState(2, player.Items.Effects)))
            }, Array.Empty<SoulCountChange>()));
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(b.CombatStateReadSink.Current.CommandState.Turn.ControllerPhase, Is.EqualTo(CombatControllerPhase.Enemy));
            var enemy = battle.Character(EntityKey.Unit_Demon);
            var input = battle.Publication().EnemyStep();
            if (changed == "Random")
                input = input.WithWorld(input.State.With(itemRandomState: input.State.ItemRandomState + 1),
                    input.Characters, input.Main, input.SoulCounts, input.Souls, input.EnvironmentBindings);
            var proposal = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            Assert.That(proposal.Accepted, Is.True, proposal.Reason);
            Assert.That(proposal.Outcome.IsStageEnded, Is.False);
            Assert.That(proposal.Attack.Value.AttackerId, Is.EqualTo(enemy.EntityId));
            var proposedEnemy = proposal.Characters.Characters.Single(c => c.Final.EntityId == enemy.EntityId).Final;
            var proposedPlayer = proposal.Characters.Characters.Single(c => c.Final.EntityId == player.EntityId).Final;
            Assert.That(proposedEnemy.ActionUse, Is.EqualTo(UnitActionUse.Attacked));
            Assert.That(proposedEnemy.Items.Effects.Single().ItemKey, Is.EqualTo(2));
            Assert.That(proposedPlayer.Items.EquippedItemKey, Is.Null);
            Assert.That(proposedPlayer.Health.CurrentHealth, Is.LessThan(player.Health.CurrentHealth));

            string guard = null;
            if (changed == "Inventory")
            {
                var grant = ItemInventoryCalculator.Grant(b.ItemInventoryReadSink.Current, Definitions, 1, 1);
                Assert.That(grant.Accepted, Is.True, grant.Reason);
                b.ItemInventoryWriteSink.PublishGrant(grant.Change);
                guard = "아이템 재고의 기대값";
            }
            else if (changed == "Slot" || changed == "Effect")
            {
                var items = changed == "Slot" ? new CharacterItemState(2, enemy.Items.Effects)
                    : new CharacterItemState(enemy.Items.EquippedItemKey,
                        new[] { new ItemTemporaryEffect(2, ItemStatKind.PhysicalDefense, 3) });
                b.BattleWriteSink.Apply(new CharacterChanges(new[]
                {
                    new CharacterStateChange(enemy, ItemCharacterChanges.WithItems(enemy, items))
                }, Array.Empty<SoulCountChange>()));
                guard = "캐릭터 원본";
            }
            else if (changed == "Random")
            {
                guard = "전투 원본";
            }

            var before = new CoreIntegrationSnapshot(b);
            if (changed != "Unchanged")
            {
                Assert.That(Assert.Throws<InvalidOperationException>(() => b.BattleWriteSink.Apply(proposal)).Message, Does.Contain(guard));
                before.AssertUnchanged(b);
                return;
            }

            int sequence = b.CombatStateReadSink.LatestResultSequence;
            int handled = b.CombatStateReadSink.HandledCommandNumber;
            b.BattleWriteSink.Apply(proposal);
            Assert.That(battle.Character(EntityKey.Unit_Demon).SameValues(proposedEnemy), Is.True);
            Assert.That(battle.Actor.SameValues(proposedPlayer), Is.True);
            Assert.That(b.ItemInventoryReadSink.Current.SameValues(input.ItemInventory), Is.True);
            Assert.That(b.CombatStateReadSink.LatestResultSequence, Is.EqualTo(sequence + 1));
            Assert.That(b.CombatStateReadSink.HandledCommandNumber, Is.EqualTo(handled));
            Assert.That(b.CombatStateReadSink.Current.CommandState.ItemRandomState, Is.EqualTo(proposal.FinalState.ItemRandomState));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EnemyAttackPublishesCompletedItemAndItsActualTarget(bool soup)
        {
            using var fixture = new CoreAuthoringFixture();
            var row = (ConsumableItemData)CombatItemAuthoringTests.CreateSoup(fixture, 25).GetData();
            var item = soup ? new ItemDefinition(row.Key, row.Effect) : new ItemDefinition(3, new RopeItemSpec(1));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new ItemSource(item));
            var buffers = battle.Buffers;
            var enemy = battle.Character(EntityKey.Unit_Demon);
            var wounded = enemy.WithHealth(new HealthStateSnapshot(1, enemy.Health.MaxHealth));
            buffers.BattleWriteSink.Apply(new CharacterChanges(new[] { new CharacterStateChange(enemy, wounded) },
                Array.Empty<SoulCountChange>()));
            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            var victim = battle.Actor;
            Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var occurrence = result.Events.OfType<CombatItemEvent>().Single(e => e.Activated);
            Assert.That(occurrence.HolderId, Is.EqualTo(enemy.EntityId));
            Assert.That(occurrence.ItemKey, Is.EqualTo(item.Key));
            Assert.That(occurrence.Stage, Is.EqualTo(ItemEventStage.AttackCompleted));
            Assert.That(occurrence.ActivationKind, Is.EqualTo(soup ? ItemActivationKind.Healing : ItemActivationKind.Bind));
            Assert.That(occurrence.TargetId, Is.EqualTo(soup ? enemy.EntityId : victim.EntityId));
            var finalEnemy = battle.Character(EntityKey.Unit_Demon);
            Assert.That(finalEnemy.Items.EquippedItemKey, Is.Null);
            if (soup)
            {
                int loss = victim.Health.CurrentHealth - battle.Actor.Health.CurrentHealth;
                Assert.That(loss, Is.GreaterThanOrEqualTo(4));
                Assert.That(occurrence.AppliedMagnitude, Is.EqualTo(loss / 4));
                Assert.That(finalEnemy.Health.CurrentHealth, Is.EqualTo(1 + occurrence.AppliedMagnitude));
            }
            else
            {
                var bind = battle.Actor.StatusEffects.Entries.OfType<ActionRestrictionStatus>().Single(s => s.Key == StatusEffectKey.Bind);
                Assert.That(bind.RemainingAffectedSideTurnEnds, Is.EqualTo(1));
                Assert.That(bind.Origin?.DefinitionKey, Is.EqualTo(item.Key));
                Assert.That(occurrence.AppliedMagnitude, Is.EqualTo(1));
            }
        }

        [TestCase(0, ItemActivationKind.Healing, 5)]
        [TestCase(2, ItemActivationKind.BarrierGranted, 1)]
        [TestCase(3, ItemActivationKind.SelfDamage, 5)]
        public void TreasureChestPublishesTheSettledTurnEndOutcome(int selected, ItemActivationKind kind, int magnitude)
        {
            var weights = Enumerable.Range(0, 5).Select(i => i == selected ? 1 : 0).ToArray();
            var definition = new ItemDefinition(10, new TreasureChestItemSpec(100, 5, 1, 70, 0, weights));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new ItemSource(definition));
            var buffers = battle.Buffers;
            var actor = battle.Actor;
            var armed = actor.WithHealth(new HealthStateSnapshot(5, actor.Health.MaxHealth))
                .With(items: new CharacterItemState(definition.Key, actor.Items.Effects));
            buffers.BattleWriteSink.Apply(new CharacterChanges(new[] { new CharacterStateChange(actor, armed) },
                Array.Empty<SoulCountChange>()));

            battle.Submit(battle.EndPlayerTurn());

            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var item = result.Events.OfType<CombatItemEvent>().Single(e => e.Activated);
            Assert.That(item.HolderId, Is.EqualTo(actor.EntityId));
            Assert.That(item.ActivationKind, Is.EqualTo(kind));
            Assert.That(item.AppliedMagnitude, Is.EqualTo(magnitude));
            var final = battle.Actor;
            Assert.That(final.Items.EquippedItemKey, Is.Null);
            if (selected == 2)
                Assert.That(final.StatusEffects.Entries.OfType<BarrierChargeStatus>().Single().RemainingCharges, Is.EqualTo(1));
            else
                Assert.That(final.Health.CurrentHealth, Is.EqualTo(selected == 0 ? final.Health.MaxHealth : 0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IncomingItemPublishesConsumptionOnTheSameHit(bool coin)
        {
            ItemDefinition definition = coin
                ? new ItemDefinition(9, new LuckyCoinItemSpec(1))
                : new ItemDefinition(6, new LuckyHorseshoeItemSpec(100));
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new ItemSource(definition));
            var buffers = battle.Buffers;
            var enemy = battle.Character(EntityKey.Unit_Demon);
            var before = enemy.WithHealth(new HealthStateSnapshot(1, enemy.Health.MaxHealth));
            buffers.BattleWriteSink.Apply(new CharacterChanges(
                new[] { new CharacterStateChange(enemy, before) }, Array.Empty<SoulCountChange>()));

            battle.Submit(battle.Attack(battle.Actor, before.Anchor.Value));

            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var hit = result.Attack.Value.Hits.Span[0];
            var item = result.Events.OfType<CombatItemEvent>().Single();
            Assert.That(item.Consumed, Is.True);
            Assert.That(item.ItemKey, Is.EqualTo(definition.Key));
            Assert.That(item.TargetId, Is.EqualTo(enemy.EntityId));
            Assert.That(item.DamageKind, Is.EqualTo(CombatDamageKind.OrdinaryAttack));
            Assert.That(item.DamageOrigin, Is.SameAs(hit.Contacts.Single().Origin));
            Assert.That(item.AppliedMagnitude, coin ? Is.EqualTo(1) : Is.Positive);
            Assert.That(hit.DamageDealt, Is.Zero);
            Assert.That(result.Events.OfType<CombatCharacterEvent>().Any(e => e.Final.EntityId == enemy.EntityId), Is.False);
            var after = battle.Character(EntityKey.Unit_Demon);
            Assert.That(after.Health.CurrentHealth, Is.EqualTo(1));
            Assert.That(after.Items.EquippedItemKey, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SecondOpposingTurnEndPublishesBucketShieldOrRockfallBreak(bool rockfall)
        {
            const int bucket = 7;
            var definition = new ItemDefinition(bucket, new WaterBucketItemSpec(2, 50));
            var hazard = rockfall ? new RockfallGimmickSpec(cooldownControllerTurns: 2, warningControllerTurns: 1,
                minimumRockCount: 48, maximumRockCount: 48) : null;
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new ItemSource(definition, hazard));
            var buffers = battle.Buffers;
            var holder = battle.Character(EntityKey.Unit_Demon);

            battle.Submit(battle.EndPlayerTurn());
            Assert.That(battle.Character(EntityKey.Unit_Demon).Items.WaterBucketOpposingTurnEnds, Is.EqualTo(1));
            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var first), Is.True);
            Assert.That(first.Events.OfType<CombatItemEvent>(), Is.Empty);
            battle.AdvanceToPlayerOrDay();
            Assert.That(battle.Character(EntityKey.Unit_Demon).Items.WaterBucketOpposingTurnEnds, Is.EqualTo(1));

            battle.Submit(battle.EndPlayerTurn());

            Assert.That(buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
            var item = result.Events.OfType<CombatItemEvent>().Single(e => e.HolderId == holder.EntityId);
            var after = battle.Character(EntityKey.Unit_Demon);
            Assert.That(item.ItemKey, Is.EqualTo(bucket));
            Assert.That(after.Items.EquippedItemKey, Is.Null);
            Assert.That(after.Items.WaterBucketOpposingTurnEnds, Is.Zero);
            var shield = after.StatusEffects.Entries.OfType<ShieldStatus>().SingleOrDefault(s => s.Origin?.DefinitionKey == bucket);
            if (rockfall)
            {
                var impact = result.Events.OfType<CombatRockfallEvent>().Single(e => e.Step == RockfallGimmickStep.Impact);
                Assert.That(impact.RecipientIds, Does.Contain(holder.EntityId));
                Assert.That(item.Kind, Is.EqualTo(CombatEventKind.ItemDiscarded));
                Assert.That(item.Reason, Is.EqualTo(ItemEventReason.DamageTaken));
                Assert.That(item.Activated, Is.False);
                Assert.That(shield, Is.Null);
                return;
            }

            Assert.That(item.Consumed, Is.True);
            Assert.That(item.Stage, Is.EqualTo(ItemEventStage.FactionTurnEnd));
            Assert.That(item.ActivationKind, Is.EqualTo(ItemActivationKind.Shield));
            Assert.That(item.AppliedMagnitude, Is.EqualTo(holder.Health.MaxHealth / 2));
            Assert.That(shield, Is.Not.Null);
            Assert.That(shield.Origin?.Kind, Is.EqualTo(EffectOwnerKind.Item));
            Assert.That(shield.RemainingBudget, Is.EqualTo(item.AppliedMagnitude));
        }

        private sealed class ItemSource : IBattleInitializationSource
        {
            private readonly ItemDefinition[] _definitions;
            private readonly StageGimmickSpec[] _gimmicks;

            internal ItemSource(ItemDefinition item = null, StageGimmickSpec gimmick = null)
            {
                _definitions = item == null ? Definitions : new[] { item };
                _gimmicks = gimmick == null ? Array.Empty<StageGimmickSpec>() : new[] { gimmick };
            }

            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var source = new ConfiguredMovementBattle.EncounterSource().Read(database, chapterKey, stageKey);
                var stage = new StageConfig(8, 6, 8, 2, 3, 42,
                    new[] { new InitialEnemyPlacementSpec(EntityKey.Unit_Demon, new CellCoord(0, 3), Rotation4.R180, startingItemKey: _definitions[0].Key) },
                    Array.Empty<CellCoord>(), _gimmicks, source.Stage.InitialEnemyStructurePlacements.ToArray());
                return new BattleInitialization(stage, source.MainAnchor, source.MainRotation, source.Units,
                    source.Structures, source.Categories, source.AttackProfiles, itemDefinitions: _definitions, clearRewards: source.ClearRewards);
            }
        }
    }
}
