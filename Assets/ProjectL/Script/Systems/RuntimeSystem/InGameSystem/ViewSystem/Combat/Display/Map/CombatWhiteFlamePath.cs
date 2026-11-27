using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 백염이 다음 진영 끝에 지나갈 두 칸의 식입니다(백염 View 계획 TP-10, 묶음 끝 검토 M1). Core 원본 <c>WhiteFlameMember.Path</c>가 internal이라
    /// View에 사본이 하나 필요하고, 그 사본은 여기 한 곳입니다. 경로 칸 표시와 호버 설명이 함께 부릅니다.
    /// 쓸기 접촉의 가운데/도착 판정은 이 식이 아니라 Core 도착 칸(<c>WhiteFlameMember.Cell</c>)으로 가릅니다(처리기).
    /// </summary>
    /// <remarks>Core가 <c>Path</c>를 공개하면 이 식을 그 호출로 바꿉니다(공유 메모 §4).</remarks>
    internal static class CombatWhiteFlamePath
    {
        /// <summary>한 번에 움직이는 칸 수입니다(가운데 + 도착).</summary>
        internal const int StepCells = 2;

        /// <summary>지나가는 가운데 칸입니다.</summary>
        internal static CellCoord Middle(CellCoord start, CellCoord heading) => start + heading;

        /// <summary>도착 칸입니다.</summary>
        internal static CellCoord Destination(CellCoord start, CellCoord heading) => start + heading + heading;
    }
}
