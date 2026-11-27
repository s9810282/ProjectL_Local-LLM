using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>아이템 그림의 포인터 입력을 기존 Global 호버 텍스트박스에 연결합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class ItemEffectHoverBinding : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        [SerializeField] private Graphic hoverTarget;

        private IUITextPresentation _text;
        private string _title = string.Empty;
        private string _effect = string.Empty;
        private bool _canHover;
        private bool _shown;
        private uint _shownVersion;

        internal static ItemEffectHoverBinding Attach(Button button, IUITextPresentation text)
        {
            if (button == null) throw new ArgumentNullException(nameof(button));
            var binding = button.GetComponent<ItemEffectHoverBinding>();
            if (binding == null) binding = button.gameObject.AddComponent<ItemEffectHoverBinding>();
            binding.hoverTarget = button.targetGraphic;
            binding.Validate(button.transform);
            binding.Bind(text);
            return binding;
        }

        internal void Validate(Transform owner)
        {
            if (hoverTarget == null || !transform.IsChildOf(owner) ||
                !hoverTarget.transform.IsChildOf(transform) || !hoverTarget.raycastTarget)
                throw new InvalidOperationException($"[ItemEffectHoverBinding] '{owner.name}': 아이템 그림 영역의 Raycast Target 참조가 필요합니다.");
        }

        internal void Bind(IUITextPresentation text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            ClearHover();
            _text = text;
        }

        internal void SetContent(string title, string effect)
        {
            ClearHover();
            _title = title ?? string.Empty;
            _effect = effect ?? string.Empty;
        }

        internal void SetCanHover(bool canHover)
        {
            _canHover = canHover;
            if (!canHover) ClearHover();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || !_canHover || string.IsNullOrWhiteSpace(_effect)) return;
            if (_text == null)
                throw new InvalidOperationException($"[ItemEffectHoverBinding] '{name}': Global.UITextPresentation 연결이 필요합니다.");
            // 필드·맵 등 직전 사용처의 표시 캐시를 무효화한 뒤 소유합니다.
            _text.UnHover();
            _text.ShowHover(_title, _effect);
            _shown = true;
            _shownVersion = _text.HoverHideVersion;
            _text.MoveHover(eventData.position);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (_shown && _text.HoverHideVersion == _shownVersion)
                _text.MoveHover(eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData) => ClearHover();
        private void OnDisable() => ClearHover();
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ClearHover();
        }

        internal void ClearHover()
        {
            if (!_shown) return;
            _shown = false;
            // 다른 입력이 이미 패널을 닫았다면 이후 사용처의 표시를 닫지 않습니다.
            if (_text.HoverHideVersion == _shownVersion) _text.UnHover();
        }
    }
}
