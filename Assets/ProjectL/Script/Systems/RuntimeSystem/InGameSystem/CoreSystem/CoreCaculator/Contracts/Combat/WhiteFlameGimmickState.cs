using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public readonly struct WhiteFlameMember : IEquatable<WhiteFlameMember>
    {
        public const int BlackDuration = 3;
        public int FlameId { get; }
        public CellCoord Cell { get; }
        public int RemainingCooldown { get; }
        public bool IsBlack => RemainingCooldown > 0;
        public CellCoord? Heading { get; }

        public WhiteFlameMember(int flameId, CellCoord cell, int remainingCooldown = 0, CellCoord? heading = null)
        {
            if (flameId < 1) throw new ArgumentOutOfRangeException(nameof(flameId));
            if (cell.X < 0 || cell.Y < 0) throw new ArgumentOutOfRangeException(nameof(cell));
            if (remainingCooldown < 0 || remainingCooldown > BlackDuration)
                throw new ArgumentOutOfRangeException(nameof(remainingCooldown));
            if (heading is CellCoord d && d != CellCoord.Right && d != CellCoord.Up && d != CellCoord.Left && d != CellCoord.Down)
                throw new ArgumentOutOfRangeException(nameof(heading));
            FlameId = flameId;
            Cell = cell;
            RemainingCooldown = remainingCooldown;
            Heading = heading;
        }

        internal static (CellCoord Middle, CellCoord Destination) Path(CellCoord start, CellCoord heading)
        {
            var middle = start + heading;
            return (middle, middle + heading);
        }

        public bool Equals(WhiteFlameMember other) => FlameId == other.FlameId && Cell == other.Cell &&
            RemainingCooldown == other.RemainingCooldown && Heading == other.Heading;
        public override bool Equals(object obj) => obj is WhiteFlameMember other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(FlameId, Cell, RemainingCooldown, Heading);
    }

    public sealed class WhiteFlameGimmickState : StageGimmickState
    {
        public IReadOnlyList<WhiteFlameMember> Flames { get; }

        public WhiteFlameGimmickState(StageGimmickId id, long nextBoundaryCount, IReadOnlyList<WhiteFlameMember> flames)
            : base(id, StageGimmickKey.WhiteFlame, nextBoundaryCount)
        {
            var copy = (flames ?? throw new ArgumentNullException(nameof(flames))).ToArray();
            if (copy.Length < 1 || copy.Length > WhiteFlameGimmickSpec.MaximumFlames ||
                copy.Where((f, i) => f.FlameId != i + 1).Any() || copy.Select(f => f.Cell).Distinct().Count() != copy.Length)
                throw new ArgumentException("백염의 번호는 1부터 순서대로이며 현재 칸은 서로 달라야 합니다.", nameof(flames));
            Flames = Array.AsReadOnly(copy);
        }

        internal void ValidateDefinition(WhiteFlameGimmickSpec spec, int width, int height)
        {
            if (Flames.Count != spec.FlameCount) throw new InvalidOperationException("설정한 백염 수와 현재 수가 다릅니다.");
            var reserved = new HashSet<CellCoord>(Flames.Select(f => f.Cell));
            foreach (var flame in Flames)
            {
                reserved.Remove(flame.Cell);
                var destination = WhiteFlameMember.Path(flame.Cell, flame.Heading ?? CellCoord.Zero).Destination;
                if (!Inside(flame.Cell) || !Inside(destination) || !reserved.Add(destination))
                    throw new InvalidOperationException("백염 위치 또는 예고 목적지가 보드나 예약 규칙과 다릅니다.");
            }
            bool Inside(CellCoord c) => c.X >= 0 && c.Y >= 0 && c.X < width && c.Y < height;
        }

        public override bool SameValues(StageGimmickState other) => other is WhiteFlameGimmickState state &&
            Id == state.Id && NextBoundaryCount == state.NextBoundaryCount && Flames.SequenceEqual(state.Flames);
    }
}
