using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using static ProjectL.Tests.Core.CombatItemDirectDamageTests;

namespace ProjectL.Tests.Core
{
    public sealed class CombatItemIncomingDamageTests
    {
        private const int Horseshoe = 71;
        private const int Coin = 72;
        private static readonly EntityId AttackerId = new EntityId(1);
        private static readonly EntityId HolderId = new EntityId(2);
        private static readonly ItemDefinition[] Definitions =
        {
            new ItemDefinition(Horseshoe, new LuckyHorseshoeItemSpec(100)),
            new ItemDefinition(Coin, new LuckyCoinItemSpec(1))
        };

        [TestCase(Horseshoe, 100, 0, 20)]
        [TestCase(Coin, 5, 4, 1)]
        public void Equipment_IsSpentOnOnlyTheFirstQualifyingIndependentHit(
            int key, int hp, int firstLoss, int secondLoss)
        {
            var damage = Damage(key, hp);
            var first = Apply(damage, 20);
            var second = Apply(damage, 20, group: 2);

            Assert.That(first.ActualHealthLoss, Is.EqualTo(firstLoss));
            Assert.That(first.After.Items.EquippedItemKey, Is.Null);
            Assert.That(second.ActualHealthLoss, Is.EqualTo(secondLoss));
            Assert.That(damage.Events.OfType<CombatItemEvent>().Count(e => e.Consumed), Is.EqualTo(1));
        }

        [TestCase(Horseshoe, 20, 0)]
        [TestCase(Coin, 5, 4)]
        public void Badge_ProtectsItsWholeGroupBeforeEquippedItemIsConsidered(int key, int hp, int nextLoss)
        {
            var damage = Damage(key, hp);
            damage.Characters[HolderId] = HeldEnvironmentEffects.AcquireBadge(damage.Characters[HolderId], 41);
            var groups = new CommandAttackGroups();
            Assert.That(Apply(damage, 0, groups: groups).ActualHealthLoss, Is.Zero);
            Assert.That(Apply(damage, 20, groups: groups).ActualHealthLoss, Is.Zero);
            Assert.That(damage.Characters[HolderId].HeldEnvironment.BadgeAvailable, Is.False);
            Assert.That(damage.Characters[HolderId].Items.EquippedItemKey, Is.EqualTo(key));
            Assert.That(damage.Events.OfType<CombatHeldEnvironmentEvent>().Count(), Is.EqualTo(1));
            Assert.That(damage.Events.OfType<CombatItemEvent>(), Is.Empty);

            Assert.That(Apply(damage, 20, group: groups.Next(), groups: groups).ActualHealthLoss, Is.EqualTo(nextLoss));
            Assert.That(damage.Characters[HolderId].Items.EquippedItemKey, Is.Null);
        }

        [Test]
        public void Horseshoe_ZeroDamageWithoutBadgePreservesTheSlot()
        {
            var damage = Damage(Horseshoe, 100);
            var outcome = Apply(damage, 0);

            Assert.That(outcome.ActualHealthLoss, Is.Zero);
            Assert.That(outcome.After.Items.EquippedItemKey, Is.EqualTo(Horseshoe));
            Assert.That(damage.Events.OfType<CombatItemEvent>(), Is.Empty);
        }

        [Test]
        public void Horseshoe_MitigatesBeforeSpendingAnyShield()
        {
            var damage = Damage(Horseshoe, 5);
            AddShield(damage, 20);

            var outcome = Apply(damage, 20);

            Assert.That(outcome.ActualHealthLoss, Is.Zero);
            Assert.That(outcome.After.TraitEffects.ActiveShieldTotal, Is.EqualTo(20));
            AssertActivation(damage.Events, Horseshoe, HolderId, CombatDamageKind.OrdinaryAttack, 20);
        }

        [Test]
        public void Horseshoe_UsesConfiguredReductionWithTheExistingRoundingRule()
        {
            var damage = Damage(Horseshoe, 100, new ItemDefinition(Horseshoe, new LuckyHorseshoeItemSpec(30)));

            Assert.That(Apply(damage, 7).ActualHealthLoss, Is.EqualTo(4));
            AssertActivation(damage.Events, Horseshoe, HolderId, CombatDamageKind.OrdinaryAttack, 3);
        }

