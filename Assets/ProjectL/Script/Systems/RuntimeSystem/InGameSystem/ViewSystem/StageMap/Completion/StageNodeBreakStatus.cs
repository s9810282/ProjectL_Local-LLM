namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Completion
{
    /// <summary>현재 효과의 표시 종료와 취소된 세대를 구분합니다. 표시 종료 뒤에도 End로 자원을 반환해야 합니다.</summary>
    internal enum StageNodeBreakStatus
    {
        Playing,
        Completed,
        Cancelled
    }
}
