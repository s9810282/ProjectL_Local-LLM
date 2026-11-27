using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby.Deck
{
    /// <summary>
    /// 카드를 누르면 그 후보를 바로 다음 Run의 메인으로 고릅니다(2026-11-27 선택 버튼을 걷음).
    /// 고른 값은 <see cref="ILobbyMainSelectionWriter"/>가 보관하고, 테두리와 고유 특성·스킬 설명은 늘 고른 후보를 보입니다.
    /// </summary>
    internal sealed class LobbyDeckPresenter : IUIInputReceiver
    {
        private readonly ILobbyDeckDisplay _view;
        private readonly ILobbyMainSelectionWriter _selection;
        // 후보 카드 목록 모델입니다. 연결마다 한 번 만들어 팝업을 열 때마다 다시 만들지 않습니다.
        private readonly LobbyDeckDisplayModel _candidates;
        private readonly Action _requestClose;
        private LobbyDeckDisplayModel _model;
        private int _version;
        private bool _inputEnabled;

        /// <param name="cards">후보 카드입니다. 선택 후보와 같은 순서·같은 키여야 합니다.</param>
        internal LobbyDeckPresenter(ILobbyDeckDisplay view, ILobbyMainSelectionWriter selection,
            IReadOnlyList<LobbyDeckCardContent> cards, Action requestClose)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _selection = selection ?? throw new ArgumentNullException(nameof(selection));
            if (cards == null) throw new ArgumentNullException(nameof(cards));
            _requestClose = requestClose ?? throw new ArgumentNullException(nameof(requestClose));
            IReadOnlyList<EntityKey> candidates = selection.Candidates;
            if (cards.Count != candidates.Count)
                throw new InvalidOperationException(
                    $"[Lobby] 메인 후보 카드 수({cards.Count})가 후보 수({candidates.Count})와 다릅니다.");
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == null || cards[i].Key != candidates[i])
                    throw new InvalidOperationException($"[Lobby] 메인 후보 카드 {i}번이 후보 {candidates[i]}와 다릅니다.");
            }
            _candidates = new LobbyDeckDisplayModel(cards);
        }

        private bool CanInput => _inputEnabled && _model != null && _view.IsShown;

        /// <summary>팝업을 열 때 현재 후보 카드를 보입니다.</summary>
        internal void ShowCandidates()
        {
            int version = _version + 1;
            SetModel(_candidates);
            // 목록을 바꾸는 동안 다른 호출이 들어왔으면 그 호출의 상태를 덮지 않습니다.
            if (version != _version)
                return;
            _view.SetConfirmedMain(_selection.Selected);
            RefreshSelection();
        }

        private void SetModel(LobbyDeckDisplayModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));
            int version = ++_version;
            bool restoreInput = CanInput;
            _inputEnabled = false;
            _model = model;
            _view.SetModel(model);
            if (version == _version && _view.IsShown)
                _inputEnabled = restoreInput;
        }

        internal void SetInputEnabled(bool enabled)
        {
            ++_version;
            _inputEnabled = enabled && _view.IsShown;
            RefreshSelection();
        }

        internal void Clear()
        {
            ++_version;
            _inputEnabled = false;
            _model = null;
            RefreshSelection();
        }

        public void Click(int slot)
        {
            if (!CanInput)
                return;
            if (slot == ILobbyDeckDisplay.CloseSlot)
            {
                SetInputEnabled(false);
                _requestClose();
                return;
            }
            if (IsCardSlot(slot))
                SelectCard(slot);
        }

        public void HoverEnter(int slot) { }

        public void HoverExit(int slot) { }

        private bool IsCardSlot(int slot) => _model != null && slot >= 0 && slot < _model.Cards.Count;

        /// <summary>
        /// 누른 카드를 다음 Run 메인으로 고릅니다. 이미 고른 카드이거나 출발이 선택을 붙잡고 있으면 아무것도 하지 않습니다
        /// (붙잡은 동안은 팝업이 입력을 받지 않으므로 방어용입니다).
        /// </summary>
        private void SelectCard(int slot)
        {
            EntityKey key = _model.Cards[slot].Key;
            if (key == _selection.Selected || _selection.IsLocked)
                return;
            _selection.Select(key);
            _view.SetConfirmedMain(_selection.Selected);
            RefreshSelection();
        }

        private void RefreshSelection() => _view.SetPreview(PreviewCard());

        /// <summary>설명 칸에 보일 카드입니다. 입력을 받는 동안 고른 메인의 카드이고, 아니면 비웁니다.</summary>
        private LobbyDeckCardContent PreviewCard()
        {
            if (!CanInput)
                return null;

            EntityKey selected = _selection.Selected;
            foreach (var card in _model.Cards)
                if (card.Key == selected)
                    return card;
            return null;
        }
    }
}
