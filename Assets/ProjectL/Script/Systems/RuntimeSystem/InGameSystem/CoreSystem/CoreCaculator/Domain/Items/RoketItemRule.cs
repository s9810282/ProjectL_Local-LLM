using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    public sealed class RoketItemRule : IItemFinalDamageRule
    {
        public ItemRuleDecision Evaluate(ItemDefinition definition, ItemDamageContext context)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (!(definition.Effect is RoketItemSpec spec))
                throw new InvalidOperationException("로켓 규칙과 효과 명세가 일치해야 합니다.");

            var holder = context.Recipient;
            if (!IncomingItemDamage.IsEligible(definition, context) ||
                (long)context.DamageBeforeItems * 100 < (long)holder.Health.MaxHealth * spec.TriggerDamagePercent)
                return ItemRuleDecision.NoActivation();

            int remaining = IncomingItemDamage.ReducePercent(context.DamageBeforeItems, spec.ReductionPercent);
            return ItemRuleDecision.Mitigation(holder.EntityId, remaining);
        }
    }
}
