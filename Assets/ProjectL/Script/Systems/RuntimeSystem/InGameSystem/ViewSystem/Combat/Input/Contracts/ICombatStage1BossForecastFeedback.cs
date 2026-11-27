using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts
{
    /// <summary>
    /// 1장 보스 패턴 예보 답을 경고 표시에 넘기는 입구입니다(음파 예고 끊기 설계 WB5·WB6·WR5, 계획 TP-7·TP-W1·TP-W12).
    /// 패턴 예보 조회(<c>CombatStage1BossForecastTracker</c>)만 부릅니다. 구현: 1장 보스 경고 표시(<c>FieldStage1BossPresenter</c>).
    /// </summary>
    /// <remarks>
    /// 지금 보이는 경고의 예약과 같은 값일 때만 닿는 범위를 바꾸고 그 경고 칸을 다시 칠합니다. 확성기·방향 표지는 건드리지 않습니다(TP-6).
    /// 예약이 다르거나(다음 예고가 왔거나 정산됨) 아직 그린 적이 없으면 받지 않고 false입니다. 조회 객체는 받지 않은 답을 들고 있다가 다시 건넵니다(TP-W12).
    /// 해제 뒤 호출은 무시하고 false입니다.
    /// </remarks>
    internal interface ICombatStage1BossForecastFeedback
    {
        /// <summary>그 음파 예약이 지금 상태에서 닿는 범위를 넘깁니다. 받았으면(바뀜이 없어도) true입니다.</summary>
        bool SetWaveReach(SoundWaveReservation reservation, Stage1PatternReach reach);

        /// <summary>그 포효 예약이 지금 상태에서 닿는 범위를 넘깁니다. 받았으면(바뀜이 없어도) true입니다.</summary>
        bool SetRoarReach(Stage1RoarReservation reservation, Stage1PatternReach reach);
    }
}
