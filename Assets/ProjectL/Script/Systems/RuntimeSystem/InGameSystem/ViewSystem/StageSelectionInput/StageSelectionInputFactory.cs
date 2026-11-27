using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Configuration;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageSelectionInput
{
    /// <summary>맵 선택 입력과 맵 공통 모달 Layer를 조립합니다.</summary>
    internal static class StageSelectionInputFactory
    {
        internal static StageSelectionInputComposition Create(
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            bool includeDevelopmentTools = false
#endif
            )
        {
            var slot = new StageSelectionReceiverSlot();
            var controller = new StageSelectionInputController(slot);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            IInputController[] controllers = includeDevelopmentTools
                ? new IInputController[]
                {
                    controller, StageSelectionInputController.CreateRunGoldShortcut(slot),
                    StageSelectionInputController.CreateNextChapterShortcut(slot),
                    StageSelectionInputController.CreateChapter1BossShortcut(slot),
                    StageSelectionInputController.CreateChapter2BossShortcut(slot)
                }
                : new IInputController[] { controller };
#else
            IInputController[] controllers = { controller };
#endif
            var registration = new InputRegistrationSet(
                controllers,
                new[]
                {
                    StageSelectionInputLayers.Selection, StageSelectionInputLayers.Popup,
                    StageSelectionInputLayers.PopupMinimized
                });
            return new StageSelectionInputComposition(slot, registration);
        }
    }

    internal sealed class StageSelectionInputComposition
    {
        internal IStageSelectionReceiverSlot Slot { get; }
        internal InputRegistrationSet Registration { get; }

        internal StageSelectionInputComposition(IStageSelectionReceiverSlot slot, InputRegistrationSet registration)
        {
            Slot = slot ?? throw new ArgumentNullException(nameof(slot));
            Registration = registration ?? throw new ArgumentNullException(nameof(registration));
        }
    }
}
