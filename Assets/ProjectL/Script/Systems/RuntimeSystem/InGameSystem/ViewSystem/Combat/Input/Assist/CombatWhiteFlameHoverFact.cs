using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>
    /// 백염 불꽃 칸 호버 설명에 넣을 값입니다(백염 View 설계 WF7, 계획 TP-17). 수치는 Core 불꽃 상태(<see cref="WhiteFlameMember"/>)에서 그대로 읽고,
    /// 움직일 칸 수는 경로 식 사본 한 곳(<see cref="CombatWhiteFlamePath"/>)을 씁니다. 방향 글자는 카메라 회전 때문에 쓰지 않습니다(방향은 화살표가 보임).
    /// </summary>
    internal sealed class CombatWhiteFlameHoverFact
    {
        internal CombatWhiteFlameHoverFact(WhiteFlameMember flame)
        {
            Flame = flame;
        }

        /// <summary>그 칸의 Core 불꽃입니다.</summary>
        internal WhiteFlameMember Flame { get; }

        /// <summary>검은 불꽃이 다시 희게 될 때까지 남은 진영 턴 종료 수입니다. 흰 불꽃은 0입니다.</summary>
        internal int Cooldown => Flame.RemainingCooldown;

        /// <summary>다음 진영 끝에 움직일 칸 수입니다. 예고 방향이 있으면 2, 없으면 0입니다.</summary>
        internal int MoveCells => Flame.Heading.HasValue ? CombatWhiteFlamePath.StepCells : 0;
    }
}
