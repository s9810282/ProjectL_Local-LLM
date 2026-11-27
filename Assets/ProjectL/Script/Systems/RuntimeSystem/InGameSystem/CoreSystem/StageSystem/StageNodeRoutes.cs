using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.StageSystem
{
    /// <summary>
    /// 스테이지(정의의 StageType·맵 역할)와 생성된 노드가 어느 진입 경로로 들어가는지의 유일한 판정이다.
    /// 노드 요청 분기·상점·회복·전투·개발 이동·챕터 이어가기가 모두 이 함수를 부른다. 새 경로나 경로 조건은 여기서만 바꾼다(설계 C3).
    /// 그래프 생성의 출현 종류(<c>ChapterStageKind</c>, 일반 상점과 강화를 나눔)는 생성기가 상세 형식으로 따로 정한다.
    /// </summary>
    internal static class StageNodeRoutes
    {
        /// <summary>일반 상점·강화 상점. 강화도 상점 진입(훈련)을 쓴다.</summary>
        internal static bool IsShop(StageType type, StageMapRole role) => type == StageType.Shop && role == StageMapRole.Regular;

        /// <summary>보스가 아닌 회복 노드.</summary>
        internal static bool IsRecovery(StageType type, StageMapRole role) => type == StageType.Event && role != StageMapRole.Boss;

        /// <summary>보스가 아닌 전투 노드.</summary>
        internal static bool IsRegularCombat(StageType type, StageMapRole role) => type == StageType.Combat && role == StageMapRole.Regular;

        /// <summary>보스 전투 노드. 보스는 전투로만 진입한다.</summary>
        internal static bool IsBossCombat(StageType type, StageMapRole role) => type == StageType.Combat && role == StageMapRole.Boss;

        // 시작 노드는 스테이지가 없어(키 0) StageType 기본값(Event)을 가진다. 노드 판정은 키 0을 늘 거른다.
        internal static bool IsShop(StageProgressData node) => node.StageKey != 0 && IsShop(node.StageType, node.MapRole);
        internal static bool IsRecovery(StageProgressData node) => node.StageKey != 0 && IsRecovery(node.StageType, node.MapRole);
        internal static bool IsRegularCombat(StageProgressData node) =>
            node.StageKey != 0 && IsRegularCombat(node.StageType, node.MapRole);
        internal static bool IsBossCombat(StageProgressData node) => node.StageKey != 0 && IsBossCombat(node.StageType, node.MapRole);
    }
}
