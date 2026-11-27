using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using static ProjectL.Tests.Core.CombatItemDirectDamageTests;

namespace ProjectL.Tests.Core
{
    public sealed class CombatItemWaterBucketTests
    {
        private const int Bucket = 7;
        private static readonly ItemDefinition[] Definitions = { new ItemDefinition(Bucket, new WaterBucketItemSpec(2, 50)) };

        [TestCase(false)]
        [TestCase(true)]
        public void SecondOpposingEndSettlesOccupancyLossBeforeBucketGrant(bool absorbed)
        {
            var baseInput = RockfallGimmickTests.At(RockfallGimmickTests.Input(), 3);
            var holder = baseInput.Characters.Single(c => c.EntityId.Value == 2);
            holder = holder.With(health: new HealthStateSnapshot(31, 31),
                items: new CharacterItemState(Bucket, holder.Items.Effects, 1));
            if (absorbed)
                holder = holder.WithStatusEffects(new StatusEffectSet(new AppliedStatus[]
                {
                    new ShieldStatus(new EffectOriginKey(EffectOwnerKind.Item, holder.EntityId.Value, 99, "test"), 10, true, 0)
                }));
            var input = Items(CombatCommandTestData.With(baseInput,
                characters: baseInput.Characters.Select(c => c.EntityId == holder.EntityId ? holder : c).ToArray()), Definitions);
            var turn = new CombatTurnFacts(StagePhase.Combat, CombatControllerPhase.StartingEnemy, 1, 2,
                completedControllerTurnCount: 3);
            var ended = CombatTurnCalculator.Changed(input, input.Characters.ToDictionary(c => c.EntityId),
                input.State.With(turn: turn, phase: CombatFlowPhase.Automatic));
            var gimmicks = new StageGimmickComposition(new IStageGimmickRule[] { new OccupancyDamage(holder.EntityId) });

            var result = CombatTurnCalculator.ResolveEndBoundary(ended, Owner.Player, gimmicks);

            var item = result.Events.OfType<CombatItemEvent>().Single();
            var after = Final(result, holder.EntityId.Value);
            Assert.That(after.Items.EquippedItemKey, Is.Null);
            Assert.That(after.Health.CurrentHealth, Is.EqualTo(absorbed ? 31 : 21));
            Assert.That(item.Reason, Is.EqualTo(absorbed ? ItemEventReason.Activated : ItemEventReason.DamageTaken));
            if (!absorbed)
            {
                Assert.That(after.StatusEffects.Entries.OfType<ShieldStatus>(), Is.Empty);
                return;
            }

            Assert.That(item.AppliedMagnitude, Is.EqualTo(15));
            var projected = CombatCommandComposition.Project(result);
            var damage = CombatDamageApplication.For(projected, projected.Characters.ToDictionary(c => c.EntityId), new List<CombatEvent>());
            var source = new CombatDamageOrigin(holder.Anchor, null);
            Assert.That(damage.Apply(holder.EntityId, CombatDamageKind.EnvironmentDamage, source, 10).ActualHealthLoss, Is.Zero);
            Assert.That(damage.Apply(holder.EntityId, CombatDamageKind.EnvironmentDamage, source, 10).ActualHealthLoss, Is.EqualTo(5));
        }

