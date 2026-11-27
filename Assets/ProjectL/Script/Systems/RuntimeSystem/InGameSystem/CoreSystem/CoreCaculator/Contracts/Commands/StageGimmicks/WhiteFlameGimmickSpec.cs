using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks
{
    public sealed class WhiteFlameGimmickSpec : StageGimmickSpec
    {
        public const int MaximumFlames = 3;
        public int FlameCount { get; }
        public IReadOnlyList<CellCoord> StartingCells { get; }

        public WhiteFlameGimmickSpec(int flameCount, IReadOnlyList<CellCoord> startingCells = null)
            : base(StageGimmickKey.WhiteFlame)
        {
            if (flameCount < 1 || flameCount > MaximumFlames)
                throw new ArgumentOutOfRangeException(nameof(flameCount), flameCount, $"백염은 1~{MaximumFlames}개여야 합니다.");
            var cells = startingCells?.ToArray() ?? Array.Empty<CellCoord>();
            if (cells.Length != 0 && cells.Length != flameCount)
                throw new ArgumentException($"백염 시작 칸은 {flameCount}개가 필요하지만 {cells.Length}개를 지정했습니다.", nameof(startingCells));
            var seen = new HashSet<CellCoord>();
            foreach (var cell in cells)
                if (!seen.Add(cell))
                    throw new ArgumentException($"백염 시작 칸 ({cell.X}, {cell.Y})가 중복됩니다.", nameof(startingCells));
            FlameCount = flameCount;
            StartingCells = Array.AsReadOnly(cells);
        }
    }
}
