using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    public sealed class MoneyBagItemSpec : ItemEffectSpec
    {
        public int Multiplier { get; }

        public MoneyBagItemSpec(int multiplier)
        {
            if (multiplier < 1)
                throw new ArgumentOutOfRangeException(nameof(multiplier));
            Multiplier = multiplier;
        }

        public int BonusGold(int earnedKillGold)
        {
            if (earnedKillGold < 0)
                throw new ArgumentOutOfRangeException(nameof(earnedKillGold));
            return checked(earnedKillGold * (Multiplier - 1));
        }
    }
}
