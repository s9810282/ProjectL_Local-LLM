using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement
{
    /// <summary>
    /// 유닛을 칸에 놓을 수 있는지의 공통 물리 조건이다: 보드 안, 살아 있는 구조물·노출된 꼬리·기믹 확정 점유가 없음,
    /// 일반 진입이 막힌 지형(벽·지지 없는 낭떠러지)이 아님. 플레이어 배치·적 재배치·소환·Nexus 증원이 모두 이 함수를 부른다.
    /// 유닛 점유(누구를 빼는지)와 경로별 추가 조건(배치 구역, 플레이어 인접, 레일, 환경 원본, 증원 회피 범위)은 호출자가 명시한다.
    /// 새 물리 점유 종류는 여기에만 더한다(설계 B4, 2026-11-22).
    /// </summary>
    internal static class UnitPlacementCells
    {
        /// <param name="board">보드 크기를 읽는 상태다.</param>
        /// <param name="structures">구조물 점유를 읽는 목록이다. 계산 중 투영된 목록일 수 있다.</param>
        /// <param name="gimmicks">기믹 확정 점유를 읽는 상태다.</param>
        /// <param name="tail">노출된 꼬리 칸(<see cref="TailOccupancy.Cell"/>)이다. 없으면 null이다.</param>
        internal static bool IsPhysicallyOpen(CombatCommandState board, IEnumerable<StructureCombatFacts> structures,
            StageGimmickStateSet gimmicks, CellCoord? tail, MovementEnvironmentFacts environment, EnvironmentSemanticBindings bindings,
            CellCoord cell) =>
            board.IsInside(cell) &&
            tail != cell &&
            !GimmickOccupancyRules.Blocks(gimmicks, cell) &&
            !EnvironmentTerrainRules.BlocksVoluntaryEntry(environment, bindings, cell) &&
            !structures.Any(s => !s.Health.IsDead && s.OccupiedCells.Contains(cell));
    }
}
