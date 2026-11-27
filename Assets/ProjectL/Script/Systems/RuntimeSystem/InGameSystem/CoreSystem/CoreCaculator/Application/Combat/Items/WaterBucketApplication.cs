using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items
{
    internal sealed class WaterBucketApplication : IFactionTurnEndItemRule
    {
        public bool CanSettle(CharacterCombatFacts holder, Owner endedSide) => holder.Owner != endedSide;

        public void Settle(MovementProjection projection, CharacterCombatFacts holder, ItemDefinition definition)
        {
            var spec = (WaterBucketItemSpec)definition.Effect;
            int completed = checked(holder.Items.WaterBucketOpposingTurnEnds + 1);
            if (completed < spec.OpposingTurnEnds)
            {
                var progressed = holder.With(items: new CharacterItemState(definition.Key, holder.Items.Effects, completed));
                projection.MergeCharacter(new CharacterStateChange(holder, progressed));
                CombatCommandEvents.TraitState(projection.Events, holder, progressed);
                return;
            }

            int capacity = checked((int)((long)holder.Health.MaxHealth * spec.ShieldPercent / 100));
            var origin = new EffectOriginKey(EffectOwnerKind.Item, holder.EntityId.Value, definition.Key, "water-bucket");
            var shield = new ShieldStatus(origin, capacity, true, projection.Input.State.Turn.CompletedControllerTurnCount);
            var granted = ItemLifetimeCalculator.DiscardEquipment(holder)
                .WithStatusEffects(AppliedStatusRules.Apply(holder.StatusEffects, shield));
            projection.MergeCharacter(new CharacterStateChange(holder, granted));
            CombatCommandEvents.TraitState(projection.Events, holder, granted);
            projection.Events.Add(CombatItemEvent.GrantedShieldAtTurnEnd(definition.Key, holder.EntityId, capacity));
        }

        /// <summary>실제로 정산한 피해 손실만 받습니다. 재구성 회복이나 위치 체력 정규화와 합산하지 않습니다.</summary>
        internal static CharacterCombatFacts DiscardAfterHealthLoss(IReadOnlyList<ItemDefinition> definitions,
            CharacterCombatFacts final, int actualHealthLoss, List<CombatEvent> events)
        {
            if (actualHealthLoss <= 0 || CombatItemResolver.EquippedDefinition(definitions, final) is not
                { Effect: WaterBucketItemSpec } definition)
                return final;

            events.Add(CombatItemEvent.DiscardedByDamage(definition.Key, final.EntityId));
            return ItemLifetimeCalculator.DiscardEquipment(final);
        }
    }
}
