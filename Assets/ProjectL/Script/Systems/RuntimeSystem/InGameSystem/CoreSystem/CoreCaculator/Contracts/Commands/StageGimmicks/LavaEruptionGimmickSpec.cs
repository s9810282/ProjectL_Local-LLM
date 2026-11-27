using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks
{
    public sealed class LavaEruptionGimmickSpec : StageGimmickSpec
    {
        public int CycleControllerTurns { get; }
        public int WarningLeadControllerTurns { get; }
        public int MinimumCrossCount { get; }
        public int MaximumCrossCount { get; }
        public int LandingRadius { get; }
        public int MaximumHealthLossPercent { get; }
        public int AttackMultiplierPercent { get; }
        public int AttackWindowOwnTurns { get; }

        public LavaEruptionGimmickSpec(int cycleControllerTurns, int warningLeadControllerTurns, int minimumCrossCount,
            int maximumCrossCount, int landingRadius, int maximumHealthLossPercent, int attackMultiplierPercent, int attackWindowOwnTurns)
            : base(StageGimmickKey.LavaEruption)
        {
            if (cycleControllerTurns < 1) throw new ArgumentOutOfRangeException(nameof(cycleControllerTurns));
            if (warningLeadControllerTurns < 1 || warningLeadControllerTurns >= cycleControllerTurns)
                throw new ArgumentOutOfRangeException(nameof(warningLeadControllerTurns));
            if (minimumCrossCount < 1) throw new ArgumentOutOfRangeException(nameof(minimumCrossCount));
            if (maximumCrossCount < minimumCrossCount) throw new ArgumentOutOfRangeException(nameof(maximumCrossCount));
            if (landingRadius < 1) throw new ArgumentOutOfRangeException(nameof(landingRadius));
            if (maximumHealthLossPercent < 1 || maximumHealthLossPercent > 100) throw new ArgumentOutOfRangeException(nameof(maximumHealthLossPercent));
            if (attackMultiplierPercent <= 100) throw new ArgumentOutOfRangeException(nameof(attackMultiplierPercent));
            if (attackWindowOwnTurns < 1) throw new ArgumentOutOfRangeException(nameof(attackWindowOwnTurns));
            CycleControllerTurns = cycleControllerTurns;
            WarningLeadControllerTurns = warningLeadControllerTurns;
            MinimumCrossCount = minimumCrossCount;
            MaximumCrossCount = maximumCrossCount;
            LandingRadius = landingRadius;
            MaximumHealthLossPercent = maximumHealthLossPercent;
            AttackMultiplierPercent = attackMultiplierPercent;
            AttackWindowOwnTurns = attackWindowOwnTurns;
        }
    }
}
