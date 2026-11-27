using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results
{
    /// <summary>
    /// 지금 예약된 1장 보스 패턴(음파·포효)이 지금 상태에서 어디까지 닿는지의 예보 조회 결과입니다(음파 예고 끊기 설계 WB2·WR3, 계획 TP-3·TP-W9).
    /// 실제 충격과 같은 훑기(<c>Stage1PatternShadow</c>)를 지금 상태에 돌린 답이며, 게임 상태를 바꾸지 않습니다.
    /// </summary>
    /// <remarks>
    /// 예고 ~ 충격 사이에 잔해가 부서지거나 기둥 잔해 벽이 생기면 답이 바뀝니다. 계산한 전투·조회 판·진영 턴은 도장(<see cref="Matches"/>)으로 대조해
    /// 낡은 답을 버립니다. 예약이 없는 쪽은 예약이 <c>Empty</c>, 닿는 범위가 <see cref="Stage1PatternReach.None"/>입니다.
    /// </remarks>
    public sealed class Stage1BossForecastResult
    {
        /// <summary>계산한 전투 번호입니다.</summary>
        public long BattleInstanceId { get; }

        /// <summary>계산에 쓴 조회 원본 판입니다.</summary>
        public long QueryRevision { get; }

        /// <summary>계산한 진영 턴 순번입니다.</summary>
        public long ControllerTurnSequence { get; }

        /// <summary>계산에 쓴 음파 예약입니다(불변). 묻는 쪽은 지금 예약과 <see cref="SoundWaveReservation.SameValues"/>로 대조합니다.</summary>
        public SoundWaveReservation Wave { get; }

        /// <summary>지금 상태에서 음파가 닿는 범위입니다.</summary>
        public Stage1PatternReach WaveReach { get; }

        /// <summary>계산에 쓴 포효 예약입니다(불변). 묻는 쪽은 지금 예약과 <see cref="Stage1RoarReservation.SameValues"/>로 대조합니다.</summary>
        public Stage1RoarReservation Roar { get; }

        /// <summary>지금 상태에서 포효가 닿는 범위입니다.</summary>
        public Stage1PatternReach RoarReach { get; }

        internal Stage1BossForecastResult(long battleInstanceId, long queryRevision, long controllerTurnSequence,
            SoundWaveReservation wave, Stage1PatternReach waveReach, Stage1RoarReservation roar, Stage1PatternReach roarReach)
        {
            Wave = wave ?? throw new ArgumentNullException(nameof(wave));
            WaveReach = waveReach ?? throw new ArgumentNullException(nameof(waveReach));
            Roar = roar ?? throw new ArgumentNullException(nameof(roar));
            RoarReach = roarReach ?? throw new ArgumentNullException(nameof(roarReach));
            if (!waveReach.FitsIn(wave.Columns))
                throw new ArgumentException("음파 예보의 멈춘 칸이 예약 열 밖입니다.", nameof(waveReach));
            if (!roarReach.FitsIn(roar.Columns))
                throw new ArgumentException("포효 예보의 멈춘 칸이 부채꼴 열 밖입니다.", nameof(roarReach));
            BattleInstanceId = battleInstanceId;
            QueryRevision = queryRevision;
            ControllerTurnSequence = controllerTurnSequence;
        }

        /// <summary>그 전투·조회 판·진영 턴에서 계산한 답인지입니다.</summary>
        public bool Matches(long battleInstanceId, long queryRevision, long controllerTurnSequence) =>
            QueryRevision != 0 && BattleInstanceId == battleInstanceId && QueryRevision == queryRevision &&
            ControllerTurnSequence == controllerTurnSequence;
    }
}
