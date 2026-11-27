using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class CombatSoundWaveImpactEvent : CombatEvent
    {
        public SoundWaveReservation Reservation { get; }

        /// <summary>
        /// 음파가 멈춘 칸입니다(열마다 많아야 하나, x 순). 열을 시작 줄부터 아래로 훑다가 처음 만난 벽 칸 또는 잔해 칸이고, 그 칸과 그 아래 대상은 맞지 않습니다.
        /// 목록에 없는 열은 보드 끝까지 갑니다. 화면 표시(음파 연출이 멈추는 자리)용 사실이며, 같은 충격 계산(<c>SoundWaveImpact.Capture</c>)이 채우고 결과 검증이 대조합니다.
        /// 옛 공개 입구라 남겼고 값은 <see cref="Reach"/>의 멈춘 칸입니다.
        /// </summary>
        public IReadOnlyList<CellCoord> BlockedCells => Reach.StopCells;

        /// <summary>음파가 닿는 범위입니다(시작 줄·멈춘 칸, 음파 예고 끊기 설계 WB1·WB8 — 정렬·검사·찾기·판정은 <see cref="Stage1PatternReach"/> 한 곳).</summary>
        public Stage1PatternReach Reach { get; }

        /// <param name="blockedCells">음파가 멈춘 칸입니다(열마다 많아야 하나, 예약 열 안). 없으면 모든 열이 보드 끝까지 갑니다.</param>
        /// <param name="startRow">음파가 훑기 시작한 줄입니다(보스 맨 아랫줄 바로 아래, 음파 예고 끊기 설계 WB8). 없으면 모름(판 맨 윗줄부터로 봄)입니다.</param>
        public CombatSoundWaveImpactEvent(SoundWaveReservation reservation, IEnumerable<CellCoord> blockedCells = null, int? startRow = null)
            : base(CombatEventKind.SoundWaveImpact)
        {
            Reservation = reservation ?? throw new ArgumentNullException(nameof(reservation));
            if (!reservation.IsActive) throw new ArgumentException("충격에는 활성 음파 예약이 필요합니다.", nameof(reservation));
            Reach = Stage1PatternReach.Of(reservation.Columns, startRow, blockedCells, nameof(blockedCells));
        }

        /// <summary>그 열에서 음파가 멈춘 칸입니다. 없으면(보드 끝까지 감) false입니다. 옛 공개 입구입니다(<see cref="Stage1PatternReach.TryGetStop"/>).</summary>
        public bool TryGetBlockedCell(int column, out CellCoord cell) => Reach.TryGetStop(column, out cell);
    }

    /// <summary>음파가 수행한 피해와 이동의 범위를 닫는다. HP와 위치의 원본은 개별 사건이다.</summary>
    public sealed class CombatSoundWaveSettledEvent : CombatEvent
    {
        private readonly WeakReference<CombatCommandState> _sourceState;
        private readonly WeakReference<IReadOnlyList<CharacterCombatFacts>> _sourceCharacters;
        private readonly WeakReference<EnvironmentSemanticBindings> _sourceBindings;
        public CombatSoundWaveImpactEvent Impact { get; }
        internal IReadOnlyList<CombatEvent> Effects { get; }
        internal IReadOnlyList<(EntityId Recipient, CombatDamageOrigin Origin)> Hits { get; }

        internal CombatSoundWaveSettledEvent(CombatCommandInput input, CombatSoundWaveImpactEvent impact, IEnumerable<CombatEvent> effects,
            IReadOnlyList<(EntityId Recipient, CombatDamageOrigin Origin)> hits) : base(CombatEventKind.SoundWaveSettled)
        {
            Impact = impact ?? throw new ArgumentNullException(nameof(impact));
            _sourceState = new WeakReference<CombatCommandState>(input.State);
            _sourceCharacters = new WeakReference<IReadOnlyList<CharacterCombatFacts>>(input.Characters);
            _sourceBindings = new WeakReference<EnvironmentSemanticBindings>(input.EnvironmentBindings);
            Effects = Array.AsReadOnly(effects.ToArray());
            Hits = Array.AsReadOnly(hits.ToArray());
        }

        // 게시 중에는 전이 입력이 이 사실들을 보유한다. 결과 이력은 과거 보드를 붙들지 않는다.
        internal bool MatchesInput(CombatCommandInput input) =>
            _sourceState.TryGetTarget(out var state) && ReferenceEquals(input.State, state) &&
            _sourceBindings.TryGetTarget(out var bindings) && ReferenceEquals(input.EnvironmentBindings, bindings) &&
            _sourceCharacters.TryGetTarget(out var characters) && ReferenceEquals(input.Characters, characters);
    }
}
