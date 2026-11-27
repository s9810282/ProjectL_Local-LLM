using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items;
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items
{
    public static class CombatItemResolver
    {
        private static readonly ItemRuleRegistry Rules = ItemRuleRegistry.CreateDefault();

        /// <summary>소지자가 장착한 아이템의 정의다. 빈 슬롯은 null이며, 정의 목록에 없는 키는 상태 오류다.</summary>
        internal static ItemDefinition EquippedDefinition(IReadOnlyList<ItemDefinition> definitions, CharacterCombatFacts holder)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            if (holder == null) throw new ArgumentNullException(nameof(holder));
            if (!holder.Items.EquippedItemKey.HasValue) return null;
            return definitions.SingleOrDefault(d => d.Key == holder.Items.EquippedItemKey.Value)
                ?? throw new InvalidOperationException("장착한 아이템 정의가 없습니다.");
        }

        public static ItemRuleDecision BeforeDamage(ItemDefinition definition, ItemDamageContext context)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            return Rules.GetRequired(definition.Effect) is IItemFinalDamageRule rule
                ? rule.Evaluate(definition, context)
                : ItemRuleDecision.NoActivation();
        }

        internal static ItemRuleDecision PreventLethalDamage(ItemDefinition definition, ItemDamageContext context, int settledHealthLoss) =>
            Rules.GetRequired(definition.Effect) is IItemLethalProtectionRule rule
                ? rule.Evaluate(definition, context, settledHealthLoss)
                : ItemRuleDecision.NoActivation();

        public static ItemRuleDecision AfterDamage(ItemDefinition definition, ItemAfterDamageContext context)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            return Rules.GetRequired(definition.Effect) is IItemAfterDamageRule rule
                ? rule.Evaluate(definition, context)
                : ItemRuleDecision.NoActivation();
        }

        internal static int PayVictoryBonus(CombatCommandInput input, StageOutcomeSnapshot outcome,
            Dictionary<EntityId, CharacterCombatFacts> projected, List<CombatEvent> events, int totalKillGold)
        {
            if (!MoneyBagVictoryEligibility.IsEligibleOutcome(input, outcome) ||
                MoneyBagVictoryEligibility.FindHolder(projected.Values, input.ItemDefinitions, totalKillGold) is not { } winner ||
                winner.BonusGold == 0)
                return 0;

            var rule = (MoneyBagVictoryRule)Rules.GetRequired(winner.Spec);
            projected[winner.HolderId] = rule.Pay(projected[winner.HolderId], winner.ItemKey, winner.BonusGold, events);
            return winner.BonusGold;
        }

        public static ItemRuleDecision AfterOrdinaryAttack(ItemDefinition definition, ItemAttackContext context) =>
            AfterAttack(definition, context);

        public static ItemRuleDecision AfterAttack(ItemDefinition definition, ItemAttackContext context)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            return Rules.GetRequired(definition.Effect) is IItemAttackCompletedRule rule
                ? rule.Evaluate(definition, context)
                : ItemRuleDecision.NoActivation(context.RandomState);
        }
    }
}
