using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby
{
    /// <summary>
    /// 덱 팝업 화면의 계약입니다. 덱 컨트롤러·Presenter·팝업 수명 연결은 이 계약에만 기대고 구체 화면을 알지 않습니다
    /// (로비 리팩토링 2차 설계 N-56). 게임 규칙이나 View 타입을 참조하지 않습니다.
    /// </summary>
    public interface ILobbyDeckDisplay
    {
        /// <summary>
        /// 닫기 버튼의 입력 슬롯 번호입니다. 목록 칸(0 이상)과 겹치지 않습니다. 화면과 Presenter가 이 값 하나를 함께 읽습니다
        /// (로비 리팩토링 3차 설계 LR3-4).
        /// </summary>
        const int CloseSlot = -1;

        UIId ID { get; }
        bool IsOpen { get; }
        event Action<bool> OpenStateChanged;

        /// <summary>
        /// 화면이 열려 있고 켜져 있어 입력을 받을 수 있는 상태인지입니다. 화면의 입력 수신 판정과 Presenter가 이 답 하나를 함께 씁니다
        /// (로비 리팩토링 2차 설계 N-45).
        /// </summary>
        bool IsShown { get; }

        void SetModel(LobbyDeckDisplayModel model);
        /// <summary>다음 Run의 메인으로 고른 후보에 테두리를 표시합니다. 카드를 누르면 그 후보가 바로 메인이 됩니다.</summary>
        void SetConfirmedMain(EntityKey key);
        void SetPreview(LobbyDeckCardContent card);
        void BindInput(IUIInputReceiver receiver);
    }
}
