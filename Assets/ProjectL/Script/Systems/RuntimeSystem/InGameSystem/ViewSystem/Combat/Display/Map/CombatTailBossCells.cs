using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using TailBossPatternPhase = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.TailBossPatternPhase;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 꼬리 칸의 주인 규칙 한 곳입니다(꼬리 보스 View 설계 TB7, 계획 Td.4). 노출된 꼬리 칸은 따로 된 캐릭터가 아니라 보스의 접촉 부위라(구현 계획 §2.3),
    /// 칸 → 캐릭터 찾기(<c>CombatCharacterQueries.FindAnyAt</c> — 점유 칸만 봄)로는 보스가 잡히지 않습니다. 호버·정보창·환경 설명이 그 찾기 앞에 이 함수를 부릅니다.
    /// </summary>
    /// <remarks>근거는 같은 게시의 Core 표시 사실(<see cref="TailBossPresentation.TailCell"/>) 하나입니다. View가 국면으로 꼬리 칸을 짐작하지 않습니다.</remarks>
    internal static class CombatTailBossCells
    {
        /// <summary>
        /// 그 표시 사실에서 꼬리가 드러나 보이는지입니다(꼬리 그리기·"꼬리 넣은 채" 상태 맞추기가 함께 부르는 판정 한 곳, 묶음 끝 검토 M1).
        /// 표시 사실이 없거나 패턴이 끝났거나 꼬리 칸이 없으면 false입니다.
        /// </summary>
        internal static bool IsTailShown(TailBossPresentation presentation) =>
            presentation != null && presentation.Phase != TailBossPatternPhase.Finished && presentation.TailCell.HasValue;

        /// <summary>그 칸이 노출된 꼬리 칸이면 보스 ID를 돌려줍니다. 일반 전투(표시 사실 없음)·꼬리가 없는 국면이면 false입니다.</summary>
        internal static bool TryGetOwnerAt(TailBossPresentation presentation, CellCoord cell, out EntityId boss)
        {
            if (presentation?.TailCell is CellCoord tail && tail == cell)
            {
                boss = presentation.BossId;
                return true;
            }
            boss = EntityId.Empty;
            return false;
        }
    }
}
