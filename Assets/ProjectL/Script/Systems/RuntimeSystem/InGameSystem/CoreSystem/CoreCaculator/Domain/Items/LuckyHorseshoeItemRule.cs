using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    internal sealed class LuckyHorseshoeItemRule : IItemFinalDamageRule
    {
        public ItemRuleDecision Evaluate(ItemDefinition definition, ItemDamageContext context)
        {
            if (definition.Effect is not LuckyHorseshoeItemSpec spec)
                throw new InvalidOperationException("행운의 편자 규칙과 효과 명세가 일치해야 합니다.");
            if (context.DamageBeforeItems == 0 || !IncomingItemDamage.IsEligible(definition, context))
                return ItemRuleDecision.NoActivation();

            int remaining = IncomingItemDamage.ReducePercent(context.DamageBeforeItems, spec.ReductionPercent);
            return ItemRuleDecision.Mitigation(context.Recipient.EntityId, remaining);
        }
    }
}
