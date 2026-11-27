using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Artifact;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 팝업 문구를 소유합니다. 팝업 안 문구 칸에는 상태(도메인 정지 > 데이터 대기)만 두고,
    /// 편집을 시도해 실패한 결과는 화면 가운데 공용 안내로 한 번 알립니다(로비 출발 거절·스테이지 선택 실패 안내와 같은 길).
    /// 끄는 동안의 실패(막힌 칸)는 문구 없이 빨간 미리보기로만 보입니다(2026-11-26, 옛 프리뷰 문구 칸을 걷음).
    /// </summary>
    internal sealed class ArtifactPopupStatus
    {
        // 편집 실패 안내 시간(초)입니다. 로비 출발 거절 안내와 같은 기획 확인 전 임시 값입니다.
        private const float EditFailureNoticeSeconds = 3f;
        private readonly IArtifactPopupDisplay _screen;
        private readonly IUITextPresentation _text;
        private bool _active = true;
        private bool _waiting;
        private bool _stopped;
        private string _shown;
        private int _reportedEditNumber;

        internal ArtifactPopupStatus(IArtifactPopupDisplay screen, IUITextPresentation text)
        {
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _text = text ?? throw new ArgumentNullException(nameof(text));
        }

        internal void ResetDisplay(bool waiting)
        {
            _active = true;
            _waiting = waiting;
            _shown = null;
        }

        /// <summary>숨긴 화면의 문구 칸을 다시 그리지 않게 막습니다.</summary>
        internal void Suspend() => _active = false;

        internal void SetWaiting(bool waiting)
        {
            _waiting = waiting;
            Render();
        }

        /// <summary>아티팩트 도메인 정지를 반영합니다. 바뀐 때만 다시 그립니다(로비 리팩토링 2차 설계 M-06).</summary>
        internal void SetStopped(bool stopped)
        {
            if (_stopped == stopped) return;
            _stopped = stopped;
            Render();
        }

        /// <summary>
        /// 편집 결과를 한 번만 받습니다. 실패면 보이는 중일 때만 가운데 안내로 알립니다.
        /// 숨긴 동안 도착한 실패는 버립니다(사용자가 팝업을 닫은 뒤라 알릴 화면이 없습니다).
        /// 도메인이 멈췄으면 정지 문구가 이미 이유를 말하므로 따로 알리지 않습니다.
        /// </summary>
        internal void SetEdit(ArtifactCommandResult edit, bool isVisible)
        {
            if (edit.RequestNumber <= _reportedEditNumber) return;
            _reportedEditNumber = edit.RequestNumber;
            if (!isVisible || _stopped || edit.Result.Succeeded) return;
            _text.ShowNotice(ArtifactPopupText.ForEdit(edit.Result), EditFailureNoticeSeconds);
        }

        private void Render()
        {
            if (!_active) return;
            string message = _stopped ? ArtifactPopupText.Stopped
                : _waiting ? ArtifactPopupText.Waiting : string.Empty;
            if (_shown == message) return;
            _screen.ShowStatus(message);
            _shown = message;
        }
    }
}
