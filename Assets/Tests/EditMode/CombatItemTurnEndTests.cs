using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;

namespace ProjectL.Tests.Core
{
    public sealed class CombatItemTurnEndTests
    {
        private const int ChestKey = 10;

        [TestCase(0, ItemActivationKind.Healing, 100, 40)]
        [TestCase(1, ItemActivationKind.DefenseIncrease, 60, 5)]
        [TestCase(2, ItemActivationKind.BarrierGranted, 60, 1)]
        [TestCase(3, ItemActivationKind.SelfDamage, 0, 60)]
        [TestCase(4, ItemActivationKind.DefenseOverride, 60, 0)]
        public void ForcedChestOutcomeResolvesWhenTheHolderSkipsTheirAction(int outcome, ItemActivationKind kind,
            int health, int magnitude)
        {
            var input = Input(outcome);
            var original = input.Characters.Single(c => c.EntityId == input.ActorId);
            Assert.That(original.ActionUse, Is.EqualTo(UnitActionUse.Available));
            var result = End(input);

            var item = result.Events.OfType<CombatItemEvent>().Single(e => e.Activated);
            Assert.That(item.Stage, Is.EqualTo(ItemEventStage.FactionTurnEnd));
            Assert.That(item.ActivationKind, Is.EqualTo(kind));
            Assert.That(item.AppliedMagnitude, Is.EqualTo(magnitude));
            Assert.That(item.TargetId, Is.EqualTo(original.EntityId));
            var final = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == original.EntityId);
            Assert.That(final.Health.CurrentHealth, Is.EqualTo(health));
            Assert.That(final.Items.EquippedItemKey, Is.Null);
            if (outcome == 1) Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(final), Is.EqualTo(12));
            if (outcome == 2) Assert.That(final.StatusEffects.Entries.OfType<BarrierChargeStatus>().Single().RemainingCharges, Is.EqualTo(1));
            if (outcome == 4) Assert.That(CombatEffectiveStatsCalculator.PhysicalDefense(final), Is.Zero);
            Assert.DoesNotThrow(() => CombatHealthEvidenceValidator.Validate(result));
        }

        [Test]
        public void HoldersResolveInEntityOrderAndRepeatedProposalsLeaveInputUntouched()
        {
            var input = Input(0, equipMain: true);
            var first = End(input);
            var repeat = End(input);
            var consumed = first.Events.OfType<CombatItemEvent>().Where(e => e.Activated).ToArray();
            Assert.That(consumed.Select(e => e.HolderId.Value), Is.EqualTo(new[] { 1, 10 }));
            Assert.That(repeat.Events.OfType<CombatItemEvent>().Where(e => e.Activated).Select(e => e.HolderId),
                Is.EqualTo(consumed.Select(e => e.HolderId)));
            Assert.That(repeat.FinalState.ItemRandomState, Is.EqualTo(first.FinalState.ItemRandomState));
            Assert.That(first.FinalState.ItemRandomState, Is.Not.EqualTo(input.State.ItemRandomState));
            Assert.That(input.Characters.Count(c => c.Items.EquippedItemKey == ChestKey), Is.EqualTo(2));
        }

        [Test]
        public void FinalBlowToTheMainEndsTheBattleBeforeALaterHolderActivates()
        {
            var input = Input(3, equipMain: true);
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var later = CombatCommandTestData.Character(11, actor.CharacterKey, new CellCoord(6, 7), Owner.Player);
            var characters = input.Characters.Where(c => c.EntityId != actor.EntityId)
                .Append(CombatItemDirectDamageTests.Equip(later, 100, ChestKey)).ToArray();
            var result = End(CombatCommandTestData.With(input, characters));
            Assert.That(result.Outcome.IsStageEnded, Is.True);
            Assert.That(result.Events.OfType<CombatItemEvent>().Where(e => e.Activated).Select(e => e.HolderId.Value),
                Is.EqualTo(new[] { 10 }));
            Assert.That(result.Events.OfType<CombatItemEvent>().Any(e => e.HolderId.Value == 11 && e.Reason == ItemEventReason.BattleEnded), Is.True);
            Assert.DoesNotThrow(() => CombatHealthEvidenceValidator.Validate(result));
        }

        [Test]
        public void ChestSelfDamageUsesTheExistingNumericProtectionOrder()
        {
            var input = Input(3);
            var characters = input.Characters.Select(c => c.EntityId == input.ActorId
                ? HeldEnvironmentEffects.AcquireBadge(c, 31) : c).ToArray();
            var result = End(CombatCommandTestData.With(input, characters));
            var final = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == input.ActorId);
            Assert.That(final.Health.CurrentHealth, Is.EqualTo(60));
            Assert.That(final.HeldEnvironment.BadgeAvailable, Is.False);
            Assert.That(result.Events.OfType<CombatItemEvent>().Single(e => e.Activated).AppliedMagnitude, Is.Zero);
            Assert.DoesNotThrow(() => CombatHealthEvidenceValidator.Validate(result));
        }

        private static CombatCommandInput Input(int outcome, bool equipMain = false)
        {
            var seed = CombatCommandTestData.Input();
            var spec = new TreasureChestItemSpec(100, 5, 1, 70, 0,
                Enumerable.Range(0, 5).Select(index => index == outcome ? 1 : 0).ToArray());
            var characters = seed.Characters.Select(c => c.EntityId == seed.ActorId
                ? CombatItemDirectDamageTests.Equip(c.With(stats: c.Stats.With(physicalDefense: 7)), 60, ChestKey)
                : c.EntityId.Value == 10 && equipMain ? CombatItemDirectDamageTests.Equip(c, 60, ChestKey) : c).ToArray();
            return CombatItemDirectDamageTests.Items(CombatCommandTestData.With(seed, characters,
                main: equipMain ? seed.Main.WithCurrentHealth(60) : seed.Main), new[] { new ItemDefinition(ChestKey, spec) });
        }

        private static CombatCommandTransition End(CombatCommandInput input)
        {
            var result = CombatTurnCalculator.EndPlayerTurn(
                CombatCommandTestData.FreshCommand(input, CombatCommandKind.EndPlayerTurn), CombatItemDirectDamageTests.NoRules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            return result;
        }
    }
}
