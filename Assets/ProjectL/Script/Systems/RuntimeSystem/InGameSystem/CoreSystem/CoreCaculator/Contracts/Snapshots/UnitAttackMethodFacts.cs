using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots
{
    public enum BasicAttackKind
    {
        Regular = 1,
        Lobbed = 2
    }

    /// <summary>기본 공격 정의의 지정 방식과 벽 정책이다. 지형에 따른 일시적인 벽 통과는 반영하지 않는다.</summary>
    public sealed class UnitAttackMethodFacts
    {
        public TargetingMethodSpec Method { get; }
        public AttackOcclusionSpec Occlusion { get; }
        public BasicAttackKind Kind { get; }

        public UnitAttackMethodFacts(TargetingMethodSpec method, AttackOcclusionSpec occlusion)
        {
            Method = method ?? throw new ArgumentNullException(nameof(method));
            Occlusion = occlusion ?? throw new ArgumentNullException(nameof(occlusion));
            Kind = occlusion.Delivery == AttackWallDelivery.IgnoreWalls ? BasicAttackKind.Lobbed : BasicAttackKind.Regular;
        }
    }
}
