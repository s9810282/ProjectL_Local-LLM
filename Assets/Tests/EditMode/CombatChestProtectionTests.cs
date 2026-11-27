using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;
using static ProjectL.Tests.Core.CombatItemDirectDamageTests;

namespace ProjectL.Tests.Core
{
    public sealed class CombatChestProtectionTests
    {
        private const int Chest = 74;
        private const int Horseshoe = 71;
        private static readonly EntityId Holder = new(2);
        private static readonly EffectOriginKey ChestOrigin = new(EffectOwnerKind.Item, Holder.Value, Chest, "Chest");
        private static readonly EffectOriginKey ShieldOrigin = new(EffectOwnerKind.Item, Holder.Value, 75, "Shield");

        [Test]
        public void StageDefenseBonusPrecedesPenaltiesAndOverridePreservesTheirSources()
        {
            var input = Input(20, 100, null);
            var holder = input.Characters.Single(c => c.EntityId == Holder);
            var armorBreak = new DefenseDecreaseStatus(new EffectOriginKey(EffectOwnerKind.Trait, 1, 1, "Test"), 50);
            var penalty = new ItemTemporaryEffect(76, ItemStatKind.PhysicalDefense, 3);
            var bonus = new DefenseIncreaseStatus(ChestOrigin, 5);
            var overrideDefense = new DefenseOverrideStatus(ChestOrigin, 0);
            var statuses = new StatusEffectSet(new AppliedStatus[] { armorBreak, bonus, overrideDefense });
            holder = holder.With(stats: holder.Stats.With(physicalDefense: 20),
                items: new CharacterItemState(null, new[] { penalty }))
                .WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { armorBreak, bonus }));

            Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(holder), Is.EqualTo(11));
            Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(input, holder), Is.EqualTo(11));

            holder = holder.WithStatusEffects(statuses);
            Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(holder), Is.Zero);
            Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(input, holder), Is.Zero);
            Assert.That(holder.Stats.PhysicalDefense, Is.EqualTo(20));
            Assert.That(holder.Items.Effects.Single(), Is.SameAs(penalty));
            Assert.That(holder.StatusEffects.Entries, Is.EqualTo(new AppliedStatus[] { armorBreak, bonus, overrideDefense }));
            var snapshots = StatusEffectReadModel.Capture(holder);
            Assert.That(snapshots.OfType<DefenseIncreaseEffectSnapshot>().Single().Amount, Is.EqualTo(5));
        }

        [Test]
        public void StageDefenseSurvivesReserveCleanupAndEndsWithBattleCleanup()
        {
            var statuses = new StatusEffectSet(new AppliedStatus[]
            {
                new DefenseIncreaseStatus(ChestOrigin, 5), new DefenseOverrideStatus(ChestOrigin, 0),
                new BarrierChargeStatus(ChestOrigin, 1)
            });
            var reserve = AppliedStatusRules.ClearForReserve(statuses);

            Assert.That(reserve.Entries.Select(s => s.Key),
                Is.EqualTo(new[] { StatusEffectKey.DefenseIncrease, StatusEffectKey.DefenseOverride }));
            Assert.That(AppliedStatusRules.ClearForDeathOrBattleEnd(reserve).Entries, Is.Empty);
        }

        [TestCase(0, int.MaxValue)]
        [TestCase(50, 1_073_741_836)]
        public void StageDefenseUsesWideIntermediateUntilTheEffectiveValueIsRead(int reduction, int expected)
        {
            var holder = Input(20, 100, null).Characters.Single(c => c.EntityId == Holder);
            var effects = new CharacterTraitEffects(holder.TraitEffects.AttackGrants, holder.TraitEffects.Shields, 5);
            var armorBreak = new DefenseDecreaseStatus(new EffectOriginKey(EffectOwnerKind.Trait, 1, 1, "Test"), reduction);
            var bonus = new DefenseIncreaseStatus(ChestOrigin, int.MaxValue);
            holder = holder.With(stats: holder.Stats.With(physicalDefense: 20), traitEffects: effects)
                .WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { bonus, armorBreak }));

            Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(holder), Is.EqualTo(expected));
            var published = StatusEffectReadModel.Capture(holder).OfType<DefenseIncreaseEffectSnapshot>().Single();
            Assert.That(published.Amount, Is.EqualTo(int.MaxValue));
            Assert.That(published.StageAmount, Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void OneChargeBlocksOnlyFirstPositiveHitEvenWithinOneAttackGroup()
        {
            var damage = Damage(new BarrierChargeStatus(ChestOrigin, 1));

            Assert.That(new[] { Hit(damage, 0), Hit(damage, 10), Hit(damage, 10), Hit(damage, 10) },
                Is.EqualTo(new[] { 0, 0, 10, 10 }));
            Assert.That(damage.Events.OfType<CombatBarrierChargeConsumedEvent>().Single().PreventedDamage, Is.EqualTo(10));
            Assert.That(damage.Events.OfType<CombatItemEvent>(), Is.Empty);
            Assert.That(damage.Characters[Holder].StatusEffects.Entries.OfType<BarrierChargeStatus>(), Is.Empty);
        }

        [Test]
        public void BarrierUseIsPublishedWithTheDamageExecutionAndPreviewPreservesTheInput()
        {
            var seed = Input(20, 100, null);
            var charged = seed.Characters.Select(c => c.EntityId == Holder
                ? c.WithStatusEffects(new StatusEffectSet(new[] { new BarrierChargeStatus(ChestOrigin, 1) }))
                : c).ToArray();
            var input = CombatCommandTestData.With(seed, charged);
            var executed = CombatCommandCalculator.Calculate(input, NoRules);
            Assert.That(executed.Accepted, Is.True, executed.Reason);
            var charge = executed.Events.OfType<CombatBarrierChargeConsumedEvent>().Single();
            Assert.That(charge.PreventedDamage, Is.EqualTo(20));
            Assert.That(Final(executed, Holder.Value).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(Final(executed, Holder.Value).StatusEffects.Entries.OfType<BarrierChargeStatus>(), Is.Empty);
            Assert.DoesNotThrow(() => CombatChangeEvidenceReader.ReadAll(executed));

            for (int repeat = 0; repeat < 2; repeat++)
            {
                var preview = CombatCommandCalculator.Preview(input, NoRules, out var proposed);
                Assert.That(preview.Targets.ToArray().Single(t => t.TargetId == Holder).TargetHealthAfter, Is.EqualTo(100));
                Assert.That(proposed.Events.OfType<CombatBarrierChargeConsumedEvent>().Single().RemainingCharges, Is.Zero);
            }

            Assert.That(input.Characters.Single(c => c.EntityId == Holder).StatusEffects.Entries
                .OfType<BarrierChargeStatus>().Single().RemainingCharges, Is.EqualTo(1));
        }

        [Test]
        public void BadgeAndEquipmentPreserveChargeBeforeItProtectsShieldBudget()
        {
            var damage = Damage(new BarrierChargeStatus(ChestOrigin, 1), new ShieldStatus(ShieldOrigin, 15, true, 0));
            damage.Characters[Holder] = HeldEnvironmentEffects.AcquireBadge(Equip(damage.Characters[Holder], 100, Horseshoe), 41);
            var groups = new CommandAttackGroups();
            var badgeGroup = groups.Next();

            Assert.That(Hit(damage, 10, badgeGroup, groups: groups), Is.Zero);
            Assert.That(Hit(damage, 10, badgeGroup, groups: groups), Is.Zero);
            Assert.That(damage.Characters[Holder].Items.EquippedItemKey, Is.EqualTo(Horseshoe));
            Assert.That(damage.Events.OfType<CombatBarrierChargeConsumedEvent>(), Is.Empty);

            Assert.That(Hit(damage, 10, groups.Next(), groups: groups), Is.Zero);
            Assert.That(damage.Characters[Holder].Items.EquippedItemKey, Is.Null);
            Assert.That(damage.Events.OfType<CombatBarrierChargeConsumedEvent>(), Is.Empty);

            Assert.That(Hit(damage, 10, groups.Next(), groups: groups), Is.Zero);
            Assert.That(damage.Characters[Holder].TraitEffects.ActiveShieldTotal, Is.EqualTo(15));
            Assert.That(Hit(damage, 10, groups.Next(), groups: groups), Is.Zero);
            Assert.That(Hit(damage, 10, groups.Next(), groups: groups), Is.EqualTo(5));
            Assert.That(damage.Characters[Holder].TraitEffects.ActiveShieldTotal, Is.Zero);
            Assert.That(damage.Events.OfType<CombatItemEvent>().Single().ItemKey, Is.EqualTo(Horseshoe));
            var charge = damage.Events.OfType<CombatBarrierChargeConsumedEvent>().Single();
            Assert.That(charge.EffectOrigin, Is.EqualTo(ChestOrigin));
            Assert.That(charge.PreviousCharges, Is.EqualTo(1));
            Assert.That(charge.RemainingCharges, Is.Zero);
            Assert.That(damage.HealthExecutions.Count(e => e.Evidence.Contains(charge)), Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SpentBarrierInvalidatesPreviewForMineRecipient(bool mover)
        {
            var rules = MineEnvironmentTests.Rules;
            var input = MineEnvironmentTests.Input(MineEnvironmentTests.Mine());
            var victim = mover ? input.Characters.Single(c => c.EntityId == input.ActorId)
                : CombatCommandTestData.Character(22, EntityKey.Unit_Demon, new CellCoord(3, 2), Owner.Enemy);
            var characters = input.Characters.Where(c => c.EntityId != victim.EntityId).Append(victim).ToArray();
            var spent = MineEnvironmentTests.Copy(input, characters: characters);
            var charged = victim.WithStatusEffects(new StatusEffectSet(new[] { new BarrierChargeStatus(ChestOrigin, 1) }));
            var before = MineEnvironmentTests.Copy(input, characters: characters.Select(c =>
                c.EntityId == victim.EntityId ? charged : c).ToArray());

            var preview = MovementContextCalculator.Capture(before, Owner.Player, rules);
            Assert.That(MovementContextCalculator.Matches(preview, before, Owner.Player, rules), Is.True);
            Assert.That(MovementContextCalculator.Matches(preview, spent, Owner.Player, rules), Is.False);
            var blocked = CombatCommandCalculator.Calculate(before, rules);
            var damaged = CombatCommandCalculator.Calculate(spent, rules);
            Assert.That(Final(blocked, victim.EntityId.Value).Health.CurrentHealth, Is.EqualTo(victim.Health.CurrentHealth));
            Assert.That(Final(damaged, victim.EntityId.Value).Health.CurrentHealth, Is.LessThan(victim.Health.CurrentHealth));
        }

        private static CombatDamageApplication Damage(params AppliedStatus[] statuses)
        {
            var input = Input(10, 100, null);
            var characters = input.Characters.ToDictionary(c => c.EntityId);
            characters[Holder] = characters[Holder].WithStatusEffects(new StatusEffectSet(statuses));
            return new CombatDamageApplication(new[] { new ItemDefinition(Horseshoe, new LuckyHorseshoeItemSpec(100)) },
                characters, new List<CombatEvent>());
        }

        private static int Hit(CombatDamageApplication damage, int amount, long group = 1,
            CommandAttackGroups groups = null) => damage.Apply(Holder, CombatDamageKind.OrdinaryAttack,
                new CombatDamageOrigin(CellCoord.Zero, new EntityId(1), group), amount,
                heldDefenseGroups: groups).ActualHealthLoss;
    }
}
