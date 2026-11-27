using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>
    /// 1장 보스 패턴(음파·포효)이 닿는 범위입니다(음파 예고 끊기 설계 WB1·WB8·WR1, 계획 TP-1·TP-W1). 패턴 열마다 시작 줄(<see cref="StartRow"/> — 보스 맨 아랫줄 바로 아래 줄)부터
    /// 아래로 훑다가, 처음 만난 벽 칸 또는 잔해 칸(<see cref="StopCells"/>)에서 멈춥니다. 멈춘 칸과 그 아래, 시작 줄 위(보스 옆·위 칸)는 패턴이 닿지 않습니다(열 그림자).
    /// 멈춘 칸은 열마다 많아야 하나이고 x 순입니다. 목록에 없는 열은 막히지 않습니다.
    /// </summary>
    /// <remarks>
    /// 값은 Core 훑기(<c>Stage1PatternShadow</c>) 하나가 채웁니다. 음파 예고·충격 사건, 포효 예고·충격 사건, 예보 조회 답이 이 형식으로 들어,
    /// 정렬·검사·찾기·닿는지 판정(<see cref="Reaches"/>)이 여기 한 곳에만 있습니다. 어느 칸이 패턴의 칸인지(음파 열·포효 부채꼴)는 각 예약이 정합니다.
    /// </remarks>
    public sealed class Stage1PatternReach
    {
        /// <summary>시작 줄도 멈춘 칸도 모르는 값입니다(판 맨 윗줄부터 끝까지로 봄). 옛 꼴로 만든 사건·아직 답이 없는 표시가 씁니다.</summary>
        public static Stage1PatternReach None { get; } = new Stage1PatternReach(null, Array.Empty<CellCoord>());

        /// <summary>
        /// 패턴이 훑기 시작하는 줄입니다(그 줄부터 아래로). 보스 맨 아랫줄 바로 아래 줄이며, 0보다 작으면 닿는 칸이 없습니다.
        /// null이면 모름이고 판 맨 윗줄부터로 봅니다(<see cref="None"/>).
        /// </summary>
        public int? StartRow { get; }

        /// <summary>멈춘 칸입니다(x 순, 열마다 많아야 하나).</summary>
        public IReadOnlyList<CellCoord> StopCells { get; }

        private Stage1PatternReach(int? startRow, CellCoord[] sorted)
        {
            StartRow = startRow;
            StopCells = Array.AsReadOnly(sorted);
        }

        /// <summary>
        /// 패턴 열 안의 멈춘 칸과 시작 줄로 만듭니다. 시작 줄도 칸도 없으면 <see cref="None"/>입니다.
        /// 패턴 열 밖의 칸, 한 열에 두 칸, 시작 줄보다 위의 칸이 있으면 <see cref="ArgumentException"/>입니다.
        /// </summary>
        /// <param name="columns">패턴 열입니다(음파 = 예약 열, 포효 = 부채꼴 칸의 열).</param>
        /// <param name="parameterName">예외에 적을 인자 이름입니다(사건 생성자가 자기 인자 이름을 넘김).</param>
        public static Stage1PatternReach Of(IReadOnlyList<int> columns, int? startRow, IEnumerable<CellCoord> stops,
            string parameterName = "stops")
        {
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            var sorted = (stops ?? Enumerable.Empty<CellCoord>()).OrderBy(c => c.X).ToArray();
            if (sorted.Length == 0 && !startRow.HasValue)
                return None;
            for (int i = 0; i < sorted.Length; i++)
            {
                if (!Contains(columns, sorted[i].X))
                    throw new ArgumentException($"1장 보스 패턴이 멈춘 칸이 패턴 열 밖입니다: {sorted[i]}", parameterName);
                if (i > 0 && sorted[i - 1].X == sorted[i].X)
                    throw new ArgumentException($"한 열에 1장 보스 패턴이 멈춘 칸이 둘입니다: {sorted[i].X}", parameterName);
                if (startRow.HasValue && sorted[i].Y > startRow.Value)
                    throw new ArgumentException($"1장 보스 패턴이 멈춘 칸이 시작 줄({startRow.Value})보다 위입니다: {sorted[i]}", parameterName);
            }
            return new Stage1PatternReach(startRow, sorted);
        }

        /// <summary>그 열에서 패턴이 멈춘 칸입니다. 없으면(막히지 않음) false입니다.</summary>
        public bool TryGetStop(int column, out CellCoord cell)
        {
            for (int i = 0; i < StopCells.Count; i++)
            {
                if (StopCells[i].X != column) continue;
                cell = StopCells[i];
                return true;
            }
            cell = default;
            return false;
        }

        /// <summary>
        /// 패턴이 그 칸에 닿는지입니다: 시작 줄 이하이고(시작 줄을 모르면 늘 참), 그 열의 멈춘 칸보다 위입니다.
        /// 패턴의 칸인지(예약 열·부채꼴)·보스 칸인지는 보지 않습니다(부르는 쪽).
        /// </summary>
        public bool Reaches(CellCoord cell) =>
            (!StartRow.HasValue || cell.Y <= StartRow.Value) && (!TryGetStop(cell.X, out CellCoord stop) || cell.Y > stop.Y);

        /// <summary>모든 멈춘 칸이 그 패턴 열 안에 있는지입니다(다른 예약으로 만든 값을 거르는 데 씀).</summary>
        public bool FitsIn(IReadOnlyList<int> columns)
        {
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            for (int i = 0; i < StopCells.Count; i++)
                if (!Contains(columns, StopCells[i].X))
                    return false;
            return true;
        }

        /// <summary>시작 줄과 멈춘 칸이 같은지입니다(차례 포함).</summary>
        public bool SameValues(Stage1PatternReach other) =>
            other != null && (ReferenceEquals(this, other) || StartRow == other.StartRow && StopCells.SequenceEqual(other.StopCells));

        private static bool Contains(IReadOnlyList<int> columns, int column)
        {
            for (int i = 0; i < columns.Count; i++)
                if (columns[i] == column)
                    return true;
            return false;
        }
    }
}