        [TestCase(20, 5)]
        [TestCase(16, 1)]
        public void Coin_ShieldCanReduceAHitBelowLethalBeforeCoinCheck(int shield, int healthAfterShield)
        {
            var damage = Damage(Coin, 5);
            AddShield(damage, shield);

            var shielded = Apply(damage, 20);

            Assert.That(shielded.After.Health.CurrentHealth, Is.EqualTo(healthAfterShield));
            Assert.That(shielded.After.TraitEffects.ActiveShieldTotal, Is.Zero);
            Assert.That(shielded.After.Items.EquippedItemKey, Is.EqualTo(Coin));
            Assert.That(damage.Events.OfType<CombatItemEvent>(), Is.Empty);
            Assert.That(Apply(damage, 20, group: 2).After.Health.CurrentHealth, Is.EqualTo(1));
            Assert.That(damage.Events.OfType<CombatItemEvent>().Single().AppliedMagnitude, Is.EqualTo(1));
        }

        [Test]
        public void Coin_SacrificeLimitPreservesCoinForTheNextLethalHit()
        {
            var damage = Damage(Coin, 5);
            var redirected = damage.Apply(HolderId, CombatDamageKind.OrdinaryAttack,
                new CombatDamageOrigin(CellCoord.Zero, AttackerId, 1), 20,
                sacrificeUpgrade: new SacrificeHitUpgrade(HolderId, true, 0));

            Assert.That(redirected.ActualHealthLoss, Is.EqualTo(4));
            Assert.That(redirected.After.Items.EquippedItemKey, Is.EqualTo(Coin));
            Assert.That(damage.Events.OfType<CombatItemEvent>(), Is.Empty);
            Assert.That(Apply(damage, 20, group: 2).ActualHealthLoss, Is.Zero);
            Assert.That(damage.Characters[HolderId].Items.EquippedItemKey, Is.Null);
        }

        [TestCase(1, 1, 1)]
        [TestCase(5, 15, 5)]
        [TestCase(5, 3, 3)]
        public void Coin_SurvivalHealthIsCappedAtPreHitHealth(int hp, int survival, int expectedHp)
        {
            var damage = Damage(Coin, hp, new ItemDefinition(Coin, new LuckyCoinItemSpec(survival)));
            var outcome = Apply(damage, 100);

            Assert.That(outcome.After.Health.CurrentHealth, Is.EqualTo(expectedHp));
            Assert.That(outcome.ActualHealthLoss, Is.EqualTo(hp - expectedHp));
            Assert.That(outcome.Recovery, Is.Zero);
            Assert.That(outcome.After.Items.EquippedItemKey, Is.Null);
            AssertActivation(damage.Events, Coin, HolderId, CombatDamageKind.OrdinaryAttack, expectedHp);
            Assert.That(damage.HealthExecutions.SelectMany(e => e.Steps).Select(s => s.ActualLoss),
                Is.EqualTo(hp == expectedHp ? Array.Empty<int>() : new[] { hp - expectedHp }));
        }

        [TestCase(CombatDamageKind.OrdinaryAttack, Horseshoe, 5, 20)]
        [TestCase(CombatDamageKind.OrdinaryAttack, Coin, 1, 1)]
        [TestCase(CombatDamageKind.PlayerSkillAttack, Horseshoe, 5, 20)]
        [TestCase(CombatDamageKind.PlayerSkillAttack, Coin, 1, 1)]
        public void EnemyAttackKinds_ActivateOnThePlayerHolder(
            CombatDamageKind kind, int key, int expectedHp, int prevented)
        {
            var input = Items(Input(20, 5, key, mainTarget: true), Definitions);
            var playerId = new EntityId(10);
            var work = PlayerSkillAttackTestData.Prepare(input, kind, targets: new[] { playerId.Value });
            AttackDeliveryExecutor.Execute(work.Plan, work.World, work.Ledger, new HashSet<EntityId>());

            Assert.That(work.World.Characters[playerId].Health.CurrentHealth, Is.EqualTo(expectedHp));
            Assert.That(work.World.Characters[playerId].Items.EquippedItemKey, Is.Null);
            AssertActivation(work.World.Events, key, playerId, kind, prevented);
        }

