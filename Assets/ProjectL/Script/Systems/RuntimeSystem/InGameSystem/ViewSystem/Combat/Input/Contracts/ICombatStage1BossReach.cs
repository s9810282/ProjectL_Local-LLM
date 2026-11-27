using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts
{
    /// <summary>
    /// 1장 보스 경고가 지금 보이는 닿는 범위를 읽는 입구입니다(음파 예고 끊기 설계 WB5·WR5, 계획 TP-7·TP-W11). 경고 칸 호버 설명(<c>CombatEnvironmentText</c>)이
    /// 경고 표시와 같은 칸으로 자르려고 씁니다. 구현: 1장 보스 경고 표시(<c>FieldStage1BossPresenter</c>).
    /// </summary>
    internal interface ICombatStage1BossReach
    {
        /// <summary>
        /// 기억한 닿는 범위가 바뀔 때마다 오르는 판 번호입니다(검토 M1). 호버 설명 캐시가 열쇠에 넣어, 예보 답으로 경고가 바뀌면 설명도 다시 만듭니다.
        /// </summary>
        int Version { get; }

        /// <summary>그 음파 예약에 대해 지금 보이는 닿는 범위입니다. 보이는 음파 경고의 예약과 같은 값이 아니면 <see cref="Stage1PatternReach.None"/>입니다.</summary>
        Stage1PatternReach WaveReachFor(SoundWaveReservation reservation);

        /// <summary>그 포효 예약에 대해 지금 보이는 닿는 범위입니다. 보이는 포효 경고의 예약과 같은 값이 아니면 <see cref="Stage1PatternReach.None"/>입니다.</summary>
        Stage1PatternReach RoarReachFor(Stage1RoarReservation reservation);
    }
}
