using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class SoupItemSpec : ItemEffectSpec
    {
        public int HealPercent { get; }

        public SoupItemSpec(int healPercent)
        {
            if (healPercent < 1 || healPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(healPercent));
            HealPercent = healPercent;
        }
    }
}