        [TestCase(CombatDamageKind.ExtraAttack)]
        [TestCase(CombatDamageKind.ReactionAttack)]
        [TestCase(CombatDamageKind.ReflectedDamage)]
        [TestCase(CombatDamageKind.EnvironmentDamage)]
        [TestCase(CombatDamageKind.DamageOverTime)]
        [TestCase(CombatDamageKind.TraitExplosion)]
        public void ExcludedDamageKinds_DoNotActivateEitherItem(CombatDamageKind kind)
        {
            foreach (var key in new[] { Horseshoe, Coin })
            {
                var damage = Damage(key, 5);
                Assert.That(Apply(damage, 20, kind).After.Health.IsDead, Is.True);
                Assert.That(damage.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.Death));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AttackWithoutHostileSource_DoesNotActivateEitherItem(bool friendlyAttacker)
        {
            foreach (var key in new[] { Horseshoe, Coin })
            {
                var damage = Damage(key, 5, holder: Owner.Player);
                var origin = new CombatDamageOrigin(CellCoord.Zero, friendlyAttacker ? AttackerId : (EntityId?)null, 1);
                var result = damage.Apply(HolderId, CombatDamageKind.OrdinaryAttack, origin, 20);

                Assert.That(result.After.Health.IsDead, Is.True);
                Assert.That(damage.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.Death));
            }
        }

        [TestCase(Horseshoe, 5, 0, 20)]
        [TestCase(Coin, 1, 4, 1)]
        public void AttackPreview_AgreesWithExecutionAndLeavesInputSlotEquipped(
            int key, int finalHp, int loss, int prevented)
        {
            var input = Items(Input(20, 5, key), Definitions);
            var preview = CombatCommandCalculator.Preview(input, NoRules, out var projection);
            var result = CombatCommandCalculator.Calculate(input, NoRules);

            Assert.That(projection.Accepted, Is.True, projection.Reason);
            Assert.That(result.Accepted, Is.True, result.Reason);
            var projectedHit = preview.Targets.ToArray().Single(t => t.TargetId == HolderId);
            var actualHit = result.Attack.Value.Hits.ToArray().Single(h => h.TargetId == HolderId);
            Assert.That(projectedHit.TargetHealthAfter, Is.EqualTo(finalHp));
            Assert.That(projectedHit.ExpectedDamage, Is.EqualTo(loss));
            Assert.That(actualHit.DamageDealt, Is.EqualTo(loss));
            Assert.That(Final(result, HolderId.Value).Health.CurrentHealth, Is.EqualTo(finalHp));
            Assert.That(Final(result, HolderId.Value).Items.EquippedItemKey, Is.Null);
            Assert.That(input.Characters.Single(c => c.EntityId == HolderId).Items.EquippedItemKey, Is.EqualTo(key));
            Assert.That(AssertActivation(projection.Events, key, HolderId, CombatDamageKind.OrdinaryAttack, prevented).DamageOrigin,
                Is.SameAs(projectedHit.Contacts.Single().Origin));
            Assert.That(AssertActivation(result.Events, key, HolderId, CombatDamageKind.OrdinaryAttack, prevented).DamageOrigin,
                Is.SameAs(actualHit.Contacts.Single().Origin));
        }

        [TestCase(Horseshoe, 60, 40, 0, 20, 20)]
        [TestCase(Coin, 5, 0, 4, 1, 1)]
        public void SameAttackGroup_SecondContactSeesTheConsumedSlot(
            int key, int hp, int finalHp, int firstLoss, int secondLoss, int prevented)
        {
            var input = Items(Input(20, hp, key), Definitions);
            var (plan, world, ledger) = Prepare(input, duplicate: true);
            AttackDirectDamageCalculator.Apply(plan, world, ledger, new HashSet<EntityId>());

            Assert.That(world.Characters[HolderId].Health.CurrentHealth, Is.EqualTo(finalHp));
            Assert.That(world.Characters[HolderId].Items.EquippedItemKey, Is.Null);
            Assert.That(ledger.ItemDirectHits.Where(h => h.TargetId == HolderId).Select(h => h.ActualHealthLoss),
                Is.EqualTo(new[] { firstLoss, secondLoss }));
            AssertActivation(world.Events, key, HolderId, CombatDamageKind.OrdinaryAttack, prevented);
        }

        [Test]
        public void Coin_InterceptsTheHitBeforeReconstructionCanStart()
        {
            var holder = Equip(ReconstructionTraitTests.Holding(1), 5, Coin);
            var input = Items(ReconstructionTraitTests.Input(1, holder: holder), Definitions);
            var result = CombatCommandCalculator.Calculate(input, NoRules);

            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(Final(result, HolderId.Value).Health.CurrentHealth, Is.EqualTo(1));
            Assert.That(ReconstructionTraitTests.Reconstruction(Final(result, HolderId.Value)), Is.Null);
            Assert.That(result.Events.OfType<CombatCharacterEvent>().Any(e =>
                e.Kind is CombatEventKind.Died or CombatEventKind.Reconstructed), Is.False);
            AssertActivation(result.Events, Coin, HolderId, CombatDamageKind.OrdinaryAttack, 1);
        }

