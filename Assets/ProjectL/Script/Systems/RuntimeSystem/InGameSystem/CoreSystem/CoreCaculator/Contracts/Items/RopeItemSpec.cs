using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class RopeItemSpec : ItemEffectSpec
    {
        public int BindTurns { get; }

        public RopeItemSpec(int bindTurns)
        {
            if (bindTurns < 1) throw new ArgumentOutOfRangeException(nameof(bindTurns));
            BindTurns = bindTurns;
        }
    }
}
