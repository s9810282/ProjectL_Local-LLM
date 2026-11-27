using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Configuration;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.LobbyInput
{
    /// <summary>PlayerInputActions의 로비 시설 입력 이름입니다.</summary>
    internal static class LobbyInputNames
    {
        internal const string Map = "Lobby";
        /// <summary>덱 팝업 입력 Layer 이름입니다(로비 리팩토링 3차 설계 LR3-7).</summary>
        internal const string DeckPopupLayer = "LobbyDeckPopup";
        internal const string CommonMap = GlobalInputNames.CommonMap;
        internal const string PointerPosition = "PointerPosition";
        internal const string Select = "Select";
    }
}
