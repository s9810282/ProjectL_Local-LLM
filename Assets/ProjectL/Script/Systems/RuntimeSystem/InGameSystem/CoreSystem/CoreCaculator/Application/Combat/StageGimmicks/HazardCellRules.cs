using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>위험 기믹이 노리거나 떨어질 칸에서 빼는 것이다. 기믹마다 고른 조합을 자기 규칙에 상수로 둔다.</summary>
    [Flags]
    internal enum HazardCellBlockers
    {
        None = 0,
        /// <summary>살아 있는 구조물(기둥 포함)의 칸.</summary>
        LivingStructures = 1 << 0,
        /// <summary>일반 진입이 막힌 지형: 벽과 지지 없는 낭떠러지.</summary>
        VoluntaryBlockedTerrain = 1 << 1,
        /// <summary>기믹 확정 점유(용암 사슬 머리 등).</summary>
        GimmickOccupancy = 1 << 2,
        /// <summary>이동 플랫폼이 지금 덮은 칸.</summary>
        MovingPlatforms = 1 << 3,
    }

    /// <summary>
    /// 위험 기믹(운석·용암 분출·낙석)이 경고·낙하 칸을 고를 때 빼는 칸의 공통 판정이다.
    /// 무엇을 빼는지는 기믹이 <see cref="HazardCellBlockers"/>로 정하고, 같은 기믹의 실행·게시 검증·예보가 같은 조합을 쓴다.
    /// 용암 사슬의 머리 정지 칸과 백염의 이동 판(이동 규칙)은 표적 선정이 아니라서 여기에 넣지 않는다(설계 B1, 2026-11-22).
    /// </summary>
    internal static class HazardCellRules
    {
        internal static HashSet<CellCoord> BlockedCells(HazardCellBlockers blockers, IEnumerable<StructureCombatFacts> structures,
            MovementEnvironmentFacts environment, EnvironmentSemanticBindings bindings, StageGimmickStateSet gimmicks)
        {
            var blocked = new HashSet<CellCoord>();
            if ((blockers & HazardCellBlockers.LivingStructures) != 0)
                foreach (var structure in structures)
                    if (!structure.Health.IsDead) blocked.UnionWith(structure.OccupiedCells);
            if ((blockers & HazardCellBlockers.VoluntaryBlockedTerrain) != 0)
                foreach (var cell in EnvironmentTerrainRules.VoluntaryBlockedCellSteps(environment, bindings))
                    if (cell.HasValue) blocked.Add(cell.Value);
            if ((blockers & HazardCellBlockers.GimmickOccupancy) != 0)
                blocked.UnionWith(GimmickOccupancyRules.BlockingCells(gimmicks));
            if ((blockers & HazardCellBlockers.MovingPlatforms) != 0)
                blocked.UnionWith(environment.Tiles.OfType<MovingPlatformFact>().SelectMany(p => p.OccupiedCells));
            return blocked;
        }
    }
}
