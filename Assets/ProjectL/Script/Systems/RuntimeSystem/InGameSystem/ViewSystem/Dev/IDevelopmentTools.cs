#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>StageSelect에서 현재 화면이 허용하는 개발 명령 창구다. 여러 프레임에 걸친 보스 바로 진입 요청(<see cref="RequestBossEntry"/>)도 건다.</summary>
    public interface IDevelopmentTools : IServiceModule
    {
        DevelopmentContext ReadContext();
        DevelopmentGoldResult GrantGold(DevelopmentContext expected, int amount);
        DevelopmentGoldResult GrantCurrentGold(int amount);
        DevelopmentUnitResult GrantUnit(DevelopmentContext expected, EntityKey key);
        DevelopmentNavigationResult SkipNextNode(DevelopmentContext expected, StageNodeId nodeId);
        DevelopmentNavigationResult PrepareJumpToNode(DevelopmentContext expected, StageNodeId targetNodeId);
        /// <summary>보스 전투 노드 바로 앞까지, 보스가 아닌 모든 노드를 통과로 표시하며 건너뜁니다(Core <c>PrepareBossJump</c>).</summary>
        DevelopmentNavigationResult PrepareBossJump(DevelopmentContext expected, StageNodeId bossNodeId);
        DevelopmentChapterResult GoToNextChapter(DevelopmentContext expected);

        /// <summary>
        /// 그 챕터 보스 전투로 바로 들어가는 요청을 하나 겁니다(개발 보스 진입 설계 DB3). 여러 프레임에 걸쳐 이 도구가 진행합니다.
        /// 바로 시작할 수 없으면(이미 진행 중·지금 못 씀·갈 수 없는 챕터·챕터 이동 거절) false와 이유를 돌려줍니다.
        /// </summary>
        bool RequestBossEntry(int chapterKey, out string refusal);
    }
}
#endif
