using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat
{
    public sealed class LavaEruptionGimmickData
    {
        public int CycleControllerTurns { get; }
        public int WarningLeadControllerTurns { get; }
        public int MinimumCrossCount { get; }
        public int MaximumCrossCount { get; }
        public int LandingRadius { get; }
        public int MaximumHealthLossPercent { get; }
        public int AttackMultiplierPercent { get; }
        public int AttackWindowOwnTurns { get; }

        public LavaEruptionGimmickData(int cycleControllerTurns, int warningLeadControllerTurns, int minimumCrossCount,
            int maximumCrossCount, int landingRadius, int maximumHealthLossPercent, int attackMultiplierPercent, int attackWindowOwnTurns)
        {
            var validated = new LavaEruptionGimmickSpec(cycleControllerTurns, warningLeadControllerTurns, minimumCrossCount,
                maximumCrossCount, landingRadius, maximumHealthLossPercent, attackMultiplierPercent, attackWindowOwnTurns);
            CycleControllerTurns = validated.CycleControllerTurns;
            WarningLeadControllerTurns = validated.WarningLeadControllerTurns;
            MinimumCrossCount = validated.MinimumCrossCount;
            MaximumCrossCount = validated.MaximumCrossCount;
            LandingRadius = validated.LandingRadius;
            MaximumHealthLossPercent = validated.MaximumHealthLossPercent;
            AttackMultiplierPercent = validated.AttackMultiplierPercent;
            AttackWindowOwnTurns = validated.AttackWindowOwnTurns;
        }
    }
}
