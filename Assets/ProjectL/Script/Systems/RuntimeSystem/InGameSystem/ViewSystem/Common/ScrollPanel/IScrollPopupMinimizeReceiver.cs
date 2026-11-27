namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel
{
    /// <summary>
    /// 두루마리 팝업의 접기·펴기 버튼 입력을 받는 수명 소유자입니다. 위젯(<see cref="ScrollPopupMinimizeControl"/>)은 누름만 전달하고,
    /// 접을 수 있는지·입력 Layer·두루마리 연출은 소유자가 정합니다. EventSystem 콜백(Tick 밖)에서 불리므로 소유자는 예외를 던지지 않고
    /// 오류 경계에 보고합니다.
    /// </summary>
    internal interface IScrollPopupMinimizeReceiver
    {
        void MinimizeRequested();
        void RestoreRequested();
    }
}
