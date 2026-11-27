using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>휩쓸기의 원형 범위와 본체 경계 기준 넉백 방향을 계산한다.</summary>
    internal sealed class TailSweepGeometry
    {
        private readonly HashSet<CellCoord> _body;
        private readonly int _left;
        private readonly int _right;
        private readonly int _bottom;
        private readonly long _radiusSquared;

        internal CellCoord Center { get; }

        internal TailSweepGeometry(CharacterCombatFacts boss, int radius)
        {
            _body = boss.OccupiedCells.ToHashSet();
            _left = _body.Min(c => c.X);
            _right = _body.Max(c => c.X);
            _bottom = _body.Min(c => c.Y);
            var top = _body.Max(c => c.Y);
            Center = new CellCoord(_left + (_right - _left) / 2, _bottom + (top - _bottom) / 2);
            _radiusSquared = (long)radius * radius;
        }

        internal bool Contains(CellCoord cell) => !_body.Contains(cell) && DistanceSquared(cell) <= _radiusSquared;

        internal CellCoord Step(CellCoord cell)
        {
            int x = cell.X < _left ? -1 : cell.X > _right ? 1 : 0;
            return new CellCoord(x, cell.Y < _bottom || x == 0 ? -1 : 0);
        }

        internal IReadOnlyList<TailSweepTarget> Capture(CombatCommandInput input, CharacterCombatFacts boss, bool friendlyFire)
        {
            var targets = new List<TailSweepTarget>();
            foreach (var candidate in input.Characters)
            {
                if (candidate.EntityId == boss.EntityId || candidate.Area != CharacterRuntimeArea.Field ||
                    candidate.Health.IsDead || (!friendlyFire && candidate.Owner == boss.Owner))
                    continue;
                var cell = candidate.OccupiedCells.Where(c => input.State.IsInside(c) && Contains(c))
                    .OrderBy(DistanceSquared).ThenByDescending(c => c.Y).ThenBy(c => c.X)
                    .Select(c => (CellCoord?)c).FirstOrDefault();
                if (cell.HasValue) targets.Add(new TailSweepTarget(candidate.EntityId, cell.Value, Step(cell.Value)));
            }
            return targets.OrderByDescending(target => DistanceSquared(target.ContactCell)).ThenBy(target => target.RecipientId).ToArray();
        }

        internal IReadOnlyList<TailSweepCell> ReadArea(CombatCommandState state)
        {
            var area = new List<TailSweepCell>();
            for (int y = 0; y < state.BoardHeight; y++)
                for (int x = 0; x < state.BoardWidth; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (Contains(cell)) area.Add(new TailSweepCell(cell, Step(cell)));
                }
            return area.AsReadOnly();
        }

        private long DistanceSquared(CellCoord cell)
        {
            long x = (long)cell.X - Center.X, y = (long)cell.Y - Center.Y;
            return x * x + y * y;
        }
    }
}
