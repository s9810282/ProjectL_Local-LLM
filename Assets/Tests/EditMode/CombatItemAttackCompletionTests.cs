using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items;

namespace ProjectL.Tests.Core
{
    public sealed class CombatItemAttackCompletionTests
    {
        private static readonly ItemDefinition Rope = new ItemDefinition(3, new RopeItemSpec(1));
        private static readonly ItemDefinition Soup = new ItemDefinition(5, new SoupItemSpec(25));

        [TestCase(60, 3)]
        [TestCase(99, 1)]
        [TestCase(100, 0)]
        public void Soup_SumsSevenAndFiveActualKillingLossesBeforeFlooringAndCapping(int hp, int recovery)
        {
            var seed = CombatCommandTestData.Input();
            var chars = seed.Characters.Select(c => c.EntityId.Value switch
            {
                1 => CombatItemDirectDamageTests.Equip(c, hp, Soup.Key),
                2 => CombatCommandTestData.With(c, hp: 7),
                3 => CombatCommandTestData.With(c, hp: 5),
                4 => CombatCommandTestData.With(c, position: new CellCoord(7, 0)),
                _ => c
            }).ToArray();
            var result = Attack(CombatCommandTestData.With(seed, chars), Soup);
            Assert.That(CombatItemDirectDamageTests.Final(result, 2).Health.IsDead, Is.True);
            Assert.That(CombatItemDirectDamageTests.Final(result, 3).Health.IsDead, Is.True);
            AssertRecovery(result, hp, recovery);
        }

        [Test]
        public void Soup_SpendsOnLandedContactFullyAbsorbedByShield()
        {
            var seed = CombatItemDirectDamageTests.Input(20, 100, null);
            var shield = new ShieldStatus(new EffectOriginKey(EffectOwnerKind.Item, 2, 91, "Shield"), 25, true, 0);
            var chars = seed.Characters.Select(c => c.EntityId.Value == 2
                ? c.WithStatusEffects(AppliedStatusRules.Apply(c.StatusEffects, shield))
                : c.EntityId == seed.ActorId ? CombatItemDirectDamageTests.Equip(c, 60, Soup.Key) : c).ToArray();
            var result = Attack(CombatCommandTestData.With(seed, chars), Soup);
            Assert.That(CombatItemDirectDamageTests.Final(result, 2).Health.CurrentHealth, Is.EqualTo(100));
            AssertRecovery(result, 60, 0);
        }

        [Test]
        public void Rope_SkipsKilledNearestAndRestrictsMovementUntilAffectedFactionEnd()
        {
            var seed = CombatCommandTestData.Input();
            var chars = seed.Characters.Select(c => c.EntityId == seed.ActorId
                ? CombatItemDirectDamageTests.Equip(c, 100, Rope.Key)
                : c.EntityId.Value == 2 ? CombatCommandTestData.With(c, hp: 1) : c).ToArray();
            var result = Attack(CombatCommandTestData.With(seed, chars), Rope);
            var item = result.Events.OfType<CombatItemEvent>().Single();
            Assert.That(item.TargetId, Is.EqualTo(new EntityId(3)));
            Assert.That(item.AppliedMagnitude, Is.EqualTo(1));
            Assert.That(result.FinalState.ItemRandomState, Is.EqualTo(seed.State.ItemRandomState));
            var bound = CombatItemDirectDamageTests.Final(result, 3);
            Assert.That(CombatActionAdmission.IsMovementRestricted(bound), Is.True);
            Assert.That(CombatActionAdmission.IsAttackRestricted(bound), Is.False);
            Assert.That(bound.Debuffs.AnkleBreaker.Origin.Kind, Is.EqualTo(EffectOwnerKind.Item));
            var playerEnd = AppliedStatusRules.EndControllerTurn(bound.StatusEffects, bound.Owner, Owner.Player);
            Assert.That(CombatActionAdmission.IsMovementRestricted(bound.WithStatusEffects(playerEnd)), Is.True);
            var enemyEnd = AppliedStatusRules.EndControllerTurn(playerEnd, bound.Owner, Owner.Enemy);
            Assert.That(CombatActionAdmission.IsMovementRestricted(bound.WithStatusEffects(enemyEnd)), Is.False);
        }

