#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>개발 전투 정의가 실제로 읽은 스테이지 키를 View에 제공합니다.</summary>
    internal interface IDevBattleStageSelection
    {
        int? LoadedStageKey { get; }

        /// <summary>배경과 바닥을 전투 정의에 맞춰야 하는 챕터의 스테이지 키입니다. null이면 진입 노드의 외형을 씁니다.</summary>
        int? GetFieldStageOverride(int chapterKey);
    }
}
#endif
