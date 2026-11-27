using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class LavaEruptionGimmickState : StageGimmickState
    {
        public IReadOnlyList<CellCoord> WarnedCenters { get; }
        public IReadOnlyList<CellCoord> WarningCells { get; }

        public LavaEruptionGimmickState(StageGimmickId id, long nextBoundaryCount, IReadOnlyList<CellCoord> warnedCenters)
            : base(id, StageGimmickKey.LavaEruption, nextBoundaryCount)
        {
            WarnedCenters = CopyCells(warnedCenters, true);
            var cells = WarnedCenters.SelectMany(Cross).ToArray();
            if (cells.Any(c => c.X < 0 || c.Y < 0) || cells.Distinct().Count() != cells.Length)
                throw new ArgumentException("분출 십자 칸은 음수이거나 서로 겹칠 수 없습니다.", nameof(warnedCenters));
            WarningCells = Array.AsReadOnly(cells);
        }

        /// <summary>고정된 중심·동서남북 다섯 칸이다. 차단 점유는 만들지 않는다.</summary>
        public static IReadOnlyList<CellCoord> Cross(CellCoord center) => Array.AsReadOnly(new[]
        {
            center, new CellCoord(checked(center.X + 1), center.Y), new CellCoord(center.X, checked(center.Y + 1)),
            new CellCoord(checked(center.X - 1), center.Y), new CellCoord(center.X, checked(center.Y - 1))
        });

        internal void ValidateDefinition(LavaEruptionGimmickSpec spec, int width, int height)
        {
            if (WarningCells.Any(c => c.X >= width || c.Y >= height) ||
                WarnedCenters.Count != 0 && (WarnedCenters.Count < spec.MinimumCrossCount || WarnedCenters.Count > spec.MaximumCrossCount))
                throw new InvalidOperationException("용암 분출 경고가 보드 또는 설정 범위와 다릅니다.");
        }

        public override bool SameValues(StageGimmickState other) => other is LavaEruptionGimmickState state &&
            Id == state.Id && NextBoundaryCount == state.NextBoundaryCount && WarnedCenters.SequenceEqual(state.WarnedCenters);
    }
}
