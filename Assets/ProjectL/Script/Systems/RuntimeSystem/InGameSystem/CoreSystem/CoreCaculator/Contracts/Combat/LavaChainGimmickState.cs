using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class LavaChainGimmickState : StageGimmickState
    {
        private static readonly IReadOnlyList<CellCoord> NoPath = Array.AsReadOnly(Array.Empty<CellCoord>());
        private readonly IReadOnlyList<CellCoord> _blockingCells;

        public CellCoord HeadCell { get; }
        public bool IsWarning { get; }
        public CellCoord? Heading { get; }

        /// <summary>
        /// 경고 시점에 머리가 지나갈 것으로 예고한 칸입니다(머리 칸 제외, 머리 쪽부터). 발동과 같은 막힘 규칙으로 경고 때 한 번 정하며,
        /// 경고와 발동 사이에 벽·구조물이 바뀌면 실제 경로와 다를 수 있습니다. 유닛은 경로를 막지 않습니다. 경고가 아니거나 방향이 없으면 비어 있습니다.
        /// </summary>
        public IReadOnlyList<CellCoord> WarningPath { get; }

        /// <summary>발동 사이에 남는 머리 칸 하나다. 확장 중인 사슬 칸은 해석 중 임시 예약이며 여기에 없다.</summary>
        public override IReadOnlyList<CellCoord> BlockingCells => _blockingCells;

        public LavaChainGimmickState(StageGimmickId id, CellCoord headCell, long nextBoundaryCount,
            bool isWarning = false, CellCoord? heading = null, IReadOnlyList<CellCoord> warningPath = null)
            : base(id, StageGimmickKey.LavaChain, nextBoundaryCount)
        {
            if (headCell.X < 0 || headCell.Y < 0) throw new ArgumentOutOfRangeException(nameof(headCell));
            if (!isWarning && heading.HasValue || heading is CellCoord step &&
                (step == CellCoord.Zero || step.X < -1 || step.X > 1 || step.Y < -1 || step.Y > 1))
                throw new ArgumentException("사슬 진행 방향은 경고 중의 유효한 8방향이어야 합니다.", nameof(heading));
            HeadCell = headCell;
            IsWarning = isWarning;
            Heading = heading;
            WarningPath = CopyPath(headCell, heading, warningPath);
            _blockingCells = Array.AsReadOnly(new[] { headCell });
        }

        private static IReadOnlyList<CellCoord> CopyPath(CellCoord head, CellCoord? heading, IReadOnlyList<CellCoord> path)
        {
            if (path == null || path.Count == 0) return NoPath;
            if (heading is not CellCoord step)
                throw new ArgumentException("예고 경로는 방향이 정해진 경고에만 있습니다.", nameof(path));
            var copy = new CellCoord[path.Count];
            var expected = head;
            for (int i = 0; i < copy.Length; i++)
            {
                expected += step;
                if (path[i] != expected)
                    throw new ArgumentException("예고 경로는 머리에서 진행 방향으로 이어진 칸이어야 합니다.", nameof(path));
                copy[i] = expected;
            }
            return Array.AsReadOnly(copy);
        }

        internal void ValidateBoard(int width, int height)
        {
            if (HeadCell.X >= width || HeadCell.Y >= height)
                throw new InvalidOperationException("사슬 머리가 보드 밖입니다.");
        }

        // 예고 경로는 머리·방향에서 이어진 칸이라(생성자 검사) 머리·방향·길이가 같으면 칸도 같습니다.
        public override bool SameValues(StageGimmickState other) => other is LavaChainGimmickState state &&
            Id == state.Id && HeadCell == state.HeadCell && IsWarning == state.IsWarning && Heading == state.Heading &&
            NextBoundaryCount == state.NextBoundaryCount && WarningPath.Count == state.WarningPath.Count;
    }
}
