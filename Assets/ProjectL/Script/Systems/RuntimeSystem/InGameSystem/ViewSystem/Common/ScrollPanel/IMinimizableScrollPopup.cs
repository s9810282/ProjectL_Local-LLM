namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel
{
    /// <summary>
    /// 접기·펴기 위젯을 가진 두루마리 팝업 화면입니다. 값이 null이면 접기를 쓰지 않는 화면이라는 명시적 선택입니다
    /// (필수 여부는 화면이 검사합니다). 팝업 수명 소유자가 <see cref="IScrollPopupDisplay"/>와 함께 선택적으로 읽습니다.
    /// </summary>
    public interface IMinimizableScrollPopup
    {
        ScrollPopupMinimizeControl MinimizeControl { get; }
    }
}
