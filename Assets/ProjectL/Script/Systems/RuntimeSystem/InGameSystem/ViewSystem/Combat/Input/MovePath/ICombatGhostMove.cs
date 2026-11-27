using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.MovePath
{
    /// <summary>
    /// 고스트 공격 중 공격 입력이 이동 입력에 하는 일입니다(고스트 공격 설계 GA4·GA5, 계획 c.1). 구현은 경로 입력(<see cref="CombatPathInput"/>)이고,
    /// 연결은 입력 기능 묶음(<c>CombatInteraction</c>) 생성자 한 곳입니다.
    /// </summary>
    internal interface ICombatGhostMove
    {
        /// <summary>승인된 고스트 이동을 제출하고 명령 번호를 돌려줍니다. 제출하면 고스트·경로 표시를 정리합니다. 못 하면 false입니다.</summary>
        bool TrySubmitGhostMove(out int commandNumber);

        /// <summary>출발 칸 기준으로 그 빈 칸에 새 고스트를 세웁니다. 이동 범위 밖이거나 세울 수 없으면 지금 고스트를 정리하고 false입니다.</summary>
        bool TryRetargetGhost(CellCoord cell);

        /// <summary>고스트(클릭 후보)와 그 표시를 버립니다. 이미 없으면 아무것도 하지 않습니다.</summary>
        void CancelGhost();
    }
}
