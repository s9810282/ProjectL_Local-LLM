using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items
{
    internal sealed class MoneyBagVictoryRule : IItemRule
    {
        internal CharacterCombatFacts Pay(CharacterCombatFacts holder, int itemKey, int bonus, List<CombatEvent> events)
        {
            events.Add(new CombatItemEvent(itemKey, holder.EntityId, holder.EntityId, ItemEventStage.VictorySettlement,
                ItemEventReason.Activated, bonus, itemKey, null, activationKind: ItemActivationKind.GoldBonus));
            return ItemLifetimeCalculator.DiscardEquipment(holder);
        }
    }
}
