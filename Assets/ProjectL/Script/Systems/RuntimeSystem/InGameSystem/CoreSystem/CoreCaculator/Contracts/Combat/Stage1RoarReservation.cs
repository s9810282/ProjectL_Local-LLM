using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum Stage1RoarDirection
    {
        Straight = 0,
        DiagonalLeft = -1,
        DiagonalRight = 1
    }

    /// <summary>발구르기 때 확정한 방향과 보드 칸이다. 턴 번호는 이 범위를 예고할 플레이어 턴이다.</summary>
    public sealed class Stage1RoarReservation
    {
        public static Stage1RoarReservation Empty { get; } = new Stage1RoarReservation();
        public EntityId BossId { get; }
        public long ControllerTurnSequence { get; }
        public Stage1RoarDirection Direction { get; }
        public IReadOnlyList<CellCoord> Cells { get; }

        /// <summary>부채꼴 칸이 있는 열입니다(오름차순, 중복 없음). 열 그림자(<see cref="Stage1PatternReach"/>)가 훑는 열입니다(음파 예고 끊기 계획 TP-W4).</summary>
        public IReadOnlyList<int> Columns { get; }

        public bool IsActive => !BossId.IsEmpty;

        private Stage1RoarReservation()
        {
            Cells = Array.Empty<CellCoord>();
            Columns = Array.Empty<int>();
        }

        public Stage1RoarReservation(EntityId bossId, long controllerTurnSequence, Stage1RoarDirection direction,
            IEnumerable<CellCoord> cells)
        {
            if (bossId.IsEmpty) throw new ArgumentException("포효를 예고한 보스가 필요합니다.", nameof(bossId));
            if (controllerTurnSequence < 1) throw new ArgumentOutOfRangeException(nameof(controllerTurnSequence));
            if (!Enum.IsDefined(typeof(Stage1RoarDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            var area = cells.OrderByDescending(c => c.Y).ThenBy(c => c.X).ToArray();
            if (area.Any(c => c.X < 0 || c.Y < 0) || area.Distinct().Count() != area.Length)
                throw new ArgumentException("포효 칸은 서로 달라야 하며 음수 좌표일 수 없습니다.", nameof(cells));
            BossId = bossId;
            ControllerTurnSequence = controllerTurnSequence;
            Direction = direction;
            Cells = Array.AsReadOnly(area);
            Columns = Array.AsReadOnly(area.Select(c => c.X).Distinct().OrderBy(x => x).ToArray());
        }

        public bool SameValues(Stage1RoarReservation other) => ReferenceEquals(this, other) ||
            other != null && BossId == other.BossId && ControllerTurnSequence == other.ControllerTurnSequence &&
            Direction == other.Direction && Cells.SequenceEqual(other.Cells);
    }
}