        [TestCase(20, 0)]
        [TestCase(19, 1)]
        public void OnlyActualHealthLossBreaksBucket(int shield, int expectedLoss)
        {
            var input = Items(Input(20, 100, Bucket), Definitions);
            var holder = input.Characters.Single(c => c.Items.EquippedItemKey == Bucket);
            holder = holder.With(items: new CharacterItemState(Bucket, holder.Items.Effects, 1));
            holder = holder.WithStatusEffects(new StatusEffectSet(new AppliedStatus[]
            {
                new ShieldStatus(new EffectOriginKey(EffectOwnerKind.Item, holder.EntityId.Value, 99, "test"), shield, true, 0)
            }));
            var characters = input.Characters.ToDictionary(c => c.EntityId);
            characters[holder.EntityId] = holder;
            var events = new List<CombatEvent>();
            var damage = CombatDamageApplication.For(input, characters, events);

            var outcome = damage.Apply(holder.EntityId, CombatDamageKind.EnvironmentDamage,
                new CombatDamageOrigin(holder.Anchor, null, 1), 20);

            Assert.That(outcome.ActualHealthLoss, Is.EqualTo(expectedLoss));
            Assert.That(outcome.After.Items.EquippedItemKey, Is.EqualTo(expectedLoss == 0 ? Bucket : (int?)null));
            Assert.That(outcome.After.Items.WaterBucketOpposingTurnEnds, Is.EqualTo(expectedLoss == 0 ? 1 : 0));
            Assert.That(events.OfType<CombatItemEvent>().Select(e => e.Reason),
                Is.EqualTo(expectedLoss == 0 ? Array.Empty<ItemEventReason>() : new[] { ItemEventReason.DamageTaken }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReconstructionDoesNotUndoBucketBreak(bool instantDefeat)
        {
            var holder = ReconstructionTraitTests.Holding(1).With(items: new CharacterItemState(Bucket, Array.Empty<ItemTemporaryEffect>(), 1));
            var input = Items(ReconstructionTraitTests.Input(1, holder: holder), Definitions);
            var damage = CombatDamageApplication.For(input, input.Characters.ToDictionary(c => c.EntityId), new List<CombatEvent>());
            var origin = new CombatDamageOrigin(null, input.ActorId, 1);

            var outcome = instantDefeat ? damage.Defeat(holder.EntityId, origin) :
                damage.Apply(holder.EntityId, CombatDamageKind.OrdinaryAttack, origin, 20);

            Assert.That(outcome.ActualHealthLoss, Is.EqualTo(5));
            Assert.That(outcome.After.Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(outcome.After.Items.EquippedItemKey, Is.Null);
            Assert.That(damage.Events.OfType<CombatCharacterEvent>().Select(e => e.Kind), Does.Contain(CombatEventKind.Reconstructed));
            Assert.That(damage.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.DamageTaken));
        }

        [Test]
        public void LavaEruptionBreaksBucketEvenWithAFullNumericShield()
        {
            var center = new CellCoord(3, 3);
            var baseInput = LavaEruptionGimmickTests.Warned(center, center);
            var holder = baseInput.Characters.Single(c => c.EntityId == baseInput.ActorId);
            holder = holder.With(items: new CharacterItemState(Bucket, holder.Items.Effects, 1));
            holder = holder.WithStatusEffects(new StatusEffectSet(new AppliedStatus[]
            {
                new ShieldStatus(new EffectOriginKey(EffectOwnerKind.Item, holder.EntityId.Value, 99, "test"), 20, true, 0)
            }));
            var input = Items(CombatCommandTestData.With(baseInput,
                characters: baseInput.Characters.Select(c => c.EntityId == holder.EntityId ? holder : c).ToArray()), Definitions);

            var result = LavaEruptionGimmickTests.At(input, 3, StageGimmickBoundaryPhase.Scheduled);

            var after = LavaEruptionGimmickTests.Actor(result);
            Assert.That(result.Events.OfType<CombatLavaEruptionLaunchEvent>().Single().HealthLoss, Is.EqualTo(10));
            Assert.That(after.Items.EquippedItemKey, Is.Null);
            Assert.That(after.StatusEffects.Entries.OfType<ShieldStatus>().Single().RemainingBudget, Is.EqualTo(20));
            Assert.That(result.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.DamageTaken));
        }

        [Test]
        public void ReserveHealthNormalizationPreservesOccupiedSlotProgress()
        {
            var holder = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(4, 3), Owner.Enemy)
                .With(health: new HealthStateSnapshot(110, 110), temporaryMaxHealthBonus: 10,
                    items: new CharacterItemState(Bucket, Array.Empty<ItemTemporaryEffect>(), 1));

            var after = CombatPlacementCalculator.Location(holder, CharacterRuntimeArea.EnemyWaiting, null, null, null);

            Assert.That(after.Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(after.Items.EquippedItemKey, Is.EqualTo(Bucket));
            Assert.That(after.Items.WaterBucketOpposingTurnEnds, Is.EqualTo(1));
        }

        private sealed class OccupancyDamage : IStageGimmickRule
        {
            private readonly EntityId _recipient;

            internal OccupancyDamage(EntityId recipient) => _recipient = recipient;

            public StageGimmickKey Key => StageGimmickKey.Rockfall;
            public bool RunsAt(StageGimmickBoundaryPhase phase) => phase == StageGimmickBoundaryPhase.EndOccupancy;
            public object CaptureForecastReads(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id) => null;
            public StageGimmickState Initialize(CombatCommandState state, StageGimmickSpec definition, StageGimmickId id,
                ref uint randomState) => throw new NotSupportedException();
            public IEnumerator<HazardCellFact?> EnumerateForecast(CombatCommandInput input, StageGimmickSpec definition,
                StageGimmickId id, long lastBoundaryCount) => throw new NotSupportedException();

            public CombatCommandTransition TryAdvance(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id,
                StageGimmickBoundary? boundary)
            {
                var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId), new List<CombatEvent>());
                projection.ChangeHealth(new MovementHealthRequest(_recipient, 10), false);
                return projection.Complete();
            }
        }
    }
}
