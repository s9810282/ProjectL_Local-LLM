using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class WaterBucketItemSpec : ItemEffectSpec
    {
        public int OpposingTurnEnds { get; }
        public int ShieldPercent { get; }

        public WaterBucketItemSpec(int opposingTurnEnds, int shieldPercent)
        {
            if (opposingTurnEnds < 1)
                throw new ArgumentOutOfRangeException(nameof(opposingTurnEnds));
            if (shieldPercent < 1 || shieldPercent > 100)
                throw new ArgumentOutOfRangeException(nameof(shieldPercent));

            OpposingTurnEnds = opposingTurnEnds;
            ShieldPercent = shieldPercent;
        }
    }
}
