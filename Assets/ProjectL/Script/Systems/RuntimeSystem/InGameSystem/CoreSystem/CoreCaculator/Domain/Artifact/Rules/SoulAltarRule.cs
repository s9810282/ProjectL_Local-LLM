using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Artifact.Rules
{
    internal sealed class SoulAltarRule : ICombatEffectRule
    {
        internal SoulGrowthAmounts Amounts { get; }
        internal int DurationFactionTurns { get; }

        internal SoulAltarRule(SoulGrowthAmounts amounts, int durationFactionTurns)
        {
            if (durationFactionTurns <= 0)
                throw new ArgumentOutOfRangeException(nameof(durationFactionTurns));

            Amounts = new SoulGrowthAmounts(
                amounts.AttackBonus,
                amounts.MaxHealthBonus,
                amounts.HealAmount);
            DurationFactionTurns = durationFactionTurns;
        }

        internal bool CanSpawn(bool inCombat, bool isEnemyUnitDeath)
        {
            return inCombat && isEnemyUnitDeath;
        }
    }
}
