using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public static class NexusReinforcementGeometry
    {
        /// <summary>준비된 넥서스의 기하 범위다. 현재 배치와 풀의 남은 수량은 읽지 않는다.</summary>
        public static IReadOnlyList<CellCoord> Area(CombatCommandState state, NexusReinforcementSpec spec) =>
            Area(state, spec, Array.Empty<CharacterCombatFacts>());

        /// <summary>같은 시점의 상태에서 살아 있는 증원 원본의 점유 칸을 기준으로 범위를 구한다.</summary>
        public static IReadOnlyList<CellCoord> Area(CombatCommandState state, NexusReinforcementSpec spec,
            IReadOnlyList<CharacterCombatFacts> characters)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (spec == null || !state.Reinforcements.IsEnabled || state.Phase is CombatFlowPhase.None or CombatFlowPhase.Finished)
                return Array.Empty<CellCoord>();

            var cells = SourceCells(state, characters);
            return cells.Count == 0 ? cells : Area(cells, spec.RangePadding, state.BoardWidth, state.BoardHeight);
        }

        public static IReadOnlyList<CellCoord> SourceCells(CombatCommandState state, IReadOnlyList<CharacterCombatFacts> characters)
        {
            var source = state.Reinforcements.NexusId;
            if (state.Objective.Kind == BattleObjectiveKind.DesignatedBossDefeated)
                return source == state.Objective.TargetEntityId ? LivingBossCells(source, characters) : Array.Empty<CellCoord>();
            var nexus = state.Structures.SingleOrDefault(s => s.EntityId == source && s.Owner == Owner.Enemy &&
                s.Definition.Key == EntityKey.Structure_Headquarters && !s.Health.IsDead);
            return nexus?.OccupiedCells ?? Array.Empty<CellCoord>();
        }

        internal static IReadOnlyList<CellCoord> LivingBossCells(EntityId source, IReadOnlyList<CharacterCombatFacts> characters) =>
            characters.SingleOrDefault(c => c.EntityId == source && c.Owner == Owner.Enemy &&
                c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead)?.OccupiedCells ?? Array.Empty<CellCoord>();

        /// <summary>실제 점유 범위에서 바깥으로 넓힌 뒤 보드와 겹치는 칸을 Y, X 순서로 반환한다.</summary>
        public static IReadOnlyList<CellCoord> Area(StructureCombatFacts nexus, int rangePadding, int boardWidth, int boardHeight)
        {
            if (nexus == null)
                throw new ArgumentNullException(nameof(nexus));
            return Area(nexus.OccupiedCells, rangePadding, boardWidth, boardHeight);
        }

        private static IReadOnlyList<CellCoord> Area(IReadOnlyList<CellCoord> cells, int rangePadding, int boardWidth, int boardHeight)
        {
            if (rangePadding < 1)
                throw new ArgumentOutOfRangeException(nameof(rangePadding));
            if (boardWidth < 1)
                throw new ArgumentOutOfRangeException(nameof(boardWidth));
            if (boardHeight < 1)
                throw new ArgumentOutOfRangeException(nameof(boardHeight));

            var occupied = new HashSet<CellCoord>(cells);
            long minX = Math.Max(0L, (long)occupied.Min(cell => cell.X) - rangePadding);
            long maxX = Math.Min(boardWidth - 1L, (long)occupied.Max(cell => cell.X) + rangePadding);
            long minY = Math.Max(0L, (long)occupied.Min(cell => cell.Y) - rangePadding);
            long maxY = Math.Min(boardHeight - 1L, (long)occupied.Max(cell => cell.Y) + rangePadding);

            var result = new List<CellCoord>();
            for (long y = minY; y <= maxY; y++)
                for (long x = minX; x <= maxX; x++)
                {
                    var cell = new CellCoord((int)x, (int)y);
                    if (!occupied.Contains(cell))
                        result.Add(cell);
                }

            return result.AsReadOnly();
        }
    }
}
