using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>아티팩트 화면을 공통 팝업 수명에 연결합니다.</summary>
    internal sealed class ArtifactPopupViewScreen : IPopupViewScreen
    {
        private readonly IArtifactPopupLifetime _screen;

        internal ArtifactPopupViewScreen(IArtifactPopupLifetime screen)
        {
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
        }

        // 화면 ID의 원본은 UI 자신(UIBase.ID)입니다. 덱 화면 연결과 같은 꼴입니다(로비 리팩토링 3차 설계 LR3-7).
        public UIId Id => _screen.ID;
        public bool IsOpen => _screen.IsOpen;

        public void Subscribe(Action<bool> openStateChanged)
        {
            _screen.OpenStateChanged += openStateChanged;
        }

        public void Unsubscribe(Action<bool> openStateChanged)
        {
            _screen.OpenStateChanged -= openStateChanged;
        }
    }
}
