using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class CombatSoundWaveWarningEvent : CombatEvent, IEnvironmentRandomEvidence
    {
        public SoundWaveReservation Reservation { get; }
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }

        /// <summary>
        /// 예고 순간의 상태에서 음파가 닿는 범위입니다(시작 줄·멈출 칸, 음파 예고 끊기 설계 WB3·WB8). 충격과 같은 훑기(<c>Stage1PatternShadow</c>)가 채우고 공개 검증이 대조합니다.
        /// 예고 ~ 충격 사이에 바뀔 수 있으므로 그 뒤의 값은 예보 조회가 맡습니다. 맞는 칸은 늘 충격 사건이 정합니다.
        /// </summary>
        public Stage1PatternReach Reach { get; }

        /// <param name="reach">예고 순간 음파가 닿는 범위입니다. 없으면 모름(판 맨 윗줄부터 끝까지로 봄)입니다.</param>
        public CombatSoundWaveWarningEvent(SoundWaveReservation reservation,
            uint? expectedRandomState = null, uint? finalRandomState = null, Stage1PatternReach reach = null) : base(CombatEventKind.SoundWaveWarning)
        {
            Reservation = reservation ?? throw new ArgumentNullException(nameof(reservation));
            if (!reservation.IsActive || expectedRandomState.HasValue != finalRandomState.HasValue)
                throw new ArgumentException("음파 예고에는 활성 예약과 일치하는 난수 근거가 필요합니다.");
            Reach = reach ?? Stage1PatternReach.None;
            if (!Reach.FitsIn(reservation.Columns))
                throw new ArgumentException("음파 예고의 멈춘 칸이 예약 열 밖입니다.", nameof(reach));
            ExpectedRandomState = expectedRandomState;
            FinalRandomState = finalRandomState;
        }
    }
}
