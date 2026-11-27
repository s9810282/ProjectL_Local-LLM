using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input
{
    /// <summary>
    /// 결과를 기다리는 시작/턴 종료/이동 되돌리기 명령 하나입니다(설계 §7.2, W5·W14). 종류와 Buffer가 돌려준 번호만 담습니다.
    /// 두 개의 대기 플래그나 별도 번호 필드를 두지 않습니다.
    /// </summary>
    internal readonly struct PendingInputCommand
    {
        internal PendingInputCommand(CombatViewCommandKind kind, int number)
        {
            RequireSupportedKind(kind);
            if (number <= 0)
                throw new ArgumentOutOfRangeException(nameof(number));

            Kind = kind;
            Number = number;
        }

        internal CombatViewCommandKind Kind { get; }

        internal int Number { get; }

        internal static void RequireSupportedKind(CombatViewCommandKind kind)
        {
            if (kind != CombatViewCommandKind.EnterCombat && kind != CombatViewCommandKind.EndPlayerTurn
                && kind != CombatViewCommandKind.UndoMove
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                && kind != CombatViewCommandKind.DevelopmentVictory
#endif
                )
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "이 명령은 결과 대기를 지원하지 않습니다.");
        }
    }
}
