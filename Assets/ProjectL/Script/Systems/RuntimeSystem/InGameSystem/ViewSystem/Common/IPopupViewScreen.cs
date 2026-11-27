using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common
{
    /// <summary>팝업 화면의 열림 상태와 알림을 연결합니다.</summary>
    internal interface IPopupViewScreen
    {
        UIId Id { get; }
        bool IsOpen { get; }

        /// <summary>열림 상태 알림을 받습니다.</summary>
        /// <remarks>
        /// 구독자는 예외를 던지지 않습니다. 알림은 화면 OnDisable 등 Unity 콜백 안에서도 나므로, 팝업 수명은 자기 처리의 예외를
        /// 직접 오류 경계로 보냅니다(로비 리팩토링 3차 설계 LR3-6). 이미 닫힌 화면에 Hide를 다시 불러도 닫힘 알림을 내지 않는 것이
        /// 화면의 약속입니다.
        /// </remarks>
        void Subscribe(Action<bool> openStateChanged);
        void Unsubscribe(Action<bool> openStateChanged);
    }
}
