#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.Development
{
    internal interface IDevelopmentStateCommands : IServiceModule
    {
        DevelopmentContext ReadContext();
        DevelopmentGoldResult GrantGold(DevelopmentContext expected, int amount);
        DevelopmentGoldResult GrantCurrentGold(int amount);
        DevelopmentUnitResult GrantUnit(DevelopmentContext expected, EntityKey key);
        DevelopmentNavigationResult SkipNextNode(DevelopmentContext expected, StageNodeId nodeId);
        DevelopmentNavigationResult PrepareJumpToNode(DevelopmentContext expected, StageNodeId targetNodeId);
        /// <summary>
        /// 보스 전투 노드 바로 앞까지 건너뜁니다. <see cref="PrepareJumpToNode"/>와 같지만 보스가 아닌 모든 노드(상점·회복·강화 포함)를 통과로 표시합니다
        /// (개발 단축키 F8·F9, 2026-11-26). 대상이 보스 전투 노드가 아니면 <c>InvalidTarget</c>입니다.
        /// </summary>
        DevelopmentNavigationResult PrepareBossJump(DevelopmentContext expected, StageNodeId bossNodeId);
        DevelopmentChapterResult GoToNextChapter(DevelopmentContext expected);
    }

    /// <summary>기존 Core 그룹에서 선택적으로 조립한 개발 기능만 조회한다.</summary>
    internal interface IDevelopmentStateProvider
    {
        IDevelopmentStateCommands DevelopmentState { get; }
    }
}
#endif
