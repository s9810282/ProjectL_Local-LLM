using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>소유 화면이 넘긴 보유 ID 또는 구매 미리보기를 상세창에 전달합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class OwnedUnitInfoButton : UIWidgetBase, IUIInputReceiver
    {
        [SerializeField] private UnityEngine.UI.Button button;
        private NonCombatUnitInfoUI _detail;
        private UIInputBinding _input;
        internal CharacterInstanceId OwnedId { get; private set; }
        internal UnitInfoPreview Preview { get; private set; }
        private bool HasTarget => !OwnedId.IsEmpty || Preview.Stats != null;
        internal bool CanInspect => _detail != null && isActiveAndEnabled && HasTarget && button.IsInteractable();

        internal void Validate()
        {
            if (button == null || button.gameObject != gameObject || button.targetGraphic == null || !button.targetGraphic.raycastTarget)
                throw new InvalidOperationException($"[OwnedUnitInfoButton] '{name}': 같은 객체의 Button과 Raycast Target Graphic이 필요합니다.");
        }

        internal void Bind(NonCombatUnitInfoUI detail)
        {
            if (detail == null) throw new ArgumentNullException(nameof(detail));
            Validate();
            if (_detail == detail) return;
            if (_detail != null) _detail.Forget(this);
            _input?.OnHoverExit();
            _detail = detail;
            if (_input == null) _input = UIInputBinding.Attach(button, this, 0);
        }

        internal void Render(CharacterInstanceId ownedId, bool canInspect) =>
            RenderTarget(ownedId, default, canInspect);

        internal void RenderPreview(UnitInfoPreview preview, bool canInspect)
        {
            if (preview.Stats != null && _detail == null)
                throw new InvalidOperationException($"[UIId.Shop] '{name}'의 Info 버튼에 비전투 유닛 상세창을 바인딩해야 합니다.");
            RenderTarget(default, preview, canInspect);
        }

        private void RenderTarget(CharacterInstanceId ownedId, UnitInfoPreview preview, bool canInspect)
        {
            // 공용 카드 프리팹을 쓰는 다른 화면에서는 Info 위젯을 바인딩하지 않습니다.
            if (_detail == null) return;
            if (OwnedId != ownedId || Preview.Stats != preview.Stats) _detail.Forget(this);
            OwnedId = ownedId;
            Preview = preview;
            SetCanInspect(canInspect);
            if (HasTarget) Open();
            else Hide();
        }

        internal void SetCanInspect(bool canInspect)
        {
            if (_detail == null) return;
            button.interactable = canInspect && HasTarget;
            if (button.interactable) return;
            _input?.OnHoverExit();
            _detail.Forget(this);
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (CanInspect) _detail.Show(this);
        }
        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }
        protected override void OnUIHidden()
        {
            if (_detail != null) _detail.Forget(this);
        }
    }
}
