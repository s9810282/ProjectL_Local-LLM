#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityInput = UnityEngine.InputSystem.InputSystem;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.UnityBridge
{
    /// <summary>한 Layer에서 같은 물리 키를 쓰는 개발 입력의 전달만 차단합니다.</summary>
    internal sealed class DevelopmentShortcutConflicts : IDisposable
    {
        private readonly InputActionAsset _actions;
        private readonly IReadOnlyList<InputLayer> _layers;
        private readonly IReadOnlyList<InputAction> _shortcuts;
        private readonly HashSet<(InputLayer Layer, InputAction Shortcut)> _blocked = new();
        private readonly HashSet<(InputAction Shortcut, InputAction Other)> _reported = new();

        internal DevelopmentShortcutConflicts(InputActionAsset actions, IReadOnlyList<InputLayer> layers,
            IReadOnlyList<InputAction> shortcuts)
        {
            _actions = actions;
            _layers = layers;
            _shortcuts = shortcuts;
            Rebuild();
            UnityInput.onActionChange += OnActionChange;
        }

        internal bool IsBlocked(InputLayer layer, InputAction action) => _blocked.Contains((layer, action));

        public void Dispose() => UnityInput.onActionChange -= OnActionChange;

        private void OnActionChange(object source, InputActionChange change)
        {
            // 키 설정의 저장값 적용·재지정·복원은 모두 복제 에셋의 바인딩 재해석을 거칩니다.
            if (change == InputActionChange.BoundControlsChanged && ReferenceEquals(source, _actions))
                Rebuild();
        }

        private void Rebuild()
        {
            _blocked.Clear();
            foreach (InputAction shortcut in _shortcuts)
            {
                foreach (InputLayer layer in _layers)
                {
                    if (!layer.Allows(shortcut.actionMap.name)) continue;

                    foreach (string mapName in layer.ActionMaps)
                    {
                        foreach (InputAction other in _actions.FindActionMap(mapName, true).actions)
                        {
                            if (ReferenceEquals(shortcut, other) || !TryFindSharedKey(shortcut, other, out Key key))
                                continue;

                            _blocked.Add((layer, shortcut));
                            if (!_reported.Contains((other, shortcut)) && _reported.Add((shortcut, other)))
                            {
                                Debug.LogWarning($"[DevelopmentShortcuts] {shortcut.actionMap.name}.{shortcut.name} " +
                                    $"({key}) 충돌: {other.actionMap.name}.{other.name}");
                            }
                        }
                    }
                }
            }
        }

        private static bool TryFindSharedKey(InputAction shortcut, InputAction other, out Key key)
        {
            // 해석된 컨트롤에는 override와 composite의 개별 키가 반영됩니다.
            foreach (InputControl control in shortcut.controls)
            {
                if (control is not KeyControl keyboardKey) continue;

                var keyState = keyboardKey.stateBlock;
                uint keyBit = keyState.byteOffset * 8 + keyState.bitOffset;
                foreach (InputControl otherControl in other.controls)
                {
                    if (!ReferenceEquals(otherControl.device, keyboardKey.device)) continue;

                    // Alt처럼 두 키를 함께 읽는 합성 컨트롤도 같은 물리 비트를 읽으면 충돌입니다.
                    var otherState = otherControl.stateBlock;
                    uint otherBit = otherState.byteOffset * 8 + otherState.bitOffset;
                    if (keyBit >= otherBit && keyBit - otherBit < otherState.sizeInBits)
                    {
                        key = keyboardKey.keyCode;
                        return true;
                    }
                }
            }

            key = Key.None;
            return false;
        }
    }
}
#endif