        [Test]
        public void Rope_UsesClosestContactOfEachSurvivingRecipient()
        {
            var seed = CombatCommandTestData.Input();
            var holder = CombatItemDirectDamageTests.Equip(seed.Characters[0], 100, Rope.Key);
            var hits = new[] {
                new ItemAttackCandidate(new EntityId(2), new CellCoord(7, 0)),
                new ItemAttackCandidate(new EntityId(3), new CellCoord(4, 0)),
                new ItemAttackCandidate(new EntityId(2), new CellCoord(1, 0)) };
            var decision = new RopeItemRule().Evaluate(Rope, new ItemAttackContext(holder, CellCoord.Zero,
                hits, seed.Characters, 9));
            Assert.That(decision.TargetId, Is.EqualTo(new EntityId(2)));
            Assert.That(decision.FinalRandomState, Is.EqualTo(9u));
        }

        [TestCase(true, ItemEventReason.Activated)]
        [TestCase(false, ItemEventReason.DuplicateEffect)]
        public void Rope_SpendsOnSelectedImmuneOrLongerBoundRecipient(bool immune, ItemEventReason expectedReason)
        {
            var seed = CombatItemDirectDamageTests.Input(20, 100, null);
            var prior = new ActionRestrictionStatus(StatusEffectKey.Bind, new EffectOriginKey(EffectOwnerKind.Item, 4, 91, "Bind"), 3);
            var chars = seed.Characters.Select(c => c.EntityId == seed.ActorId
                ? CombatItemDirectDamageTests.Equip(c, 100, Rope.Key)
                : !immune && c.EntityId.Value == 2 ? c.WithStatusEffects(AppliedStatusRules.Apply(c.StatusEffects, prior)) : c).ToArray();
            var profiles = seed.Profiles.Select(profile =>
            {
                var s = profile.Definition;
                if (!immune || s.Key != EntityKey.Unit_Demon) return profile;
                var definition = new UnitSpec(s.Key, s.Role, s.FootprintWidth, s.FootprintHeight, s.FootprintLocalCells.ToArray(),
                    s.MaxHealth, s.MoveMethod, s.AttackRange, s.CategoryKey, s.AttackPower, s.PhysicalDefense, s.Priority,
                    s.Traits.ToArray(), s.OwnerEligibility, s.Occlusion, new UnitBehaviorSpec(true, true, false, true));
                return new CombatAttackProfile(definition, profile.Method);
            }).ToArray();
            var result = Attack(CombatCommandTestData.With(seed, chars, profiles: profiles), Rope);
            var item = result.Events.OfType<CombatItemEvent>().Single();
            Assert.That(item.TargetId, Is.EqualTo(new EntityId(2)));
            Assert.That(item.Reason, Is.EqualTo(expectedReason));
            Assert.That(item.AppliedMagnitude, Is.Zero);
            Assert.That(CombatItemDirectDamageTests.Final(result, 1).Items.EquippedItemKey, Is.Null);
            var bind = CombatItemDirectDamageTests.Final(result, 2).Debuffs.AnkleBreaker;
            if (immune) Assert.That(bind, Is.Null);
            else Assert.That(bind.RemainingAffectedSideTurnEnds, Is.EqualTo(3));
        }

        private static CombatCommandTransition Attack(CombatCommandInput input, ItemDefinition item)
        {
            var result = CombatCommandCalculator.Calculate(CombatItemDirectDamageTests.Items(input, new[] { item }),
                CombatItemDirectDamageTests.NoRules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            return result;
        }

        private static void AssertRecovery(CombatCommandTransition result, int startHealth, int actual)
        {
            var holder = CombatItemDirectDamageTests.Final(result, 1);
            Assert.That(holder.Items.EquippedItemKey, Is.Null);
            Assert.That(holder.Health.CurrentHealth, Is.EqualTo(startHealth + actual));
            var item = result.Events.OfType<CombatItemEvent>().Single();
            Assert.That(item.TargetId, Is.EqualTo(holder.EntityId));
            Assert.That(item.AppliedMagnitude, Is.EqualTo(actual));
            var claim = result.HealthClaims.Single(c => c.Kind == CombatHealthClaimKind.ItemRecovery);
            Assert.That(claim.Event, Is.SameAs(item));
            Assert.That(claim.Steps.Select(s => s.ActualRecovery), Is.EqualTo(actual == 0 ? new int[0] : new[] { actual }));
        }
    }
}
