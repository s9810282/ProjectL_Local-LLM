using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossImmunityTests
    {
        [Test]
        public void DebuffImmunityExcludesTheHoldersChestDefenseOverride()
        {
            var immune = new UnitBehaviorSpec(false, false, true, isDebuffImmune: true);
            foreach (StatusEffectKey key in Enum.GetValues(typeof(StatusEffectKey)))
            {
                if (key == StatusEffectKey.None) continue;
                bool expected = key == StatusEffectKey.DefenseOverride ||
                    StatusEffectCatalog.ClassificationOf(key) == StatusEffectClassification.Buff;
                Assert.That(immune.AllowsStatus(key), Is.EqualTo(expected), key.ToString());
                Assert.That(UnitBehaviorSpec.Default.AllowsStatus(key), Is.True, key.ToString());
            }
        }

        [Test]
        public void DirectContactStillDamagesButCannotGrantAttackDebuffs()
        {
            var input = CombatCommandTestData.Input();
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var traits = new TraitStatusSnapshot[] { new DisarmTraitStatusSnapshot(), new AnkleBreakerTraitStatusSnapshot(),
                new ArmorBreakerTraitStatusSnapshot(), new HuntersMarkTraitStatusSnapshot(20, 2), new BleedingTraitStatusSnapshot(),
                new IntimidationTraitStatusSnapshot(20), new LavaCannonTraitStatusSnapshot() };
            var definition = CombatCommandTestData.Spec(actor.CharacterKey, 20, CategoryKey.Main,
                new DisarmTraitSpec(1), new AnkleBreakerTraitSpec(1), new ArmorBreakerTraitSpec(20),
                new HuntersMarkTraitSpec(20, 2), new BleedingTraitSpec(2), new IntimidationTraitSpec(20), new LavaCannonTraitSpec());
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c == actor
                ? c.With(stats: c.Stats.With(traitStatuses: traits)) : c).ToArray(),
                profiles: input.Profiles.Select(p => p.Definition.Key == actor.CharacterKey
                    ? new CombatAttackProfile(definition, p.Method, p.OwnedId) : p).ToArray());
            var regular = TraitCombatFixtures.Attack(input);
            Assert.That(regular.Accepted, Is.True, regular.Reason);
            var statuses = TraitCombatFixtures.Final(regular, 2).StatusEffects.Entries.Select(s => s.Key);
            Assert.That(statuses, Is.SupersetOf(new[] { StatusEffectKey.Disarm, StatusEffectKey.Bind,
                StatusEffectKey.DefenseDecrease, StatusEffectKey.WeaknessExposure, StatusEffectKey.Bleeding,
                StatusEffectKey.AttackDecrease, StatusEffectKey.Fire, StatusEffectKey.MovementRangeDecrease }));

            var result = TraitCombatFixtures.Attack(Immunize(input, EntityKey.Unit_Demon));
            Assert.That(result.Accepted, Is.True, result.Reason);
            var after = TraitCombatFixtures.Final(result, 2);
            Assert.That(after.Health.CurrentHealth, Is.LessThan(100));
            Assert.That(after.StatusEffects.Entries, Is.Empty);
        }

        [Test]
        public void ImmuneRecipientRejectsStunButAcceptsShieldInSameProjection()
        {
            var input = Immunize(CombatCommandTestData.Input(), EntityKey.Unit_Demon);
            var target = new EntityId(2);
            var events = new List<CombatEvent>();
            var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId), events);
            var origin = new EffectOriginKey(EffectOwnerKind.Item, 1, 1, "fixture");
            Assert.That(projection.ApplyStatus(target, new ActionRestrictionStatus(StatusEffectKey.Stun, origin, 1)), Is.False);
            Assert.That(events, Is.Empty);
            Assert.That(projection.ApplyStatus(target, new ShieldStatus(origin, 10, true, 0)), Is.True);
            Assert.That(projection.Character(target).StatusEffects.Entries.Single().Key, Is.EqualTo(StatusEffectKey.Shield));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TauntPresenceAndAiTargetingAgree(bool immune)
        {
            var input = TraitCombatFixtures.Equip(CombatCommandTestData.Input(), EntityKey.Unit_Akimbo, new TauntTraitSpec(4));
            if (immune) input = Immunize(input, EntityKey.Unit_Demon);
            var target = input.Characters.Single(c => c.EntityId.Value == 2);
            Assert.That(TauntTargeting.Sources(input, target).Length, Is.EqualTo(immune ? 0 : 1));
            var changes = TraitPresenceReconciler.Calculate(input, input.Characters);
            var final = changes.Characters.SingleOrDefault(c => c.Final.EntityId == target.EntityId)?.Final ?? target;
            Assert.That(final.StatusEffects.Entries.Any(s => s.Key == StatusEffectKey.Taunted), Is.EqualTo(!immune));
        }

        [Test]
        public void ReconMovementDoesNotGrantExposureOrEmitActivation()
        {
            var move = MovementUndoTestData.Run(Immunize(ReconSquadMovementTests.Route(), EntityKey.Unit_Demon));
            Assert.That(move.Accepted, Is.True, move.Reason);
            Assert.That(CombatCommandComposition.Project(move).Characters.SelectMany(ReconSquadMovementTests.Grants), Is.Empty);
            Assert.That(move.Events.OfType<CombatEffectsEvent>().SelectMany(e => e.Traits)
                .Any(t => t.TraitKey == TraitKey.ReconSquad), Is.False);
        }

        [TestCase(100, 80)]
        [TestCase(4, 4)]
        public void RockfallPreservesDirectLossWithoutGrantingBind(int hp, int expected)
        {
            var input = Immunize(RockfallEffectTests.Impact(), EntityKey.Unit_Akimbo);
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == input.ActorId
                ? c.WithHealth(new HealthStateSnapshot(hp, hp)) : c).ToArray());
            var hit = CombatGimmickCalculator.TryAdvance(input, new StageGimmickBoundary(Owner.Enemy, 4));
            var after = TraitCombatFixtures.Final(hit, input.ActorId.Value);
            Assert.That(after.Health.CurrentHealth, Is.EqualTo(expected));
            Assert.That(after.StatusEffects.Entries.Any(s => s.Key == StatusEffectKey.Bind), Is.False);
            Assert.DoesNotThrow(() => CombatChangeEvidenceReader.ReadAll(hit));
            var bind = new ActionRestrictionStatus(StatusEffectKey.Bind,
                new EffectOriginKey(EffectOwnerKind.StageGimmick, 1, (int)StageGimmickKey.Rockfall, "rockfall"), 1);
            var forged = new CombatTraitStateEvent(after, after.WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { bind })));
            var altered = CombatCommandComposition.WithEvents(hit, hit.Events.Append(forged).ToArray());
            Assert.Throws<InvalidOperationException>(() => CombatChangeEvidenceReader.ReadAll(altered));
        }

        [Test]
        public void MeteorPublishesDamageAndFlameWithoutFireOnImmuneSurvivor()
        {
            var input = Immunize(CombatCommandTestData.Input(), EntityKey.Unit_Akimbo);
            var cell = input.Characters.Single(c => c.EntityId == input.ActorId).Anchor.Value;
            var site = new MeteorFootprint(3, 1, new[] { cell });
            var state = new MeteorGimmickState(new StageGimmickId(1), 3, new[] { site }, Array.Empty<MeteorFlameArea>());
            input = LavaEruptionGimmickTests.WithGimmicks(input, new StageGimmickSpec[] { new MeteorGimmickSpec(3, 2, 1, 1, 1, 60, 3, 4) },
                new StageGimmickStateSet(new StageGimmickState[] { state }));
            var impact = LavaEruptionGimmickTests.At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var after = TraitCombatFixtures.Final(impact, input.ActorId.Value);
            Assert.That(after.Health.CurrentHealth, Is.EqualTo(40));
            Assert.That(after.StatusEffects.Entries.Any(s => s.Key == StatusEffectKey.Fire), Is.False);
            Assert.DoesNotThrow(() => MeteorGimmickEvidenceValidator.Validate(WithTurnEnd(impact)));
        }

        [Test]
        public void EruptionSettlesLossAndBuffWithoutLandingOrRandomDraw()
        {
            var center = new CellCoord(3, 3);
            var source = LavaEruptionGimmickTests.Warned(center, center);
            var actor = source.Characters.Single(c => c.EntityId == source.ActorId);
            var input = Immunize(source, actor.CharacterKey);
            var result = LavaEruptionGimmickTests.At(input, 3, StageGimmickBoundaryPhase.Scheduled);
            var launch = result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single();
            Assert.That(launch.LandingCell, Is.Null);
            Assert.That(launch.LandingChoiceCount, Is.Zero);
            Assert.That(launch.FinalCell, Is.EqualTo(center));
            Assert.That(launch.HealthLoss, Is.GreaterThan(0));
            Assert.That(launch.AttackStatus, Is.Not.Null);
            Assert.That(result.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(input.State.EnvironmentProgress.RandomState));
            var proposal = WithTurnEnd(result);
            Assert.DoesNotThrow(() => LavaEruptionGimmickEvidenceValidator.Validate(proposal));

            var forged = new CombatLavaEruptionLaunchEvent(launch.GimmickId, center, actor.EntityId, center,
                CellCoord.Zero, CellCoord.Zero, launch.BeforeLoss, launch.FinalHealth, launch.HealthLoss, launch.AttackStatus, 1, 0);
            var events = proposal.Events.ToList();
            events.Insert(events.IndexOf(launch), forged);
            var altered = CombatCommandComposition.WithEvents(proposal, events);
            var error = Assert.Throws<InvalidOperationException>(() => LavaEruptionGimmickEvidenceValidator.Validate(altered));
            Assert.That(error.Message, Does.Contain("착지 후보"));
        }

        private static CombatCommandTransition WithTurnEnd(CombatCommandTransition result)
        {
            var end = new CombatTurnEvent(CombatEventKind.PlayerTurnEnded, EntityId.Empty, result.Input.State.Turn, result.FinalState.Turn);
            return CombatCommandComposition.WithEvents(result, new CombatEvent[] { end }.Concat(result.Events).ToArray());
        }

        private static CombatCommandInput Immunize(CombatCommandInput input, EntityKey key) =>
            CombatCommandTestData.With(input, profiles: input.Profiles.Select(profile =>
            {
                var s = profile.Definition;
                if (s.Key != key) return profile;
                var definition = new UnitSpec(s.Key, s.Role, s.FootprintWidth, s.FootprintHeight, s.FootprintLocalCells.ToArray(),
                    s.MaxHealth, s.MoveMethod, s.AttackRange, s.CategoryKey, s.AttackPower, s.PhysicalDefense, s.Priority,
                    s.Traits.ToArray(), s.OwnerEligibility, s.Occlusion, new UnitBehaviorSpec(false, false, true, true), s.KillReward, s.SpecializationCategory);
                return new CombatAttackProfile(definition, profile.Method, profile.OwnedId);
            }).ToArray());
    }
}
