using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby
{
    /// <summary>로비의 일반 UI에 전달받은 덱 표현 값만 표시합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class LobbyDeckUI : UIBase, IUIInputReceiver, ILobbyDeckDisplay
    {
        // 버튼 입력 슬롯 번호(닫기)는 화면 계약 ILobbyDeckDisplay가 원본입니다(로비 리팩토링 3차 설계 LR3-4).
        private const int CloseSlot = ILobbyDeckDisplay.CloseSlot;

        [Tooltip("등록 루트와 구분된 자식 패널입니다. 표시만 열고 닫습니다.")]
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform cardsRoot;
        [Tooltip("후보 순서대로 사용할 카드 자리입니다. 프리팹에서 각 자리의 RectTransform을 직접 조절합니다.")]
        [SerializeField] private RectTransform[] cardSlots = Array.Empty<RectTransform>();
        [Tooltip("목록 생성에 사용하는 비활성 자식 원본입니다.")]
        [SerializeField] private LobbyDeckListItemView cardTemplate;
        [Tooltip("로비 선택 카드에서 로즈의 초상화를 공통 위치보다 위로 올릴 거리입니다. 음수면 아래로 내립니다.")]
        [SerializeField] private float rosePortraitYOffset;
        [SerializeField] private LobbyUnitInfoUI unitInfo;
        [SerializeField] private Button closeButton;
        [SerializeField] private AbilityView uniqueTrait = new();
        [SerializeField] private AbilityView activeSkill = new();

        private readonly List<LobbyDeckListItemView> _items = new();
        private IUIInputReceiver _receiver;
        private UIInputBinding _closeBinding;
        private LobbyDeckDisplayModel _model;
        private int VisibleCount => _model?.Cards.Count ?? 0;
        private int _version;
        private int _stateVersion;
        private bool _isOpen;
        private bool _acceptInput;
        private bool _hideInProgress;

        public override UIId ID => UIId.LobbyDeck;
        public bool IsOpen => _isOpen;
        public event Action<bool> OpenStateChanged;

        /// <summary>열려 있고 켜져 있는지입니다. 입력 수신 판정과 덱 Presenter가 이 답 하나를 씁니다(로비 리팩토링 2차 설계 N-45).</summary>
        public bool IsShown => this != null && _isOpen && isActiveAndEnabled;

        internal bool HasUnitInfo => unitInfo != null;
        private bool CanReceive => _acceptInput && IsShown && _receiver != null && (!HasUnitInfo || !unitInfo.IsShowing);

        internal void ShowUnitInfo(int slot)
        {
            if (CanReceive && HasUnitInfo && IsInteractiveSlot(slot))
                unitInfo.Show(_model, slot);
        }

        private void Awake()
        {
            EnsureCloseBinding();
            if (cardTemplate != null)
                cardTemplate.gameObject.SetActive(false);
            if (panel != null && panel != gameObject)
                panel.SetActive(false);
            RefreshInputStates();
        }

        /// <summary>부모 Canvas가 꺼지거나 씬이 해제될 때도 패널을 닫고 열림 해제를 알립니다(UIBase 꺼짐 훅).</summary>
        protected override void OnUIHidden() => Hide();

        public override void Open()
        {
            if (_isOpen || _hideInProgress)
                return;
            // 구성 검사는 씬 연결(LobbyCanvasView.ValidateComposition) 때 한 번 합니다(로비 리팩토링 2차 설계 N-22).
            int version = ++_version;
            int stateVersion = ++_stateVersion;
            _isOpen = true;
            panel.SetActive(true);
            if (version != _version || !_isOpen)
                return;
            EnsureCloseBinding();
            if (version != _version || !_isOpen)
                return;
            _acceptInput = _receiver != null;
            RefreshInputStates();
            if (version == _version && _isOpen)
                NotifyOpenStateChanged(true, stateVersion);
        }

        public override void Hide()
        {
            if (_hideInProgress)
                return;
            bool wasOpen = _isOpen;
            _hideInProgress = true;
            try
            {
                // 입력 플래그를 내리기 전에 호버 해제를 수신자에게 한 번 보냅니다(로비 리팩토링 2차 설계 N-82).
                // 수신자 콜백이 예외를 던지거나 다시 들어와도 닫힘·입력 차단은 반드시 남깁니다.
                try
                {
                    ClearControlInput(_version);
                }
                finally
                {
                    _isOpen = false;
                    _acceptInput = false;
                    ++_version;
                }
                int stateVersion = wasOpen ? ++_stateVersion : _stateVersion;
                if (panel != null && panel != gameObject)
                    panel.SetActive(false);
                if (wasOpen)
                    NotifyOpenStateChanged(false, stateVersion);
            }
            finally
            {
                _hideInProgress = false;
            }
        }

        /// <summary>창을 열지 않고 받은 목록을 표시합니다. 같은 화면의 목록 항목은 다시 사용합니다.</summary>
        public void SetModel(LobbyDeckDisplayModel model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));
            int version = ++_version;
            // 목록·입력 플래그를 바꾸기 전에 지난 목록의 호버 해제를 한 번 보냅니다(N-82).
            // 콜백이 새 호출로 다시 들어왔으면 그 호출의 상태를 덮지 않고 멈춥니다.
            bool current = false;
            try
            {
                current = ClearControlInput(version);
            }
            finally
            {
                if (version == _version)
                    _acceptInput = false;
            }
            if (!current)
                return;
            _model = model;

            for (int i = 0; i < VisibleCount; i++)
            {
                if (i == _items.Count)
                {
                    LobbyDeckListItemView created = Instantiate(cardTemplate, cardsRoot, false);
                    created.Bind(this, i);
                    _items.Add(created);
                }
                LobbyDeckListItemView item = _items[i];
                PlaceCard((RectTransform)item.transform, i);
                item.Render(model.Cards[i], rosePortraitYOffset);
                item.gameObject.SetActive(true);
                if (version != _version)
                    return;
            }

            for (int i = VisibleCount; i < _items.Count; i++)
            {
                _items[i].SetInputEnabled(false);
                _items[i].gameObject.SetActive(false);
                if (version != _version)
                    return;
            }

            EnsureCloseBinding();
            if (version != _version)
                return;
            _acceptInput = _isOpen && _receiver != null;
            RefreshInputStates();
        }

        private void PlaceCard(RectTransform card, int index)
        {
            bool useAuthoredSlots = VisibleCount <= cardSlots.Length;
            RectTransform parent = useAuthoredSlots ? cardSlots[index] : cardsRoot;
            if (card.parent != parent)
                card.SetParent(parent, false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            if (useAuthoredSlots)
            {
                card.anchoredPosition = Vector2.zero;
                card.localScale = Vector3.one;
                return;
            }

            // 후보 수가 프리팹의 자리 수를 넘을 때만 축소해 카드 영역 안에 배치합니다.
            int rows = (VisibleCount + 1) / 2;
            float columnWidth = cardsRoot.rect.width / 2f;
            float rowHeight = cardsRoot.rect.height / rows;
            float scale = Mathf.Min(1f, Mathf.Min(columnWidth / card.rect.width, rowHeight / card.rect.height) * .95f);
            card.anchoredPosition = new Vector2((index % 2 - .5f) * columnWidth, (rows * .5f - index / 2 - .5f) * rowHeight);
            card.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>버튼은 화면을 직접 호출하고 화면은 유효한 수명에서만 명시적 수신자에게 전달합니다.</summary>
        public void BindInput(IUIInputReceiver receiver)
        {
            int version = ++_version;
            // 수신자를 바꾸기 전에 지금 수신자에게 호버 해제를 한 번 보냅니다(N-82).
            // 콜백이 새 호출로 다시 들어왔으면 그 호출이 둔 수신자를 지우지 않습니다.
            bool current = false;
            try
            {
                current = ClearControlInput(version);
            }
            finally
            {
                if (version == _version)
                {
                    _acceptInput = false;
                    _receiver = null;
                }
            }
            if (!current)
                return;
            _receiver = receiver;
            EnsureCloseBinding();
            if (version != _version)
                return;
            _acceptInput = _isOpen && receiver != null;
            RefreshInputStates();
        }

        public void SetConfirmedMain(EntityKey key)
        {
            for (int i = 0; i < VisibleCount; i++)
                _items[i].SetConfirmedMain(_model.Cards[i].Key == key);
        }

        public void SetPreview(LobbyDeckCardContent card)
        {
            uniqueTrait.Render(card?.UniqueTrait);
            activeSkill.Render(card?.ActiveSkill);
        }

        internal void Validate()
        {
            if (panel == null || cardsRoot == null || cardTemplate == null || closeButton == null)
                throw new InvalidOperationException("[LobbyDeckUI] 패널·목록·원본·닫기 참조가 필요합니다.");
            if (panel == gameObject || !panel.transform.IsChildOf(transform))
                throw new InvalidOperationException("[LobbyDeckUI] 패널은 등록 루트와 구분된 자식이어야 합니다.");
            if (!cardsRoot.IsChildOf(panel.transform) || !cardTemplate.transform.IsChildOf(panel.transform) ||
                !closeButton.transform.IsChildOf(panel.transform))
                throw new InvalidOperationException("[LobbyDeckUI] 표시와 입력 참조는 패널 안에 있어야 합니다.");
            if (uniqueTrait == null || activeSkill == null)
                throw new InvalidOperationException("[LobbyDeckUI] UIId.LobbyDeck: 고유 특성과 스킬 표시가 필요합니다.");
            uniqueTrait.Validate(panel.transform, nameof(uniqueTrait));
            activeSkill.Validate(panel.transform, nameof(activeSkill));
            if (cardTemplate.gameObject.activeSelf || cardTemplate.transform == cardsRoot)
                throw new InvalidOperationException("[LobbyDeckUI] 목록 원본은 비활성 자식이어야 합니다.");
            for (int i = 0; i < cardSlots.Length; i++)
            {
                RectTransform slot = cardSlots[i];
                if (slot == null || slot.parent != cardsRoot || Array.IndexOf(cardSlots, slot, 0, i) >= 0)
                    throw new InvalidOperationException($"[LobbyDeckUI] UIId.{ID}: cardSlots[{i}]는 Cards의 서로 다른 직계 자식이어야 합니다.");
            }
            cardTemplate.Validate();
            if (!HasUnitInfo)
                Debug.LogWarning($"[LobbyDeckUI] '{name}': 후보 정보 버튼을 표시하려면 Unit Info에 자식 LobbyUnitInfoUI를 연결하세요.", this);
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (!CanReceive)
                return;
            if (slot == CloseSlot)
            {
                // 닫기 버튼의 켜짐·상호작용 가능 여부는 UIInputBinding이 보고 부릅니다(N-22).
                _receiver.Click(slot);
            }
            else if (IsInteractiveSlot(slot))
            {
                // 카드 클릭이 곧 메인 선택입니다. 고를 수 있는지는 수신자(Presenter)가 클릭 순간 판정합니다.
                _receiver.Click(slot);
            }
        }

        void IUIInputReceiver.HoverEnter(int slot)
        {
            if (CanReceive && IsInteractiveSlot(slot))
                _receiver.HoverEnter(slot);
        }

        void IUIInputReceiver.HoverExit(int slot)
        {
            if (CanReceive && slot >= 0 && slot < VisibleCount && slot < _items.Count)
                _receiver.HoverExit(slot);
        }

        private bool IsInteractiveSlot(int slot) => slot >= 0 && slot < VisibleCount &&
            slot < _items.Count && _items[slot] != null && _items[slot].CanInteract;

        private void EnsureCloseBinding()
        {
            if (_closeBinding == null && closeButton != null)
                _closeBinding = UIInputBinding.Attach(closeButton, this, CloseSlot);
        }

        /// <summary>
        /// 닫기·목록 입력을 끄며 호버 해제를 보냅니다. 콜백 도중 다른 호출이 들어와 <paramref name="version"/>이
        /// 낡으면 남은 항목을 건드리지 않고 false를 돌려줍니다.
        /// </summary>
        private bool ClearControlInput(int version)
        {
            if (unitInfo != null && unitInfo.IsShowing)
                unitInfo.CloseUnitInfo();
            if (version != _version) return false;
            if (closeButton != null)
                closeButton.interactable = false;
            _closeBinding?.OnHoverExit();
            if (version != _version)
                return false;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] == null)
                    continue;
                _items[i].SetInputEnabled(false);
                if (version != _version)
                    return false;
            }
            return true;
        }

        private void RefreshInputStates()
        {
            bool enabled = _acceptInput && _isOpen && _receiver != null;
            if (closeButton != null)
                closeButton.interactable = enabled;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null)
                    _items[i].SetInputEnabled(enabled && i < VisibleCount);
            }
        }

        private void NotifyOpenStateChanged(bool open, int stateVersion)
        {
            Action<bool> changed = OpenStateChanged;
            if (changed == null)
                return;
            List<Exception> failures = null;
            foreach (Action<bool> observer in changed.GetInvocationList())
            {
                if (stateVersion != _stateVersion || _isOpen != open)
                    break;
                try
                {
                    observer(open);
                }
                catch (Exception error)
                {
                    (failures ??= new()).Add(error);
                }
            }
            if (failures != null)
                throw new AggregateException("로비 덱 UI 상태 알림 중 실패했습니다.", failures);
        }

        [Serializable]
        private sealed class AbilityView
        {
            [SerializeField] private Image icon;
            [SerializeField] private TMP_Text titleText;
            [SerializeField] private TMP_Text descriptionText;

            internal void Validate(Transform panel, string field)
            {
                if (icon == null || titleText == null || descriptionText == null ||
                    !icon.transform.IsChildOf(panel) || !titleText.transform.IsChildOf(panel) ||
                    !descriptionText.transform.IsChildOf(panel))
                    throw new InvalidOperationException(
                        $"[LobbyDeckUI] UIId.LobbyDeck/{field}: 패널 안의 아이콘·이름·설명 참조가 필요합니다.");
            }

            internal void Render(LobbyDeckAbilityContent? content)
            {
                icon.sprite = content?.Icon;
                icon.enabled = icon.sprite != null;
                titleText.text = content.HasValue ? content.Value.Title ?? "없음" : string.Empty;
                descriptionText.text = content?.Description ?? string.Empty;
            }
        }
    }
}
