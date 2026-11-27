using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 1장 보스 패턴의 "Core 예약 → 칠할 칸" 규칙 한 곳입니다(1장 보스 패턴 View 계획 TP-4). 경고 표시·충격 공격 모양·바람 접촉·호버 설명이 같이 부릅니다.
    /// 어느 열·칸인지는 Core 예약이 원본이고, 패턴이 어디서부터 어디까지 닿는지는 Core가 준 닿는 범위(<see cref="Stage1PatternReach"/> — 시작 줄·멈춘 칸,
    /// 판정 <see cref="Stage1PatternReach.Reaches"/>)가 원본입니다. 여기서는 그 둘을 그리기 칸으로 펼치기만 합니다. 시작 줄 위(확성기 뒤편 = 보스 옆·위 칸)와
    /// 멈춘 칸·그 아래는 뺍니다(음파 예고 끊기 설계 WB4·WB8·WR5 — 1장 보스 설계 Q-SW1 A "열 전체"와 SW2 "포효 칸 그대로"를 대신함).
    /// </summary>
    internal static class CombatStage1BossCells
    {
        /// <summary>
        /// 음파 예약의 칸입니다: 열마다 y = <paramref name="rowCount"/> − 1부터 아래로, 음파가 닿는 칸(<see cref="Stage1PatternReach.Reaches"/>)에서 보스가 차지한 칸을 뺀 칸을,
        /// 열 순서·위에서 아래 순서로 <paramref name="into"/>에 더합니다. 예약이 활성이 아니거나 열이 0개면 아무것도 더하지 않습니다.
        /// </summary>
        /// <param name="reach">음파가 닿는 범위입니다(경고 = 지금 보인 값, 충격 = 충격 사건 값). 모르면 <see cref="Stage1PatternReach.None"/>(판 맨 윗줄부터 끝까지)입니다.</param>
        internal static void WaveCells(SoundWaveReservation reservation, Stage1PatternReach reach, int rowCount, IReadOnlyList<CellCoord> bossCells,
            List<CellCoord> into)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            if (bossCells == null) throw new ArgumentNullException(nameof(bossCells));
            if (into == null) throw new ArgumentNullException(nameof(into));
            if (rowCount < 0) throw new ArgumentOutOfRangeException(nameof(rowCount));
            if (!reservation.IsActive)
                return;
            IReadOnlyList<int> columns = reservation.Columns;
            for (int i = 0; i < columns.Count; i++)
            {
                for (int y = rowCount - 1; y >= 0; y--)
                {
                    var cell = new CellCoord(columns[i], y);
                    if (reach.Reaches(cell) && !Contains(bossCells, cell))
                        into.Add(cell);
                }
            }
        }

        /// <summary>그 칸이 음파 예약의 칸인지입니다(<see cref="WaveCells"/>와 같은 규칙). 호버 설명·바람 접촉이 칸 하나를 물을 때 씁니다.</summary>
        internal static bool IsWaveCell(SoundWaveReservation reservation, Stage1PatternReach reach, CellCoord cell, IReadOnlyList<CellCoord> bossCells)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            if (bossCells == null) throw new ArgumentNullException(nameof(bossCells));
            return reservation.IsActive && reservation.ContainsColumn(cell.X) && reach.Reaches(cell) && !Contains(bossCells, cell);
        }

        /// <summary>
        /// 포효 예약의 칸 중 포효가 닿는 칸입니다(열 그림자, 음파 예고 끊기 설계 WR5). Core 예약 차례(위 줄부터) 그대로 <paramref name="into"/>에 더합니다.
        /// 예약이 활성이 아니면 아무것도 더하지 않습니다. 경고 층·충격 공격 모양이 씁니다.
        /// </summary>
        /// <param name="reach">포효가 닿는 범위입니다(경고 = 지금 보인 값, 충격 = 충격 사건 값). 모르면 <see cref="Stage1PatternReach.None"/>(부채꼴 전체)입니다.</param>
        internal static void RoarCells(Stage1RoarReservation reservation, Stage1PatternReach reach, List<CellCoord> into)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            if (into == null) throw new ArgumentNullException(nameof(into));
            if (!reservation.IsActive)
                return;
            IReadOnlyList<CellCoord> cells = reservation.Cells;
            for (int i = 0; i < cells.Count; i++)
                if (reach.Reaches(cells[i]))
                    into.Add(cells[i]);
        }

        /// <summary>그 칸이 포효가 닿는 예약 칸인지입니다(<see cref="RoarCells"/>와 같은 규칙). 호버 설명이 칸 하나를 물을 때 씁니다.</summary>
        internal static bool IsRoarCell(Stage1RoarReservation reservation, Stage1PatternReach reach, CellCoord cell)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            if (!reservation.IsActive || !reach.Reaches(cell))
                return false;
            IReadOnlyList<CellCoord> cells = reservation.Cells;
            for (int i = 0; i < cells.Count; i++)
                if (cells[i] == cell)
                    return true;
            return false;
        }

        /// <summary>
        /// 음파 예고 큐를 낼 칸입니다: 그 열에서 음파가 닿고(<see cref="Stage1PatternReach.Reaches"/>) 보스가 차지하지 않은 가장 위 칸입니다(보통 확성기 바로 앞 칸,
        /// 음파 예고 끊기 설계 WB8). 그 열에 닿는 칸이 없으면(보스 바로 아래가 벽 등) false입니다.
        /// </summary>
        internal static bool TryGetWaveTopCell(int column, Stage1PatternReach reach, int rowCount, IReadOnlyList<CellCoord> bossCells, out CellCoord cell)
        {
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            if (bossCells == null) throw new ArgumentNullException(nameof(bossCells));
            for (int y = rowCount - 1; y >= 0; y--)
            {
                cell = new CellCoord(column, y);
                if (reach.Reaches(cell) && !Contains(bossCells, cell))
                    return true;
            }
            cell = default;
            return false;
        }

        /// <summary>
        /// 포효 부채꼴 맨 윗줄(보스 바로 아래 줄)의 칸입니다. Core가 칸을 위 줄부터 정렬해 주므로 앞에서부터 같은 줄을 모읍니다.
        /// 예약이 활성이 아니면 아무것도 더하지 않습니다. 방향 표지와 포효 예고 큐 자리가 씁니다. 예약 모양을 알리는 자리라 그림자는 보지 않습니다(설계 WR5).
        /// </summary>
        internal static void RoarTopRow(Stage1RoarReservation reservation, List<CellCoord> into)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (into == null) throw new ArgumentNullException(nameof(into));
            if (!reservation.IsActive || reservation.Cells.Count == 0)
                return;
            IReadOnlyList<CellCoord> cells = reservation.Cells;
            int top = cells[0].Y;
            for (int i = 0; i < cells.Count && cells[i].Y == top; i++)
                into.Add(cells[i]);
        }

        /// <summary>
        /// 포효 방향의 칸 차이입니다(보드 기준, 한 줄 아래로 갈 때 가운데가 옮겨 가는 쪽). 직선은 (0, −1), 왼쪽 대각은 (−1, −1), 오른쪽 대각은 (1, −1)입니다.
        /// Core <c>Stage1Roar.Select</c>가 한 줄마다 가운데를 방향 값만큼 옮기는 것과 같습니다.
        /// </summary>
        internal static CellCoord RoarStep(Stage1RoarDirection direction) => new((int)direction, -1);

        /// <summary>
        /// 필드에 살아 있는 캐릭터인지입니다. 1장 보스 경고 표시(보스 칸·확성기)와 경고 칸 호버 설명이 보스로 볼 수 있는지를 이것 하나로 정합니다(묶음 끝 검토 ②).
        /// </summary>
        internal static bool IsOnFieldAlive(CharacterData character)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            return character.Area == CharacterRuntimeArea.Field && !character.Health.IsDead;
        }

        /// <summary>
        /// 음파 특성(<see cref="SoundWaveTraitStatusSnapshot"/>)을 가진 캐릭터인지입니다. 자리·생사·진영은 보지 않습니다(부르는 쪽이 봄).
        /// 예약 전 보스 찾기(<see cref="Stage1BossWarnings"/>)와 잔해 미리 만들기(<c>CombatPrewarmPlan</c>)가 같이 씁니다.
        /// </summary>
        internal static bool HasSoundWave(CharacterData character)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            ReadOnlySpan<TraitStatusSnapshot> traits = character.Stats.TraitStatuses.Span;
            for (int i = 0; i < traits.Length; i++)
                if (traits[i] is SoundWaveTraitStatusSnapshot)
                    return true;
            return false;
        }

        private static bool Contains(IReadOnlyList<CellCoord> cells, CellCoord cell)
        {
            for (int i = 0; i < cells.Count; i++)
                if (cells[i] == cell)
                    return true;
            return false;
        }
    }

    /// <summary>
    /// 1장 보스 경고 표시가 결과 끝·진입 보류에 받는 값입니다(1장 보스 패턴 View 계획 TP-11). Core 예약 둘은 불변이라 참조만 들고,
    /// 보스 칸은 복사본입니다(음파 열에서 보스 칸을 빼고, 확성기를 보스 바로 앞 줄에 세우는 데 씀 — 설계 §7 SW10).
    /// </summary>
    internal readonly struct Stage1BossWarnings
    {
        private static readonly CellCoord[] NoCells = Array.Empty<CellCoord>();

        internal Stage1BossWarnings(SoundWaveReservation wave, Stage1RoarReservation roar, IReadOnlyList<CellCoord> bossCells)
        {
            Wave = wave ?? throw new ArgumentNullException(nameof(wave));
            Roar = roar ?? throw new ArgumentNullException(nameof(roar));
            BossCells = bossCells ?? throw new ArgumentNullException(nameof(bossCells));
        }

        /// <summary>경고가 없는 값입니다.</summary>
        internal static Stage1BossWarnings None => new(SoundWaveReservation.Empty, Stage1RoarReservation.Empty, NoCells);

        internal SoundWaveReservation Wave { get; }
        internal Stage1RoarReservation Roar { get; }
        internal IReadOnlyList<CellCoord> BossCells { get; }

        /// <summary>
        /// 지금 Buffer 사실에서 읽습니다. 예약은 <see cref="CombatStateData.SoundWave"/>·<see cref="CombatStateData.Stage1Pattern"/>이고,
        /// 보스는 예약이 있으면 그 보스 ID, 없으면(첫 음파 예고 전 등) 음파 특성을 가진 필드의 적입니다(<see cref="IsWaveBoss"/>).
        /// 보스가 필드에 없거나 죽었으면 보스 칸은 비어 있습니다(Core는 보스가 죽으면 예약을 비움, 확성기도 숨음 — 설계 Q-SP3 A).
        /// </summary>
        internal static Stage1BossWarnings From(CombatStateData state, IReadOnlyList<CharacterData> characters)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (characters == null) throw new ArgumentNullException(nameof(characters));
            SoundWaveReservation wave = state.SoundWave ?? SoundWaveReservation.Empty;
            Stage1RoarReservation roar = state.Stage1Pattern?.Roar ?? Stage1RoarReservation.Empty;
            bool reserved = wave.IsActive || roar.IsActive;
            EntityId bossId = wave.IsActive ? wave.BossId : roar.BossId;
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterData character = characters[i];
                if (reserved ? character.EntityId != bossId : !IsWaveBoss(character))
                    continue;
                if (!CombatStage1BossCells.IsOnFieldAlive(character))
                    break;
                IReadOnlyList<CellCoord> cells = character.OccupiedCells;
                var copy = new CellCoord[cells?.Count ?? 0];
                for (int c = 0; c < copy.Length; c++)
                    copy[c] = cells[c];
                return new Stage1BossWarnings(wave, roar, copy);
            }
            return reserved ? new Stage1BossWarnings(wave, roar, NoCells) : None;
        }

        /// <summary>
        /// 음파 보스인지입니다: 필드에 산 적이고 음파 특성을 가짐. 음파 예약이 오기 전에 확성기를 세울 보스를 찾을 때만 씁니다.
        /// 음파 보스 자격(크기·고정 등)은 Core 규칙이라 여기서 베끼지 않고, 특성 보유만 봅니다(포효 예보가 포효 특성으로 보스를 찾는 것과 같은 꼴).
        /// </summary>
        private static bool IsWaveBoss(CharacterData character)
        {
            return character.Owner == Owner.Enemy && CombatStage1BossCells.IsOnFieldAlive(character)
                && CombatStage1BossCells.HasSoundWave(character);
        }
    }
}
