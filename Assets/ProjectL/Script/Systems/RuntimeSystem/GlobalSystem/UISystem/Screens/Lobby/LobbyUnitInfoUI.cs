using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby
{
    /// <summary>메인 교체 화면에 표시된 후보 목록을 확정 없이 열람합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class LobbyUnitInfoUI : UnitInfoPopupUI
    {
        [SerializeField] private CanvasGroup selectionPanel;
        private LobbyDeckDisplayModel _model;
        private int _slot;
        private bool _restoreInteractable;

        public override UIId ID => UIId.LobbyUnitInfo;
        public override UIId ParentID => UIId.LobbyDeck;
        protected override bool HasTarget => _model != null;

        internal void Show(LobbyDeckDisplayModel model, int slot)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (slot < 0 || slot >= model.Cards.Count) throw new ArgumentOutOfRangeException(nameof(slot));
            if (selectionPanel == null || transform.IsChildOf(selectionPanel.transform))
                throw new InvalidOperationException($"[LobbyUnitInfoUI] '{name}': selectionPanel에 상세창 밖의 메인 교체 Panel CanvasGroup을 연결하세요.");

            ShowCard(model, slot);
            _model = model;
            UISystemService.OpenChildUI(ParentID, ID);
        }

        private void ShowCard(LobbyDeckDisplayModel model, int slot)
        {
            var card = model.Cards[slot];
            if (card.Preview == null || card.InfoContent == null)
                throw new InvalidOperationException($"[LobbyUnitInfoUI] 메인 후보 {card.Key}의 시작 정보가 없습니다.");
            Render(card.InfoContent, card.Preview, showNavigation: model.Cards.Count > 1);
            _slot = slot;
        }

        protected override void MoveSelection(int direction)
        {
            int count = _model.Cards.Count;
            ShowCard(_model, (_slot + direction + count) % count);
        }

        public override void Open()
        {
            if (!IsShowing)
            {
                _restoreInteractable = selectionPanel != null && selectionPanel.interactable;
            }
            base.Open();
            selectionPanel.interactable = false;
        }

        protected override void OnUIHidden()
        {
            if (_model != null && selectionPanel != null)
                selectionPanel.interactable = _restoreInteractable;
            _model = null;
            base.OnUIHidden();
        }
    }
}
