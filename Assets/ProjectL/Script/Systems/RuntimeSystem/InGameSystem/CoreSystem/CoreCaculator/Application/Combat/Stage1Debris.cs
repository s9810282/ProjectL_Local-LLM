using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class Stage1Debris
    {
        internal const int MaxDebrisCount = 2;
        // 플레이어 일반 공격이 한 번 명중하면 피해량과 관계없이 파괴되는 잔해다.
        internal const int HitPoints = 1;
        private static readonly StructureSpec Definition = new(EntityKey.Structure_Stage1Debris, 1, 1,
            new[] { CellCoord.Zero }, HitPoints, false, 0);

        internal static StructureCombatFacts Create(EntityId id, CellCoord cell) =>
            new(id, Definition, new HealthStateSnapshot(HitPoints, HitPoints), cell, Rotation4.R0, new[] { cell }, Owner.Neutral);

        internal static CombatCommandTransition Stomp(CombatCommandInput input)
        {
            var state = input.State;
            var roar = Stage1Roar.SelectForNextPlayerTurn(input);
            var cells = Select(input, roar.Cells, input.Battle?.RailCells ?? Array.Empty<CellCoord>());
            var next = state.Allocation.NextEntityId;
            var created = cells.Select((cell, i) => Create(new EntityId(checked((int)(next + i))), cell)).ToArray();
            var allocation = created.Length == 0 ? state.Allocation :
                new CombatAllocationFacts(next + created.Length, state.Allocation.SummonRandomState);
            var final = state.With(stage1Pattern: state.Stage1Pattern.AfterStomp(roar), allocation: allocation,
                structures: state.Structures.Concat(created).ToArray());
            var stomp = new CombatStage1StompEvent(roar, created);
            return CombatTurnCalculator.Changed(input, input.Characters.ToDictionary(c => c.EntityId), final, new[] { stomp });
        }

        internal static CellCoord[] Select(CombatCommandInput input, IReadOnlyList<CellCoord> roarCells,
            IReadOnlyList<CellCoord> railCells)
        {
            var state = input.State;
            var area = roarCells.ToHashSet();
            var blocked = new HashSet<CellCoord>(GimmickOccupancyRules.BlockingCells(state.Gimmicks));
            blocked.UnionWith(railCells);
            foreach (var tile in state.Environment.Tiles.Where(t => t.Active))
            {
                if (tile is MovingPlatformFact platform) blocked.UnionWith(platform.OccupiedCells);
                else blocked.Add(tile.Cell);
            }
            blocked.UnionWith(state.Structures.Where(s => !s.IsDestroyed).SelectMany(s => s.OccupiedCells));
            var occupants = input.Characters.Where(c => c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead).ToArray();
            var allies = occupants.Where(c => c.Owner == Owner.Player).SelectMany(c => c.OccupiedCells).Where(area.Contains).ToArray();
            var occupied = occupants.SelectMany(c => c.OccupiedCells).ToHashSet();
            var candidates = new List<(CellCoord Cell, bool Brace, int Distance)>();
            foreach (var cell in roarCells)
            {
                if (blocked.Contains(cell) || occupied.Contains(cell)) continue;
                var above = cell + CellCoord.Up;
                bool brace = area.Contains(above) && !blocked.Contains(above) &&
                    (!occupied.Contains(above) || allies.Contains(above));
                int distance = allies.Length == 0 ? 0 : allies.Min(a => Math.Abs(a.X - above.X) + Math.Abs(a.Y - above.Y));
                candidates.Add((cell, brace, distance));
            }
            // 엄폐를 쓸 수 있고 아군이 접근하기 쉬운 칸을 먼저 고른다. 동점은 앞줄과 열 번호로 결정한다.
            var ordered = candidates.OrderByDescending(c => c.Brace).ThenBy(c => c.Distance)
                .ThenBy(c => c.Cell.Y).ThenBy(c => c.Cell.X).ToArray();
            if (ordered.Length == 0) return Array.Empty<CellCoord>();
            var first = ordered[0].Cell;
            // 두 잔해가 서로의 엄폐 자리를 막지 않도록 동등한 사용 가능성에서는 다른 열을 우선한다.
            var remaining = ordered.Skip(1).OrderByDescending(c => c.Brace && c.Cell + CellCoord.Up != first &&
                first + CellCoord.Up != c.Cell).ThenByDescending(c => c.Cell.X != first.X);
            return remaining.Select(c => c.Cell).Prepend(first).Take(MaxDebrisCount).ToArray();
        }

        internal static CombatCommandTransition Remove(CombatCommandTransition result, CombatEvent cause, IEnumerable<EntityId> ids)
        {
            var removal = ids.ToHashSet();
            if (removal.Count == 0) return result;
            var structures = result.FinalState.Structures;
            var removed = structures.Where(s => removal.Contains(s.EntityId) && s.IsStage1Debris).ToArray();
            if (removed.Length != removal.Count) throw new InvalidOperationException("현재 보드의 잔해만 제거할 수 있습니다.");
            var final = result.FinalState.With(structures: structures.Where(s => !removal.Contains(s.EntityId)).ToArray());
            return CombatCommandComposition.WithEvents(result.WithFinalState(final),
                result.Events.Append(new CombatStage1DebrisRemovedEvent(cause, removed, result.Events)).ToArray());
        }

        internal static void ValidateRemoved(CombatCommandTransition transition, CombatEvent cause, IEnumerable<EntityId> ids)
        {
            var expected = ids.ToHashSet();
            var actual = transition.Events.OfType<CombatStage1DebrisRemovedEvent>().Where(e => ReferenceEquals(e.Cause, cause)).ToArray();
            if (actual.Length != (expected.Count == 0 ? 0 : 1) ||
                !expected.SetEquals(actual.SelectMany(e => e.Removed).Select(s => s.EntityId)) ||
                actual.Any(e => !e.FollowsSettlement(transition.Events)))
                throw new InvalidOperationException("패턴에 가로막힌 잔해와 제거 근거가 일치하지 않습니다.");
        }

        internal static CombatCommandTransition RemoveDestroyed(CombatCommandTransition result)
        {
            if (!result.Accepted) return result;
            foreach (var row in result.FinalState.Structures)
                if (row.IsStage1Debris && row.IsDestroyed)
                {
                    var hit = result.Events.OfType<CombatStructureEvent>().Last(e => e.Final.EntityId == row.EntityId &&
                        !e.Expected.IsDestroyed && e.Final.IsDestroyed);
                    result = Remove(result, hit, new[] { row.EntityId });
                }
            return result;
        }
    }
}
