using System;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    public sealed class SoupItemRule : IItemAttackCompletedRule
    {
        private static readonly HostilityPolicy Hostility = new HostilityPolicy();

        public ItemRuleDecision Evaluate(ItemDefinition definition, ItemAttackContext context)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (definition.Effect is not SoupItemSpec spec)
                throw new InvalidOperationException("수프 규칙과 효과 명세가 일치해야 합니다.");
            var holder = context.Holder;
            if (holder.Health.IsDead || holder.Items.EquippedItemKey != definition.Key)
                return ItemRuleDecision.NoActivation();

            var enemies = context.FinalCharacters.Where(c => Hostility.AreHostile(holder.Owner, c.Owner))
                .Select(c => c.EntityId).ToHashSet();
            var contacts = context.DirectHits.Where(hit => enemies.Contains(hit.TargetId)).ToArray();
            if (contacts.Length == 0) return ItemRuleDecision.NoActivation();
            // 치명타와 반복 타격도 실제 손실을 전부 더한 뒤 한 번만 내림한다.
            decimal loss = contacts.Sum(hit => (decimal)hit.ActualHealthLoss);
            int requested = (int)Math.Min(int.MaxValue, loss * spec.HealPercent / 100);
            return ItemRuleDecision.Heal(holder.EntityId, requested);
        }
    }
}
