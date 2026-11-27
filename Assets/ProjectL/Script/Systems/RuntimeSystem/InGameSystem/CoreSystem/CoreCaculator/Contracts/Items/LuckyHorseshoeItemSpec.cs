using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class LuckyHorseshoeItemSpec : ItemEffectSpec
    {
        public int ReductionPercent { get; }

        public LuckyHorseshoeItemSpec(int reductionPercent)
        {
            if (reductionPercent < 1 || reductionPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(reductionPercent));
            ReductionPercent = reductionPercent;
        }
    }
}
