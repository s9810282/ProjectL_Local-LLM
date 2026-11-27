#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.InputSettings.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityInput = UnityEngine.InputSystem.InputSystem;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Configuration
{
    /// <summary>개발 입력의 런타임 액션과 Press 경로가 같은 맵·이름을 사용하도록 묶습니다.</summary>
    internal sealed class DevelopmentShortcut : InputController
    {
        private readonly string _actionName;
        private readonly Func<InputSettingsData, Key> _readKey;
        private readonly Action _onPress;

        public override string ActionMap { get; }

        internal DevelopmentShortcut(string actionMap, string actionName, Func<InputSettingsData, Key> readKey, Action onPress)
        {
            ActionMap = actionMap;
            _actionName = actionName;
            _readKey = readKey ?? throw new ArgumentNullException(nameof(readKey));
            _onPress = onPress ?? throw new ArgumentNullException(nameof(onPress));
        }

        internal InputAction AddAction(InputActionAsset actions, InputSettingsData settings)
        {
            Key key = _readKey(settings);
            if (key == Key.None) return null;
            if (!Enum.IsDefined(typeof(Key), key))
                throw new InvalidOperationException($"[DevelopmentShortcuts] {ActionMap}.{_actionName}: {key}");

            string binding = ResolveKeyBinding(key);
            if (binding == null)
            {
                Debug.LogWarning($"[DevelopmentShortcuts] {ActionMap}.{_actionName}: {key} 키의 물리 바인딩이 없습니다.");
                return null;
            }

            InputAction action = actions.FindActionMap(ActionMap, true).AddAction(
                _actionName, InputActionType.Button, binding: binding,
                expectedControlLayout: "Button");
            // 씬이나 모달을 지나 다시 활성화할 때 이미 누르는 키를 새 입력으로 처리하지 않습니다.
            action.wantsInitialStateCheck = false;
            return action;
        }

        private static string ResolveKeyBinding(Key key)
        {
            // Keyboard 레이아웃의 키 식별자와 실제 컨트롤 이름을 사용합니다. 물리 장치가 없어도 조회됩니다.
            foreach (var control in UnityInput.LoadLayout("Keyboard").controls)
                if (control.layout.ToString() == "Key" && control.bit == (uint)key)
                    return $"<Keyboard>/{control.name}";

            return null;
        }

        protected override void Configure(InputBindings input) => input.Press(_actionName, _onPress);
    }
}
#endif
