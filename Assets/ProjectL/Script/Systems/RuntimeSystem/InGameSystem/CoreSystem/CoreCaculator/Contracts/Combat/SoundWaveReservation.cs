using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>플레이어 턴 시작에 확정한 음파 열이다. 후보가 없는 예고도 적 턴 끝에 한 번 소비한다.</summary>
    public sealed class SoundWaveReservation
    {
        public static SoundWaveReservation Empty { get; } = new SoundWaveReservation();
        public EntityId BossId { get; }
        public long ControllerTurnSequence { get; }
        public IReadOnlyList<int> Columns { get; }
        public bool IsActive => !BossId.IsEmpty;

        private SoundWaveReservation()
        {
            Columns = Array.Empty<int>();
        }

        public SoundWaveReservation(EntityId bossId, long controllerTurnSequence, IEnumerable<int> columns)
        {
            if (bossId.IsEmpty) throw new ArgumentException("음파를 예고한 보스가 필요합니다.", nameof(bossId));
            if (controllerTurnSequence < 1) throw new ArgumentOutOfRangeException(nameof(controllerTurnSequence));
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            var sorted = columns.OrderBy(x => x).ToArray();
            if (sorted.Any(x => x < 0) || sorted.Distinct().Count() != sorted.Length)
                throw new ArgumentException("음파 열은 음수가 아니며 중복될 수 없습니다.", nameof(columns));
            BossId = bossId;
            ControllerTurnSequence = controllerTurnSequence;
            Columns = Array.AsReadOnly(sorted);
        }

        public bool ContainsColumn(int column) => Columns.Contains(column);

        public bool SameValues(SoundWaveReservation other) => ReferenceEquals(this, other) ||
            other != null && BossId == other.BossId && ControllerTurnSequence == other.ControllerTurnSequence &&
            Columns.SequenceEqual(other.Columns);
    }
}
