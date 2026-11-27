using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>
    /// 메테오 경고·불길 칸 호버 설명에 넣을 값입니다(메테오 View 설계 MT5). 수치는 Core 설정(<see cref="MeteorGimmickSpec"/>)과
    /// 상태의 경계 누계에서 그대로 읽고, View는 규칙을 베끼지 않습니다.
    /// </summary>
    internal sealed class CombatMeteorHoverFact
    {
        internal CombatMeteorHoverFact(MeteorGimmickSpec spec, long remainingTurns)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            RemainingTurns = remainingTurns;
        }

        /// <summary>그 운석 기믹의 Core 설정입니다.</summary>
        internal MeteorGimmickSpec Spec { get; }

        /// <summary>경고 칸이면 충돌까지, 불길 칸이면 불길이 사라질 때까지 남은 진영 턴 종료 수입니다(경계 누계 − 지금 누계).</summary>
        internal long RemainingTurns { get; }
    }
}
