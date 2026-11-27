namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement
{
    /// <summary>
    /// 걸음 하나의 이동 종류입니다(걸음 모양 설계 ST1). 종류의 성질은 <see cref="CombatMovementKinds"/>가, 걸음 모양은 <see cref="CombatStepStyles"/>가 정합니다.
    /// 판정 원본은 Core 이동 원인을 읽는 <see cref="CombatMovementKinds.Of"/> 하나이고, 이동 표시(<c>CombatMovementPresentation</c>)와 적 행동 간격이 부릅니다.
    /// 장애물 건너뛰기 같은 나중 종류는 Core가 사건 사실로 알려 줄 때 값 하나, 성질 한 줄, 모양 표 한 줄을 더합니다(설계 ST6).
    /// </summary>
    internal enum CombatMovementKind
    {
        /// <summary>자발 이동(아군·적의 경로 걸음)입니다.</summary>
        Voluntary = 0,

        /// <summary>밀림(넉백·충격 볼트·공격 강제 이동, 끌어오기 레인)입니다.</summary>
        Forced = 1,

        /// <summary>날려 보내는 밀림(작렬)입니다. 성질은 밀림과 같고 걸음 모양만 다릅니다(작렬 View 설계 CV5).</summary>
        Flung = 2,

        /// <summary>
        /// 용암 분출이 솟구쳐 날린 착지입니다(용암 분출 View 설계 LE4). 성질은 밀림과 같고(돌지 않음), 넉백 젖힘은 하지 않으며 걸음 모양만 높은 호입니다.
        /// 걸음 사건만으로는 일반 밀림과 구분되지 않아 결과 시작 해석(<c>CombatLaunchMoves</c>)을 받는 판정(<c>CombatMovementKinds.Of(step, launches)</c>)만 이 값을 돌려줍니다.
        /// </summary>
        Launched = 3
    }
}