        [Test]
        public void Coin_PreventsKillRewardsForTheProtectedHit()
        {
            var seed = CombatKillRewardTests.Input(new UnitKillRewardSpec(10, 10));
            var equipped = seed.Characters.Select(c => c.EntityId == HolderId ? Equip(c, 1, Coin) : c).ToArray();
            var input = Items(CombatCommandTestData.With(seed, equipped), Definitions)
                .WithPersistentFacts(seed.Owned, seed.ItemInventory, seed.GoldBalance, seed.FameBalance);
            var result = CombatCommandCalculator.Calculate(input, NoRules);

            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(Final(result, HolderId.Value).Health.CurrentHealth, Is.EqualTo(1));
            Assert.That(Final(result, HolderId.Value).Items.EquippedItemKey, Is.Null);
            Assert.That(result.RewardChange, Is.Null);
            Assert.That(result.FinalState.Rewards.KillGoldEarned, Is.Zero);
            Assert.That(result.Events.OfType<CombatExperienceEvent>(), Is.Empty);
        }

        [TestCase(Horseshoe)]
        [TestCase(Coin)]
        public void InstantDefeat_BypassesTheIncomingDamageItems(int key)
        {
            var damage = Damage(key, 5);
            var result = damage.Defeat(HolderId, new CombatDamageOrigin(CellCoord.Zero, AttackerId, 1));

            Assert.That(result.After.Health.IsDead, Is.True);
            Assert.That(damage.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.Death));
        }

        private static CombatDamageApplication Damage(int key, int hp, ItemDefinition definition = null, Owner holder = Owner.Enemy)
        {
            var source = CombatCommandTestData.Character(AttackerId.Value, EntityKey.Unit_Akimbo, CellCoord.Zero, Owner.Player);
            var recipient = CombatCommandTestData.Character(HolderId.Value, EntityKey.Unit_Demon, CellCoord.Right, holder);
            var characters = new[] { source, Equip(recipient, hp, key) }.ToDictionary(c => c.EntityId);
            return new CombatDamageApplication(definition == null ? Definitions : new[] { definition },
                characters, new List<CombatEvent>());
        }

        private static void AddShield(CombatDamageApplication damage, int amount)
        {
            var source = new EffectOriginKey(EffectOwnerKind.Item, HolderId.Value, 73, "shield");
            damage.Characters[HolderId] = damage.Characters[HolderId].WithStatusEffects(
                new StatusEffectSet(new AppliedStatus[] { new ShieldStatus(source, amount, true, 0) }));
        }

        private static CombatDamageOutcome Apply(CombatDamageApplication damage, int amount,
            CombatDamageKind kind = CombatDamageKind.OrdinaryAttack, long group = 1, CommandAttackGroups groups = null) =>
            damage.Apply(HolderId, kind, new CombatDamageOrigin(CellCoord.Zero, AttackerId, group), amount,
                heldDefenseGroups: groups);

        private static CombatItemEvent AssertActivation(IEnumerable<CombatEvent> events, int key, EntityId holder,
            CombatDamageKind damageKind, int appliedMagnitude)
        {
            var activation = events.OfType<CombatItemEvent>().Single(e => e.Activated);
            Assert.That(activation.ItemKey, Is.EqualTo(key));
            Assert.That(activation.HolderId, Is.EqualTo(holder));
            Assert.That(activation.TargetId, Is.EqualTo(holder));
            Assert.That(activation.Stage, Is.EqualTo(key == Coin ? ItemEventStage.FinalHealthLoss : ItemEventStage.BeforeDamage));
            Assert.That(activation.ActivationKind,
                Is.EqualTo(key == Coin ? ItemActivationKind.LethalProtection : ItemActivationKind.DamageMitigation));
            Assert.That(activation.DamageKind, Is.EqualTo(damageKind));
            Assert.That(activation.AppliedMagnitude, Is.EqualTo(appliedMagnitude));
            Assert.That(activation.Consumed, Is.True);
            return activation;
        }
    }
}
