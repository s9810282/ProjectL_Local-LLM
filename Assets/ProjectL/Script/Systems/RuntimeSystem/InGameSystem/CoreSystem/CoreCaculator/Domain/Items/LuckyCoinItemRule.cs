using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    internal sealed class LuckyCoinItemRule : IItemLethalProtectionRule
    {
        public ItemRuleDecision Evaluate(ItemDefinition definition, ItemDamageContext context, int settledHealthLoss)
        {
            if (definition.Effect is not LuckyCoinItemSpec spec)
                throw new InvalidOperationException("행운의 동전 규칙과 효과 명세가 일치해야 합니다.");
            int current = context.Recipient.Health.CurrentHealth;
            if (settledHealthLoss < current || !IncomingItemDamage.IsEligible(definition, context))
                return ItemRuleDecision.NoActivation();

            return ItemRuleDecision.Mitigation(context.Recipient.EntityId, current - Math.Min(current, spec.SurvivalHealth));
        }
    }
}
