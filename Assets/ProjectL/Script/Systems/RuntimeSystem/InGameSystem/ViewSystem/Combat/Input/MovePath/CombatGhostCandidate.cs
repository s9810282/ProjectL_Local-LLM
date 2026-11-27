using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.MovePath
{
    /// <summary>
    /// 승인된 클릭 이동 후보 하나입니다(고스트 공격 설계 GA4, 계획 TP-4). 공격 입력은 이 값을 "행위자 자리 출처"로 받아,
    /// 그 경로로 이동했다고 보고 예상 정지 칸에서 공격 범위·조준·궤적을 계산합니다.
    /// </summary>
    internal readonly struct CombatGhostCandidate
    {
        internal CombatGhostCandidate(EntityId actorId, MovementPath path, CellCoord stop)
        {
            if (actorId.IsEmpty) throw new ArgumentException("고스트 행위자가 비어 있습니다.", nameof(actorId));
            ActorId = actorId;
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Stop = stop;
        }

        internal EntityId ActorId { get; }

        /// <summary>Core 견적이 승인한 요청 경로입니다. 이동 뒤 공격 미리보기와 이동 명령이 같은 경로를 씁니다.</summary>
        internal MovementPath Path { get; }

        /// <summary>
        /// 공격 기준 칸입니다: Core가 이동을 끝까지(공개 시점) 투영한 행위자 자리이고, 없으면 견적의 예상 정지 칸입니다.
        /// 강제 이동·중단·위치 이동(토네이도 등)이 보이면 클릭한 칸과 다를 수 있습니다.
        /// </summary>
        internal CellCoord Stop { get; }

        internal CellCoord Origin => Path.Origin;
        internal bool IsInitialized => Path != null;
    }
}
