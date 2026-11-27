using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat
{
    [Serializable]
    public sealed class LavaEruptionGimmickAuthoring
    {
        [SerializeField] private bool enabled;
        [SerializeField, Min(1)] private int cycleControllerTurns = 3;
        [SerializeField, Min(1)] private int warningLeadControllerTurns = 2;
        [SerializeField, Min(1)] private int minimumCrossCount = 1;
        [SerializeField, Min(1)] private int maximumCrossCount = 3;
        [SerializeField, Min(1)] private int landingRadius = 3;
        [SerializeField, Min(1)] private int maximumHealthLossPercent = 10;
        [SerializeField, Min(1)] private int attackMultiplierPercent = 200;
        [SerializeField, Min(1)] private int attackWindowOwnTurns = 1;

        public LavaEruptionGimmickData ToData() => !enabled ? null : new LavaEruptionGimmickData(
            cycleControllerTurns, warningLeadControllerTurns, minimumCrossCount, maximumCrossCount, landingRadius, maximumHealthLossPercent, attackMultiplierPercent, attackWindowOwnTurns);
    }
}
