using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class LuckyCoinItemSpec : ItemEffectSpec
    {
        public int SurvivalHealth { get; }

        public LuckyCoinItemSpec(int survivalHealth)
        {
            if (survivalHealth < 1)
                throw new ArgumentOutOfRangeException(nameof(survivalHealth));
            SurvivalHealth = survivalHealth;
        }
    }
}
