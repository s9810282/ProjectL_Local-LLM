using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Tests.Core
{
    public sealed class LavaEruptionBenefitTests
    {
        private static readonly EffectOriginKey Origin = new(EffectOwnerKind.StageGimmick, 1, 70, "lava-eruption");

        [TestCase(Owner.Player, Owner.Player)]
        [TestCase(Owner.Player, Owner.Enemy)]
        [TestCase(Owner.Enemy, Owner.Player)]
        [TestCase(Owner.Enemy, Owner.Enemy)]
        public void AttackStartsOnlyAtNextOwnStartAndExpiresAtThatOwnEnd(Owner owner, Owner ended)
        {
            var input = LavaEruptionGimmickTests.World();
            var actor = CombatCommandTestData.Character(1, EntityKey.Unit_Akimbo, new CellCoord(3, 3), owner, attack: 7);
            int original = CombatEffectiveStatsCalculator.AttackPower(actor);
            var granted = actor.WithStatusEffects(AppliedStatusRules.Apply(actor.StatusEffects, new LavaEruptionAttackStatus(Origin, 200, 1)));
            var projected = new Dictionary<EntityId, CharacterCombatFacts> { [actor.EntityId] = granted };
            input = CombatCommandTestData.With(input, characters: new[] { granted });
            TraitTurnLifecycle.EndAndRecord(input, projected, ended, new List<CombatEvent>());
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(projected[actor.EntityId]), Is.EqualTo(original));
            var opponent = owner == Owner.Player ? Owner.Enemy : Owner.Player;
            TraitTurnLifecycle.BeginAndRecord(input, projected, opponent, new List<CombatEvent>());
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(projected[actor.EntityId]), Is.EqualTo(original));
            TraitTurnLifecycle.BeginAndRecord(input, projected, owner, new List<CombatEvent>());
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(projected[actor.EntityId]), Is.EqualTo(original * 2));
            TraitTurnLifecycle.EndAndRecord(input, projected, owner, new List<CombatEvent>());
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(projected[actor.EntityId]), Is.EqualTo(original));
            Assert.That(projected[actor.EntityId].StatusEffects.Entries.OfType<LavaEruptionAttackStatus>(), Is.Empty);
        }

        [Test]
        public void ReapplicationReplacesAnActiveWindowInsteadOfMultiplyingIt()
        {
            var input = LavaEruptionGimmickTests.World();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var pending = new LavaEruptionAttackStatus(Origin, 200, 1);
            var statuses = AppliedStatusRules.Apply(actor.StatusEffects, pending);
            statuses = AppliedStatusRules.BeginControllerTurn(statuses, actor.Owner, actor.Owner);
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(actor.WithStatusEffects(statuses)), Is.EqualTo(CombatEffectiveStatsCalculator.AttackPower(actor) * 2));
            statuses = AppliedStatusRules.Apply(statuses, new LavaEruptionAttackStatus(Origin, 200, 2));
            Assert.That(statuses.Entries.OfType<LavaEruptionAttackStatus>().Count(), Is.EqualTo(1));
            Assert.That(statuses.Entries.OfType<LavaEruptionAttackStatus>().Single().IsActive, Is.False);
            statuses = AppliedStatusRules.BeginControllerTurn(statuses, actor.Owner, actor.Owner);
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(actor.WithStatusEffects(statuses)), Is.EqualTo(CombatEffectiveStatsCalculator.AttackPower(actor) * 2));
            statuses = AppliedStatusRules.EndControllerTurn(statuses, actor.Owner, actor.Owner);
            Assert.That(statuses.Entries.OfType<LavaEruptionAttackStatus>().Single().RemainingOwnTurnEnds, Is.EqualTo(1));
            statuses = AppliedStatusRules.EndControllerTurn(statuses, actor.Owner, actor.Owner);
            Assert.That(statuses.Entries.OfType<LavaEruptionAttackStatus>(), Is.Empty);
        }

        [Test]
        public void MultiplierAndIntimidationFloorOnceAndKeepTheAuthoredValues()
        {
            var input = LavaEruptionGimmickTests.World();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            actor = actor.With(stats: actor.Stats.With(attackPower: 7));
            var statuses = AppliedStatusRules.Apply(StatusEffectSet.Empty, new LavaEruptionAttackStatus(Origin, 150, 2));
            statuses = AppliedStatusRules.BeginControllerTurn(statuses, actor.Owner, actor.Owner);
            statuses = AppliedStatusRules.Apply(statuses, new AttackDecreaseStatus(Origin, 30));
            actor = actor.WithStatusEffects(statuses);
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(actor), Is.EqualTo(7));
            var status = actor.StatusEffects.Entries.OfType<LavaEruptionAttackStatus>().Single();
            Assert.That(status.MultiplierPercent, Is.EqualTo(150));
            Assert.That(status.WindowOwnTurns, Is.EqualTo(2));
            Assert.That(StatusEffectReadModel.Capture(actor).Any(s => s.Key == StatusEffectKey.LavaEruptionAttack), Is.True);
        }

        [TestCase(false, 95)]
        [TestCase(true, 90)]
        public void ReactionAttackUsesNormalPowerWhileWaitingForOwnStart(bool active, int remainingHp)
        {
            var input = BossRoarTests.Input(4);
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == BossRoarTests.Boss
                ? c.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { new LavaEruptionAttackStatus(Origin, 200, 1, active) })) : c).ToArray());
            var result = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.Events.OfType<CombatRoarEvent>().Count(), Is.EqualTo(1));
            Assert.That(BossRoarTests.Final(result, BossRoarTests.Player).Health.CurrentHealth, Is.EqualTo(remainingHp));
        }

        [TestCase(false, 7)]
        [TestCase(true, 7)]
        public void ActualAttackMultipliesSuppliesWithAttackAndKeepsDeferredFocusDisabled(bool focus, int expectedDamage)
        {
            var input = CombatCommandTestData.Input();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            actor = actor.With(stats: actor.Stats.With(attackPower: 4,
                traitStatuses: focus ? new TraitStatusSnapshot[] { new FocusTraitStatusSnapshot(1, false, false) } : Array.Empty<TraitStatusSnapshot>()),
                heldEnvironment: new CharacterHeldEnvironmentState(suppliesAttackBonus: 3)).WithStatusEffects(new StatusEffectSet(new AppliedStatus[]
                { new LavaEruptionAttackStatus(Origin, 150, 2, true), new AttackDecreaseStatus(Origin, 30) }));
            var original = input.Profiles.Single(p => p.Definition.Key == actor.CharacterKey);
            var profile = new CombatAttackProfile(CombatCommandTestData.Spec(actor.CharacterKey, 4, CategoryKey.Main,
                focus ? new TraitSpec[] { new FocusTraitSpec(4, 3) } : Array.Empty<TraitSpec>()), original.Method);
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray(),
                profiles: input.Profiles.Select(p => p.Definition.Key == actor.CharacterKey ? profile : p).ToArray());
            Assert.That(CombatEffectiveStatsCalculator.AttackPower(actor), Is.EqualTo(7));
            Assert.That(CombatAttackCalculator.CommonAttackDamage(input, actor, profile, CombatDamageKind.OrdinaryAttack), Is.EqualTo(expectedDamage));
        }

        [TestCase(0, 1, 1, 3, 3, 10, 200, 1)]
        [TestCase(3, 0, 1, 3, 3, 10, 200, 1)]
        [TestCase(3, 3, 1, 3, 3, 10, 200, 1)]
        [TestCase(3, 2, 0, 3, 3, 10, 200, 1)]
        [TestCase(3, 2, 2, 1, 3, 10, 200, 1)]
        [TestCase(3, 2, 1, 3, 0, 10, 200, 1)]
        [TestCase(3, 2, 1, 3, 3, 0, 200, 1)]
        [TestCase(3, 2, 1, 3, 3, 101, 200, 1)]
        [TestCase(3, 2, 1, 3, 3, 10, 100, 1)]
        [TestCase(3, 2, 1, 3, 3, 10, 200, 0)]
        public void InvalidTuningIsRejectedBeforeBattle(int cycle, int lead, int min, int max, int radius, int loss, int multiplier, int turns)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new LavaEruptionGimmickSpec(cycle, lead, min, max, radius, loss, multiplier, turns));
        }
    }
}
