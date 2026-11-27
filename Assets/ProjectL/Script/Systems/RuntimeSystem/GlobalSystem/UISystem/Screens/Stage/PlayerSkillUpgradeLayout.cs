using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>현재 스킬과 두 갈래를 비교하고, 하단의 확정 버튼에서만 선택을 제출합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSkillUpgradeLayout : StageOfferLayoutBase, IUIInputReceiver, IMoveHandler, ISubmitHandler
    {
        private const int ConfirmSlot = 2;

        [SerializeField] private ScrollPanelPresentation scrollPresentation;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text currentName;
        [SerializeField] private TMP_Text currentDescription;
        [SerializeField] private TMP_Text currentTag;
        [SerializeField] private Image currentIcon;
        [SerializeField] private BranchView[] branches = new BranchView[2];
        [Tooltip("선택한 카드 테두리의 색입니다. 테두리 그림의 원래 색을 쓰려면 흰색으로 설정합니다.")]
        [SerializeField] private Color selectedBorder = new Color32(47, 96, 85, 255);
        [SerializeField] private Button confirmSelection;
        [SerializeField] private TMP_Text confirmLabel;
        [SerializeField] private TMP_Text footerText;

        private IStageOfferInput _input;
        private bool _prepared;
        private bool _interactable;
        private bool _submitted;
        private int _selected = -1;
        private int _count;

        internal override ScrollPanelPresentation ScrollPresentation => scrollPresentation;

        [Serializable]
        private sealed class BranchView
        {
            [SerializeField] private Button button;
            [SerializeField] private TMP_Text title;
            [SerializeField] private TMP_Text category;
            [SerializeField] private TMP_Text description;
            [SerializeField] private TMP_Text tradeoff;
            [SerializeField] private Image icon;
            [SerializeField] private Image outline;
            [SerializeField] private GameObject selectionMark;

            private Color _normalBorder;
            internal Button Button => button;
            internal bool Available { get; private set; }
            internal string Name => title.text;

            internal void Validate(string owner, int number)
            {
                if (button == null || title == null || category == null || description == null || tradeoff == null ||
                    icon == null || outline == null || selectionMark == null)
                    throw new InvalidOperationException($"[PlayerSkillUpgradeLayout] '{owner}'의 강화 후보 {number}에 버튼·글·그림·선택 표시 참조가 필요합니다.");
            }

            internal void Prepare(IUIInputReceiver receiver, int slot)
            {
                _normalBorder = outline.color;
                UIInputBinding.Attach(button, receiver, slot, hasHover: true);
            }

            internal void Render(StageOfferCardContent card)
            {
                title.text = card.Title;
                category.text = card.KindText;
                description.text = card.SecondaryText;
                tradeoff.text = card.PrimaryText;
                SetIcon(icon, card.Icon);
                Available = card.IsButtonEnabled;
            }

            internal void Mark(bool selected, Color selectedColor)
            {
                outline.color = selected ? selectedColor : _normalBorder;
                selectionMark.SetActive(selected);
            }
        }

        internal override void Validate()
        {
            if (scrollPresentation == null || titleText == null || subtitleText == null || currentName == null ||
                currentDescription == null || currentTag == null || currentIcon == null ||
                confirmSelection == null || confirmLabel == null || footerText == null)
                throw new InvalidOperationException($"[PlayerSkillUpgradeLayout] '{name}'에 두루마리·제목·현재 스킬·확정 버튼·하단 안내 참조가 필요합니다.");
            if (branches == null || branches.Length != ConfirmSlot || branches[0] == null || branches[1] == null)
                throw new InvalidOperationException($"[PlayerSkillUpgradeLayout] '{name}'에 강화 후보 두 개가 필요합니다.");
            for (int i = 0; i < branches.Length; i++) branches[i].Validate(name, i + 1);
            if (branches[0].Button == branches[1].Button || branches[0].Button == confirmSelection || branches[1].Button == confirmSelection)
                throw new InvalidOperationException($"[PlayerSkillUpgradeLayout] '{name}'의 강화 후보와 확정 버튼은 각각 다른 버튼이어야 합니다.");
        }

        internal override void Prepare(UIBase owner)
        {
            if (_prepared) return;
            Validate();
            for (int i = 0; i < branches.Length; i++) branches[i].Prepare(this, i);
            UIInputBinding.Attach(confirmSelection, this, ConfirmSlot, hasHover: true);
            _prepared = true;
            SetVisible(false);
        }

        internal override void SetVisible(bool visible)
        {
            bool wasVisible = gameObject.activeSelf;
            if (!visible)
            {
                _count = 0;
                _interactable = false;
                _submitted = false;
                _selected = -1;
                if (_prepared) RefreshChoice();
                scrollPresentation.ResetHidden();
            }
            gameObject.SetActive(visible);
            if (visible && !wasVisible)
            {
                scrollPresentation.PlayOpen();
                // 처음에는 팝업이 탐색 입력을 받는다. 카드는 사용자가 조작한 뒤에만 강조한다.
                var events = EventSystem.current;
                if (events != null) events.SetSelectedGameObject(gameObject);
            }
        }

        internal override void BindInput(IStageOfferInput input)
        {
            if (ReferenceEquals(_input, input)) return;
            _input = input;
            _selected = -1;
            if (_prepared) RefreshChoice();
        }

        internal override void Render(StageOfferPopupModel model)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            var skill = model as PlayerSkillUpgradePopupModel;
            if (model.Cards.Count != 0 && (model.Cards.Count != branches.Length || skill == null))
                throw new InvalidOperationException("[PlayerSkillUpgradeLayout] 현재 스킬과 강화 후보 두 개가 필요합니다.");

            titleText.text = model.EventName;
            subtitleText.text = model.EventDescription;
            currentName.text = skill?.SkillName ?? string.Empty;
            currentDescription.text = skill?.SkillDescription ?? string.Empty;
            currentTag.text = skill?.SkillTag ?? string.Empty;
            SetIcon(currentIcon, skill?.SkillIcon);
            footerText.text = "강화 효과는 이번 여정에만 적용됩니다.";
            _count = model.Cards.Count;
            _selected = -1;
            _submitted = false;
            for (int i = 0; i < branches.Length; i++)
            {
                branches[i].Button.gameObject.SetActive(i < _count);
                if (i < _count) branches[i].Render(model.Cards[i]);
            }
            RefreshChoice();
        }

        internal override void SetInteractable(bool interactable)
        {
            _interactable = interactable;
            if (_prepared) UpdateButtons();
        }

        internal override void FocusFirstCard()
        {
            var events = EventSystem.current;
            if (events == null) return;
            for (int i = 0; i < _count; i++)
            {
                if (!branches[i].Button.IsInteractable()) continue;
                events.SetSelectedGameObject(branches[i].Button.gameObject);
                return;
            }
        }

        void IMoveHandler.OnMove(AxisEventData eventData) => FocusFirstCard();
        void ISubmitHandler.OnSubmit(BaseEventData eventData) => FocusFirstCard();

        void IUIInputReceiver.Click(int slot)
        {
            if (!_interactable || _submitted || _input == null || !isActiveAndEnabled) return;
            if (slot == ConfirmSlot)
            {
                if (_selected < 0 || !confirmSelection.IsInteractable()) return;
                var receiver = _input;
                int confirmed = _selected;
                _submitted = true;
                UpdateButtons();
                // 버튼 비활성화 중 화면이 닫히거나 다시 그려졌으면 이전 선택을 제출하지 않습니다.
                if (_submitted && _selected == confirmed && ReferenceEquals(receiver, _input) && isActiveAndEnabled)
                    receiver.SelectCard(confirmed);
                return;
            }
            if (slot < 0 || slot >= _count || !branches[slot].Button.IsInteractable()) return;
            _selected = slot;
            RefreshChoice();
        }

        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        private void RefreshChoice()
        {
            for (int i = 0; i < branches.Length; i++) branches[i].Mark(i == _selected, selectedBorder);
            string branchName = _selected < 0 ? null : branches[_selected].Name;
            confirmLabel.text = string.IsNullOrEmpty(branchName) ? "강화 확정" : $"{branchName} 강화";
            var down = _selected < 0 ? null : confirmSelection;
            SetNavigation(branches[0].Button, null, branches[1].Button, null, down);
            SetNavigation(branches[1].Button, branches[0].Button, null, null, down);
            SetNavigation(confirmSelection, null, null, branches[_selected < 0 ? 0 : _selected].Button, null);
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool enabled = _interactable && _input != null && !_submitted;
            for (int i = 0; i < branches.Length; i++)
                branches[i].Button.interactable = enabled && i < _count && branches[i].Available;
            confirmSelection.interactable = enabled && _selected >= 0 && _selected < _count;
        }

        private static void SetIcon(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.preserveAspect = true;
            image.enabled = sprite != null;
        }

        private static void SetNavigation(Button button, Button left, Button right, Button up, Button down)
        {
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = left,
                selectOnRight = right,
                selectOnUp = up,
                selectOnDown = down
            };
        }

    }
}
