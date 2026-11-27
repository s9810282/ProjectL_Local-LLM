using System;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Configuration;
#endif
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Data;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using InputState = UnityEngine.InputSystem.LowLevel.InputState;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageSelectionInput
{
    /// <summary>맵 선택 입력을 해석합니다. 씬·DB·Buffer를 참조하지 않습니다.</summary>
    internal sealed class StageSelectionInputController : InputController
    {
        private readonly IStageSelectionInputReceiver _receiver;
        private float _pointerX;
        private float _pointerY;
        private bool _isPressed;
        private uint _scrollUpdate;
        private float _scrollValue;

        public override string ActionMap => StageSelectionInputNames.Map;

        internal StageSelectionInputController(IStageSelectionInputReceiver receiver)
        {
            _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
        }

        protected override void Configure(InputBindings input)
        {
            input.Raw(StageSelectionInputNames.PointerPosition, InputValueKind.Vector2, OnPointer);
            input.Raw(StageSelectionInputNames.Select, InputValueKind.Button, OnSelect);
            input.Press(StageSelectionInputNames.Confirm, _receiver.ConfirmRequested);
            input.Raw(StageSelectionInputNames.CameraScroll, InputValueKind.Vector2, OnCameraScroll);
            input.Press(StageSelectionInputNames.Cancel, _receiver.CancelRequested);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static DevelopmentShortcut CreateRunGoldShortcut(StageSelectionReceiverSlot slot) =>
            new(StageSelectionInputNames.CommonMap, "DevelopmentGrantRunGold", settings => settings.DevelopmentGrantRunGoldKey,
                slot.DevelopmentGrantRunGoldRequested);

        internal static DevelopmentShortcut CreateNextChapterShortcut(StageSelectionReceiverSlot slot) =>
            new(StageSelectionInputNames.Map, "DevelopmentNextChapter", settings => settings.DevelopmentNextChapterKey,
                slot.DevelopmentNextChapterRequested);

        // 챕터 보스 바로 진입(개발 보스 진입 설계 DB2). 다음 챕터 이동과 같은 맵이라 StageSelect에서만 받습니다.
        internal static DevelopmentShortcut CreateChapter1BossShortcut(StageSelectionReceiverSlot slot) =>
            new(StageSelectionInputNames.Map, "DevelopmentChapter1Boss", settings => settings.DevelopmentChapter1BossKey,
                () => slot.DevelopmentBossEntryRequested(1));

        internal static DevelopmentShortcut CreateChapter2BossShortcut(StageSelectionReceiverSlot slot) =>
            new(StageSelectionInputNames.Map, "DevelopmentChapter2Boss", settings => settings.DevelopmentChapter2BossKey,
                () => slot.DevelopmentBossEntryRequested(2));
#endif

        private void OnCameraScroll(InputSnapshot snapshot)
        {
            if (snapshot.Phase != InputPhase.Performed)
            {
                _scrollValue = 0f;
                return;
            }
            float value = snapshot.Value.Y;
            if (!float.IsFinite(value)) return;
            // Mouse.scroll은 한 입력 갱신 안에서 누적됩니다. 늘어난 양만 보내 빠른 연속 입력을 중복 계산하지 않습니다.
            uint update = InputState.updateCount;
            if (_scrollUpdate != update)
            {
                _scrollUpdate = update;
                _scrollValue = 0f;
            }
            float delta = value - _scrollValue;
            _scrollValue = value;
            if (delta != 0f) _receiver.ScrollRequested(delta, _pointerX, _pointerY);
        }

        private void OnPointer(InputSnapshot snapshot)
        {
            // 입력 취소의 기본 좌표로 마지막 포인터 위치를 덮어쓰지 않습니다.
            if (snapshot.Phase != InputPhase.Performed)
                return;

            _pointerX = snapshot.Value.X;
            _pointerY = snapshot.Value.Y;
            _receiver.PointerMoved(_pointerX, _pointerY);
        }

        private void OnSelect(InputSnapshot snapshot)
        {
            // Select는 ReleaseOnly입니다. 정상 뗌은 Performed, 강제 종료는 Canceled입니다.
            if (snapshot.Phase == InputPhase.Canceled)
            {
                if (!_isPressed)
                    return;

                _isPressed = false;
                _receiver.SelectCanceled();
                return;
            }

            bool isPressed = snapshot.Value.ButtonValue;
            if (isPressed == _isPressed)
                return;

            // 재진입 콜백에서도 한 번만 전달되도록 상태를 먼저 변경합니다.
            _isPressed = isPressed;
            if (isPressed)
                _receiver.SelectPressed(_pointerX, _pointerY);
            else if (snapshot.Phase == InputPhase.Performed)
                _receiver.SelectReleased(_pointerX, _pointerY);
            else
                _receiver.SelectCanceled();
        }
    }
}
