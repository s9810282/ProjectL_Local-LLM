using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using TailBossPresentation = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.TailBossPresentation;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts
{
    /// <summary>
    /// 호버·정보창이 챕터 2 꼬리 보스 표시에 닿는 좁은 입구입니다(꼬리 보스 View 계획 Tb.6·Td.4). 구현은 꼬리 보스 표시(<c>FieldTailBossPresenter</c>)이고,
    /// 근거는 마지막으로 그린 Core 표시 사실(<c>TailBossPresentation</c>) 하나입니다. 꼬리 보스 패턴이 없는 전투면 늘 "없음"이고 아무것도 하지 않습니다.
    /// </summary>
    internal interface ICombatTailBossInspection
    {
        /// <summary>
        /// 그 칸이 노출된 꼬리 칸이면 보스 ID를 줍니다. 꼬리 칸은 보스의 접촉 부위라 칸 → 캐릭터 찾기(점유 칸만 봄)로는 보스가 잡히지 않아,
        /// 호버·정보창이 그 찾기에서 아무도 못 찾았을 때 묻습니다(계획 Td.4).
        /// </summary>
        bool TryGetTailOwnerAt(CellCoord cell, out EntityId boss);

        /// <summary>
        /// 호버가 고른 유닛입니다(없으면 <see cref="EntityId.Empty"/>). 꼬리 보스면 휩쓸기 범위를 보입니다(설계 Q-TB4 A — 보스 호버 때도 범위·화살표).
        /// </summary>
        void SetInspectedUnit(EntityId unit);

        /// <summary>
        /// 마지막으로 그린 표시 사실입니다(결과 끝·진입). 꼬리 보스 패턴이 없거나 끝났으면 null입니다. 환경 설명이 경고 칸·꼬리 칸을 고를 때 다시 만들지 않고 이것을 읽습니다
        /// (묶음 끝 검토 L3 — 호버는 결과 사이에만 열려 같은 게시의 값).
        /// </summary>
        TailBossPresentation Shown { get; }
    }
}
