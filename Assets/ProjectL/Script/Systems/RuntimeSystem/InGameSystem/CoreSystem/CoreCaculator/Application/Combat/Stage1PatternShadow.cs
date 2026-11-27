using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>
    /// 1장 보스 패턴(음파·포효)이 "어디서부터 어디까지 닿나"의 유일한 규칙입니다 — 열 그림자(음파 예고 끊기 설계 WB1·WB8·WR1, 계획 TP-2·TP-W1·TP-W3).
    /// 패턴 열마다 시작 줄(보스 맨 아랫줄 바로 아래 줄)부터 아래로 훑어, 처음 만난 벽 칸 또는 부서지지 않은 잔해 칸에서 멈춥니다(같은 칸이면 벽 먼저).
    /// 유닛은 막지 않습니다. 보스 옆·위 칸(시작 줄 위)은 닿지 않고, 그 칸의 벽·잔해도 막지 않습니다.
    /// </summary>
    /// <remarks>
    /// <para>음파는 판 끝(0줄)까지 훑고, 포효는 그 열의 가장 아래 부채꼴 칸까지만 훑습니다(포효 사거리 밖의 잔해를 막은 잔해로 보지 않음, TP-W3).
    /// 포효 훑기는 부채꼴 밖 칸도 지납니다(설계 Q-WR1 A).</para>
    /// <para>충격 대상 고르기(<see cref="SoundWaveImpact"/>·<see cref="Stage1Roar"/>)·충격 검증·예고 사건·예고 검증·예보 조회가 모두 이것을 부릅니다.
    /// 벽은 늘 양측에 공개되고 잔해는 보이는 구조물이라, 시점 투영 없이 지금 상태 그대로 훑습니다(설계 F5). 확성기는 View 전용 물체라 Core는 모르고,
    /// 시작 줄은 보스 칸에서 정합니다(View 확성기 자리도 같은 보스 칸에서 정함).</para>
    /// </remarks>
    internal static class Stage1PatternShadow
    {
        /// <summary>패턴을 막는 것 모음입니다. 한 번 모아 열마다 다시 씁니다.</summary>
        internal readonly struct Blockers
        {
            internal Blockers(HashSet<CellCoord> walls, Dictionary<CellCoord, StructureCombatFacts> debris)
            {
                Walls = walls;
                Debris = debris;
            }

            internal HashSet<CellCoord> Walls { get; }
            internal Dictionary<CellCoord, StructureCombatFacts> Debris { get; }
        }

        /// <summary>그 상태의 벽 칸과 부서지지 않은 잔해를 모읍니다.</summary>
        internal static Blockers Collect(CombatCommandState state, EnvironmentSemanticBindings bindings)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (bindings == null) throw new ArgumentNullException(nameof(bindings));
            var walls = EnvironmentTerrainRules.TerrainCells(state.Environment, bindings, StaticTerrainKind.Wall).ToHashSet();
            var debris = state.Structures.Where(s => s.IsStage1Debris && !s.IsDestroyed).ToDictionary(s => s.Anchor);
            return new Blockers(walls, debris);
        }

        /// <summary>
        /// 패턴이 훑기 시작하는 줄입니다: 보스가 차지한 칸 중 가장 아래 줄의 바로 아래 줄(설계 WB8). 보스가 필드에 없거나 죽었으면 −1(닿는 칸 없음)입니다.
        /// </summary>
        internal static int StartRowOf(IReadOnlyList<CharacterCombatFacts> characters, EntityId bossId)
        {
            if (characters == null) throw new ArgumentNullException(nameof(characters));
            for (int i = 0; i < characters.Count; i++)
            {
                var boss = characters[i];
                if (boss.EntityId != bossId) continue;
                if (boss.Area != CharacterRuntimeArea.Field || boss.Health.IsDead || boss.OccupiedCells.Count == 0)
                    return -1;
                int bottom = int.MaxValue;
                foreach (var cell in boss.OccupiedCells)
                    bottom = Math.Min(bottom, cell.Y);
                return bottom - 1;
            }
            return -1;
        }

        /// <summary>
        /// 그 열에서 패턴이 멈추는 칸입니다. <paramref name="fromRow"/>부터 <paramref name="toRow"/>까지(둘 다 포함) 아래로 보며 처음 만난 벽 칸 또는 잔해 칸이고,
        /// 잔해면 <paramref name="debris"/>에 그 잔해를 줍니다. 막는 것이 없으면 false입니다.
        /// </summary>
        internal static bool TryFindStop(in Blockers blockers, int column, int fromRow, int toRow, out CellCoord stop, out StructureCombatFacts debris)
        {
            for (int y = fromRow; y >= toRow && y >= 0; y--)
            {
                var cell = new CellCoord(column, y);
                if (blockers.Walls.Contains(cell))
                {
                    stop = cell;
                    debris = null;
                    return true;
                }
                if (blockers.Debris.TryGetValue(cell, out debris))
                {
                    stop = cell;
                    return true;
                }
            }
            stop = default;
            debris = null;
            return false;
        }

        /// <summary>음파 예약이 닿는 범위입니다(열마다 판 끝까지 훑음). 예약이 활성이 아니면 <see cref="Stage1PatternReach.None"/>입니다.</summary>
        /// <param name="blockingDebris">열을 막은 잔해 ID를 예약 열 차례대로 더할 목록입니다(충격이 지울 잔해, 설계 WB1). 필요 없으면 null입니다.</param>
        internal static Stage1PatternReach WaveReach(CombatCommandState state, EnvironmentSemanticBindings bindings,
            IReadOnlyList<CharacterCombatFacts> characters, SoundWaveReservation reservation, List<EntityId> blockingDebris = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (!reservation.IsActive)
                return Stage1PatternReach.None;
            int startRow = StartRowOf(characters, reservation.BossId);
            var blockers = Collect(state, bindings);
            var stops = new List<CellCoord>();
            foreach (int column in reservation.Columns)
            {
                if (!TryFindStop(blockers, column, startRow, 0, out var stop, out var debris))
                    continue;
                stops.Add(stop);
                if (debris != null)
                    blockingDebris?.Add(debris.EntityId);
            }
            return Stage1PatternReach.Of(reservation.Columns, startRow, stops);
        }

        /// <summary>
        /// 포효 예약이 닿는 범위입니다(열마다 그 열의 가장 아래 부채꼴 칸까지 훑음, TP-W3). 예약이 활성이 아니면 <see cref="Stage1PatternReach.None"/>입니다.
        /// </summary>
        /// <param name="blockingDebris">열을 막은 잔해 ID를 더할 목록입니다(충격이 지울 잔해, 설계 WR2). 필요 없으면 null입니다.</param>
        internal static Stage1PatternReach RoarReach(CombatCommandState state, EnvironmentSemanticBindings bindings,
            IReadOnlyList<CharacterCombatFacts> characters, Stage1RoarReservation reservation, List<EntityId> blockingDebris = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (!reservation.IsActive)
                return Stage1PatternReach.None;
            int startRow = StartRowOf(characters, reservation.BossId);
            var blockers = Collect(state, bindings);
            var stops = new List<CellCoord>();
            foreach (int column in reservation.Columns)
            {
                if (!TryFindStop(blockers, column, startRow, LowestRowOf(reservation, column), out var stop, out var debris))
                    continue;
                stops.Add(stop);
                if (debris != null)
                    blockingDebris?.Add(debris.EntityId);
            }
            return Stage1PatternReach.Of(reservation.Columns, startRow, stops);
        }

        /// <summary>포효 부채꼴 칸 중 패턴이 닿는 칸입니다(대상·검증이 쓰는 칸 집합).</summary>
        internal static HashSet<CellCoord> ReachedRoarCells(Stage1RoarReservation reservation, Stage1PatternReach reach)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            return reservation.Cells.Where(reach.Reaches).ToHashSet();
        }

        /// <summary>
        /// 지금 예약된 음파·포효가 지금 상태에서 어디까지 닿는지 예보합니다(설계 WB2·WR3). 예약이 없는 쪽은 빈 값입니다. 게임 상태를 바꾸지 않습니다.
        /// </summary>
        /// <param name="queryRevision">계산에 쓴 조회 원본 판입니다(답 도장).</param>
        internal static Stage1BossForecastResult Forecast(CombatCommandInput input, long queryRevision)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var state = input.State;
            var wave = state.SoundWave ?? SoundWaveReservation.Empty;
            var roar = state.Stage1Pattern?.Roar ?? Stage1RoarReservation.Empty;
            return new Stage1BossForecastResult(input.BattleInstanceId, queryRevision, state.Turn.ControllerTurnSequence,
                wave, WaveReach(state, input.EnvironmentBindings, input.Characters, wave),
                roar, RoarReach(state, input.EnvironmentBindings, input.Characters, roar));
        }

        // 그 열의 가장 아래 부채꼴 칸 줄입니다(열은 예약 열에서 오므로 늘 있음).
        private static int LowestRowOf(Stage1RoarReservation reservation, int column)
        {
            int lowest = int.MaxValue;
            foreach (var cell in reservation.Cells)
                if (cell.X == column)
                    lowest = Math.Min(lowest, cell.Y);
            return lowest;
        }
    }
}
