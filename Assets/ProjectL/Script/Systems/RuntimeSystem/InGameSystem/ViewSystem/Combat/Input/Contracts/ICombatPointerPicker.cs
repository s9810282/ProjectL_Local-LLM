using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts
{
    /// <summary>
    /// 화면 좌표가 무엇을 가리키는지 알려 주는 좁은 계약입니다(설계 §7, E.1).
    /// CombatInteraction이 카메라·Transform을 모르고 순수 C#으로 남도록 씁니다.
    /// </summary>
    /// <remarks>구현: 포인터 매퍼(<c>CombatPointerMapper</c>, 씬 표시 나누기 설계 DS2). 연결 전·해제 뒤는 false입니다.</remarks>
    internal interface ICombatPointerPicker
    {
        /// <summary>화면 좌표 아래의 필드 칸입니다. 필드 밖이면 false입니다.</summary>
        /// <remarks>손패 선택은 유지 덱 카드(UI 입구)가 맡으므로 이 계약에는 손패 집기·손패 영역이 없습니다(View 단계 설계 W4).</remarks>
        bool TryPickCell(float screenX, float screenY, out CellCoord cell);

        /// <summary>
        /// 화면 좌표 아래의 필드 칸과 그 칸 안의 격자 점입니다. 칸 (x, y)는 격자 점 [x, x+1) × [y, y+1)이고, 칸은 <see cref="TryPickCell"/>과 같습니다.
        /// 필드 밖이면 false입니다. 칸보다 잘게 포인터 위치가 필요한 입력(죽음의 손 휩쓸기 쪽 고르기)이 씁니다.
        /// </summary>
        bool TryPickPoint(float screenX, float screenY, out CellCoord cell, out float gridX, out float gridY);
    }
}
