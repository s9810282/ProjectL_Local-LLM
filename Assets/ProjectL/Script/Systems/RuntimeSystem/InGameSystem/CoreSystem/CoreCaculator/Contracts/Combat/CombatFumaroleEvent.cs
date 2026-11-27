using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>턴 종료 시 한 대상에 확정된 분기공 원본과 추첨·직접 손실·보호막 지급입니다.</summary>
    public sealed class CombatFumaroleEvent : CombatEvent, IEnvironmentRandomEvidence
    {
        public StaticTerrainFact Terrain { get; }
        public EntityId RecipientId { get; }
        public int RollIndex { get; }
        public FumaroleRoll Roll => Terrain.EndOccupancy.FumaroleRolls[RollIndex];
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }
        public HealthStateSnapshot BeforeLoss { get; }
        public HealthStateSnapshot FinalHealth { get; }
        public int ActualHealthLoss { get; }
        public int ShieldGranted { get; }

        internal CombatFumaroleEvent(StaticTerrainFact terrain, EntityId recipient, int index, uint beforeRandom,
            uint afterRandom, HealthStateSnapshot before, HealthStateSnapshot final, int loss, int grant)
            : base(CombatEventKind.FumaroleResolved)
        {
            Terrain = terrain;
            RecipientId = recipient;
            RollIndex = index;
            ExpectedRandomState = beforeRandom;
            FinalRandomState = afterRandom;
            BeforeLoss = before;
            FinalHealth = final;
            ActualHealthLoss = loss;
            ShieldGranted = grant;
        }
    }
}
