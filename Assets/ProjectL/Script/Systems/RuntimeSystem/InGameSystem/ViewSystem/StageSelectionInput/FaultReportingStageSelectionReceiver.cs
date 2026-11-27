using System;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev;
#endif

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageSelectionInput
{
    /// <summary>
    /// 맵 선택 입력 콜백(InputSystem, 런타임 Tick 밖)의 예외를 오류 경계로 보냅니다. 이미 정지했으면 안쪽을 부르지 않습니다
    /// (스테이지 선택 리팩토링 설계 §2.4, 로비 <c>FaultReportingLobbyReceiver</c>와 같은 꼴).
    /// </summary>
    internal sealed class FaultReportingStageSelectionReceiver : IStageSelectionInputReceiver
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        , IStageSelectionDevelopmentInputReceiver
#endif
    {
        private readonly IStageSelectionInputReceiver _inner;
        private readonly RuntimeFaultBoundary _faults;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private readonly IDevelopmentTools _developmentTools;
#endif

        internal FaultReportingStageSelectionReceiver(IStageSelectionInputReceiver inner, RuntimeFaultBoundary faults
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            , IDevelopmentTools developmentTools = null
#endif
            )
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _faults = faults ?? throw new ArgumentNullException(nameof(faults));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _developmentTools = developmentTools;
#endif
        }

        public void PointerMoved(float screenX, float screenY)
        {
            if (_faults.IsFaulted) return;
            try { _inner.PointerMoved(screenX, screenY); }
            catch (Exception error) { _faults.Report(error); }
        }

        public void ScrollRequested(float scrollY, float screenX, float screenY)
        {
            if (_faults.IsFaulted) return;
            try { _inner.ScrollRequested(scrollY, screenX, screenY); }
            catch (Exception error) { _faults.Report(error); }
        }

        public void SelectPressed(float screenX, float screenY)
        {
            if (_faults.IsFaulted) return;
            try { _inner.SelectPressed(screenX, screenY); }
            catch (Exception error) { _faults.Report(error); }
        }

        public void SelectReleased(float screenX, float screenY)
        {
            if (_faults.IsFaulted) return;
            try { _inner.SelectReleased(screenX, screenY); }
            catch (Exception error) { _faults.Report(error); }
        }

        public void SelectCanceled()
        {
            if (_faults.IsFaulted) return;
            try { _inner.SelectCanceled(); }
            catch (Exception error) { _faults.Report(error); }
        }

        public void ConfirmRequested()
        {
            if (_faults.IsFaulted) return;
            try { _inner.ConfirmRequested(); }
            catch (Exception error) { _faults.Report(error); }
        }

        public void CancelRequested()
        {
            if (_faults.IsFaulted) return;
            try { _inner.CancelRequested(); }
            catch (Exception error) { _faults.Report(error); }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const int RunGoldPerPress = 1000;

        public void DevelopmentGrantRunGoldRequested()
        {
            if (_faults.IsFaulted || _developmentTools == null) return;
            try
            {
                var result = _developmentTools.GrantCurrentGold(RunGoldPerPress);
                // 개발 단축키는 거절돼도 화면에 아무것도 안 나와, 이유를 콘솔에 남긴다.
                if (result.Applied)
                    UnityEngine.Debug.Log($"[개발 F2] Run 골드 +{RunGoldPerPress} ({result.Before} → {result.After})");
                else
                    UnityEngine.Debug.LogWarning($"[개발 F2] Run 골드 지급 거절: {result.Reason} " +
                        "(상점·훈련소 방문 중이고 아직 사지 않았을 때만 됩니다)");
            }
            catch (Exception error) { _faults.Report(error); }
        }

        public void DevelopmentNextChapterRequested()
        {
            if (_faults.IsFaulted || _developmentTools == null) return;
            try
            {
                var context = _developmentTools.ReadContext();
                if (!context.IsAvailable)
                {
                    UnityEngine.Debug.LogWarning($"[개발 F3] 다음 챕터 이동 거절: {context.AvailabilityReason}");
                    return;
                }
                var result = _developmentTools.GoToNextChapter(context);
                if (result.Applied)
                    UnityEngine.Debug.Log($"[개발 F3] 챕터 {context.ChapterKey} → {result.TargetChapterKey} 이동");
                else
                    UnityEngine.Debug.LogWarning($"[개발 F3] 다음 챕터 이동 거절: {result.Reason}");
            }
            catch (Exception error) { _faults.Report(error); }
        }

        public void DevelopmentBossEntryRequested(int chapterKey)
        {
            if (_faults.IsFaulted || _developmentTools == null) return;
            try
            {
                // 여러 프레임에 걸친 진행 로그는 요청(DevBossEntry)이 남깁니다. 여기서는 바로 거절만 남깁니다.
                if (!_developmentTools.RequestBossEntry(chapterKey, out string refusal))
                    UnityEngine.Debug.LogWarning($"[개발 {chapterKey}장 보스] 거절: {refusal}");
            }
            catch (Exception error) { _faults.Report(error); }
        }
#endif
    }
}
