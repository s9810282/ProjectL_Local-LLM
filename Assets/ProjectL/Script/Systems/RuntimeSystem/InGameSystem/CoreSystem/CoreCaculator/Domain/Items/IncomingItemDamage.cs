using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    internal static class IncomingItemDamage
    {
        private static readonly HostilityPolicy Hostility = new();

        internal static bool IsEligible(ItemDefinition definition, ItemDamageContext context) =>
            context.Recipient.Items.EquippedItemKey == definition.Key && !context.Recipient.Health.IsDead &&
            CombatDamageKinds.SupportsAttackItems(context.Kind) && context.Attacker != null &&
            Hostility.AreHostile(context.Attacker.Owner, context.Recipient.Owner);

        internal static int ReducePercent(int damage, int reductionPercent) =>
            (int)((long)damage * (100 - reductionPercent) / 100);
    }
}
