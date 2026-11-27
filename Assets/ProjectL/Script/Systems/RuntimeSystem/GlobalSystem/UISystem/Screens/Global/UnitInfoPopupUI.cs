using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.ServiceKeys.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>공용 유닛 정보창의 표시, 닫기 입력과 포커스 복귀를 관리합니다.</summary>
    public abstract class UnitInfoPopupUI : UIBase, IUIInputReceiver, IUnitInfoCloseReceiver
    {
        [SerializeField] private UnitInfoPanelView panelView;
        private IInputLayerOverrideService _layers;
        private IUnitInfoCloseRequests _closeRequests;
        private IDisposable _layerLease;
        private GameObject _previousSelection;
        private bool _prepared;

        protected UnitInfoPopupUI() => Policy = UIOpenPolicy.Parallel;
        protected abstract bool HasTarget { get; }
        internal bool IsShowing => _layerLease != null;

        internal void ValidateComposition()
        {
            DeckSlotInfoReferences.RequireChild(panelView, transform, nameof(panelView));
            panelView.ValidateReferences();
        }

        public override void GetUIData(IServiceModule query)
        {
            base.GetUIData(query);
            DeckSlotInfoReferences.RequireChild(panelView, transform, nameof(panelView));
            panelView.BindVisuals(query);
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            base.BindUIService(resolver);
            var global = resolver.GetService(SystemGroupsService.Global);
            _layers = global.InputServiceCommand.InputLayerOverrides;
            _closeRequests = global.UnitInfoCloseRequests;
        }

        private protected void Render(UnitInfoContent content, OwnedCharacterStatsSnapshot stats, bool showNavigation)
        {
            if (!_prepared)
            {
                DeckSlotInfoReferences.RequireChild(panelView, transform, nameof(panelView));
                panelView.Bind(this, this, showNavigation);
                _prepared = true;
            }
            else panelView.SetNavigationVisible(showNavigation);
            panelView.Render(content, stats.Experience, stats.AttackPattern, stats.TraitRanks);
        }

        public override void Open()
        {
            if (!HasTarget || !_prepared || _layers == null || _closeRequests == null)
                throw new InvalidOperationException($"[UnitInfoPopupUI] UIId.{ID}, '{name}': 상세 정보와 닫기 입력 서비스를 연결한 뒤 열어야 합니다.");
            if (!IsShowing)
            {
                _closeRequests.Bind(this);
                try { _layerLease = _layers.OverrideLayer(UnitInfoInputRouter.Layer); }
                catch { OnUIHidden(); throw; }
                _previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            }
            base.Open();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(panelView.CloseButton.gameObject);
        }

        public void CloseUnitInfo()
        {
            if (IsShowing) UISystemService.CloseUI(ID);
        }

        protected override void OnUIHidden()
        {
            _closeRequests?.Unbind(this);
            var lease = _layerLease;
            _layerLease = null;
            lease?.Dispose();
            var events = EventSystem.current;
            if (events != null && _previousSelection != null && _previousSelection.activeInHierarchy)
                events.SetSelectedGameObject(_previousSelection);
            else if (events != null && events.currentSelectedGameObject != null && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
            _previousSelection = null;
        }

        protected void OnDestroy() => OnUIHidden();

        protected virtual void MoveSelection(int direction) { }

        void IUIInputReceiver.Click(int slot)
        {
            if (!IsShowing || !isActiveAndEnabled) return;
            switch (slot)
            {
                case UnitInfoPanelView.CloseSlot: CloseUnitInfo(); break;
                case UnitInfoPanelView.PreviousSlot: MoveSelection(-1); break;
                case UnitInfoPanelView.NextSlot: MoveSelection(1); break;
            }
        }
        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }
    }
}
