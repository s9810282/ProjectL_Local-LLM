namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageSelectionInput
{
    /// <summary>맵 View가 받는 입력입니다. 노드 판별과 명령 기록은 수신 View가 담당합니다.</summary>
    public interface IStageSelectionInputReceiver
    {
        void PointerMoved(float screenX, float screenY);

        /// <summary>휠로 맵 카메라 이동을 요청합니다. 양수는 화면 위, 음수는 아래 방향입니다.</summary>
        void ScrollRequested(float scrollY, float screenX, float screenY);

        void SelectPressed(float screenX, float screenY);
        void SelectReleased(float screenX, float screenY);

        /// <summary>누르던 선택의 강제 종료입니다. 선택 확정으로 처리하지 않습니다.</summary>
        void SelectCanceled();

        void ConfirmRequested();

        /// <summary>사용자가 취소 액션을 실행했습니다. 강제 종료와 구분합니다.</summary>
        void CancelRequested();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal interface IStageSelectionDevelopmentInputReceiver
    {
        void DevelopmentGrantRunGoldRequested();
        void DevelopmentNextChapterRequested();
        /// <summary>그 챕터의 보스 전투로 바로 들어가 달라는 개발 단축키입니다(F8 = 1장, F9 = 2장 기본).</summary>
        void DevelopmentBossEntryRequested(int chapterKey);
    }
#endif
}
