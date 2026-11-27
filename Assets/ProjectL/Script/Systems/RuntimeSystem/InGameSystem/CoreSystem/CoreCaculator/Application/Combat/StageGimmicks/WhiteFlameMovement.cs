using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    internal static class WhiteFlameMovement
    {
        private static readonly CellCoord[] Directions = { CellCoord.Right, CellCoord.Up, CellCoord.Left, CellCoord.Down };

        internal static WhiteFlameGimmickState Initialize(CombatCommandState state, EnvironmentSemanticBindings bindings,
            CellCoord? tailCell, WhiteFlameGimmickSpec spec, StageGimmickId id, ref uint random)
        {
            var board = new Board(state, bindings, tailCell);
            var flames = new WhiteFlameMember[spec.FlameCount];
            if (spec.StartingCells.Count != 0)
            {
                for (int i = 0; i < flames.Length; i++)
                {
                    var cell = spec.StartingCells[i];
                    var reason = board.BlockedReason(cell);
                    if (reason != null)
                        throw new InvalidOperationException($"백염 시작 칸 ({cell.X}, {cell.Y})에 배치할 수 없습니다. {reason}");
                    flames[i] = new WhiteFlameMember(i + 1, cell);
                }
            }
            else
            {
                // 초기 무작위 배치에서만 보드 전체를 조사하고, 필요한 수만큼 복원 없이 뽑는다.
                var eligible = new List<CellCoord>();
                for (int y = 0; y < state.BoardHeight; y++)
                for (int x = 0; x < state.BoardWidth; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (board.Allows(cell)) eligible.Add(cell);
                }
                if (eligible.Count < flames.Length)
                    throw new InvalidOperationException($"백염 시작 칸은 {flames.Length}개가 필요하지만 배치 가능한 칸은 {eligible.Count}개입니다.");
                for (int i = 0; i < flames.Length; i++)
                {
                    int pick = EnvironmentRandom.Choose(ref random, eligible.Count);
                    flames[i] = new WhiteFlameMember(i + 1, eligible[pick]);
                    int last = eligible.Count - 1;
                    eligible[pick] = eligible[last];
                    eligible.RemoveAt(last);
                }
            }
            return PrepareWarnings(board, id, flames, checked(state.Turn.CompletedControllerTurnCount + 1), ref random);
        }

        internal static WhiteFlameGimmickState PrepareWarnings(CombatCommandInput input, WhiteFlameGimmickState before,
            ref uint random) => PrepareWarnings(new Board(input), before.Id, before.Flames,
                checked(before.NextBoundaryCount + 1), ref random);

        private static WhiteFlameGimmickState PrepareWarnings(Board board, StageGimmickId id,
            IReadOnlyList<WhiteFlameMember> flames, long nextBoundaryCount, ref uint random)
        {
            Span<CellCoord> reserved = stackalloc CellCoord[flames.Count];
            for (int i = 0; i < flames.Count; i++) reserved[i] = flames[i].Cell;
            var next = new WhiteFlameMember[flames.Count];
            Func<CellCoord, bool> allows = board.Allows;
            for (int i = 0; i < flames.Count; i++)
            {
                var flame = flames[i];
                var heading = ChooseHeading(flame.Cell, allows, reserved, ref random);
                reserved[i] = WhiteFlameMember.Path(flame.Cell, heading ?? CellCoord.Zero).Destination;
                next[i] = new WhiteFlameMember(flame.FlameId, flame.Cell, flame.RemainingCooldown, heading);
            }
            return new WhiteFlameGimmickState(id, nextBoundaryCount, next);
        }

        internal static CellCoord? ChooseHeading(CellCoord origin, Func<CellCoord, bool> allows,
            ReadOnlySpan<CellCoord> reserved, ref uint random)
        {
            Span<int> candidates = stackalloc int[4];
            int count = 0;
            for (int i = 0; i < Directions.Length; i++)
                if (CanTravel(WhiteFlameMember.Path(origin, Directions[i]), allows, reserved))
                    candidates[count++] = i;
            return count == 0 ? null : Directions[candidates[EnvironmentRandom.Choose(ref random, count)]];
        }

        internal static CellCoord[] ResolveDestinations(CombatCommandInput input, WhiteFlameGimmickState before)
        {
            var board = new Board(input);
            Func<CellCoord, bool> allows = board.Allows;
            var destinations = new CellCoord[before.Flames.Count];
            for (int i = 0; i < destinations.Length; i++) destinations[i] = before.Flames[i].Cell;
            // 앞선 백염의 실제 도착(또는 취소된 제자리)과 아직 결정되지 않은 시작 칸만 예약한다.
            for (int i = 0; i < destinations.Length; i++)
            {
                var flame = before.Flames[i];
                if (flame.Heading is not CellCoord step) continue;
                var path = WhiteFlameMember.Path(flame.Cell, step);
                if (CanTravel(path, allows, destinations)) destinations[i] = path.Destination;
            }
            return destinations;
        }

        private static bool CanTravel((CellCoord Middle, CellCoord Destination) path, Func<CellCoord, bool> allows,
            ReadOnlySpan<CellCoord> reserved)
        {
            if (!allows(path.Middle)) return false;
            for (int i = 0; i < reserved.Length; i++)
                if (reserved[i] == path.Destination) return false;
            return allows(path.Destination);
        }

        private readonly struct Board
        {
            private readonly CombatCommandState _state;
            private readonly EnvironmentSemanticBindings _bindings;
            private readonly CellCoord? _tail;

            internal Board(CombatCommandInput input) : this(input.State, input.EnvironmentBindings,
                TailOccupancy.Cell(input.State, input.Characters)) { }

            internal Board(CombatCommandState state, EnvironmentSemanticBindings bindings, CellCoord? tail)
            {
                _state = state;
                _bindings = bindings;
                _tail = tail;
            }

            internal bool Allows(CellCoord cell) => BlockedReason(cell) == null;

            internal string BlockedReason(CellCoord cell)
            {
                if (!_state.IsInside(cell)) return "보드 밖입니다.";
                if (_tail == cell || GimmickOccupancyRules.Blocks(_state.Gimmicks, cell)) return "진입을 막는 기믹이 있습니다.";
                var structures = _state.Structures;
                for (int i = 0; i < structures.Count; i++)
                {
                    var structure = structures[i];
                    if (structure.Health.IsDead) continue;
                    for (int j = 0; j < structure.OccupiedCells.Count; j++)
                        if (structure.OccupiedCells[j] == cell) return "구조물이 있습니다.";
                }
                // 플랫폼 아래 낭떠러지가 먼저 등록된 경우에도 작성자에게 플랫폼 점유를 알린다.
                string terrainReason = null;
                var tiles = _state.Environment.Tiles;
                for (int i = 0; i < tiles.Count; i++)
                {
                    var tile = tiles[i];
                    if (tile is MovingPlatformFact platform && platform.Occupies(cell)) return "플랫폼이 있습니다.";
                    if (tile is not StaticTerrainFact terrain || terrain.Cell != cell) continue;
                    if (EnvironmentTerrainRules.IsTerrain(terrain, _bindings, StaticTerrainKind.Wall)) terrainReason = "벽이 있습니다.";
                    if (EnvironmentTerrainRules.IsTerrain(terrain, _bindings, StaticTerrainKind.Cliff)) terrainReason = "낭떠러지가 있습니다.";
                }
                return terrainReason;
            }
        }
    }
}
