namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>닫힌 덱 편집 화면의 열기 의도를 받습니다. 열 수 있는지의 판단은 Controller가 맡습니다.</summary>
    public interface IDeckEditOpenReceiver
    {
        void RequestOpen();
    }
}
