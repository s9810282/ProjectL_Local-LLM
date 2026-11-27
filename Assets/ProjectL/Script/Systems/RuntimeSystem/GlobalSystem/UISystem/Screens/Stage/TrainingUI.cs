using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using System.Collections.Generic;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel;
using ProjectL.Systems.ServiceKeys.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>두루마리 안의 훈련소 전용 등록 화면입니다. 개폐·표시·입력 전달만 담당합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingUI : UIBase, IStageOfferDisplay, IScrollPopupDisplay, IMinimizableScrollPopup, IUIInputReceiver
    {
        [SerializeField] private GameObject layout;
        [SerializeField] private ScrollPanelPresentation scrollPresentation;
        [Tooltip("종이를 접고 펴는 위젯입니다. 접기 버튼은 두루마리 ContentRoot 아래, 펴기 버튼은 Layout 아래 두루마리 밖에 둡니다.")]
        [SerializeField] private ScrollPopupMinimizeControl minimizeControl;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text promptText;
        [SerializeField] private TMP_Text rosterHeader;
        [SerializeField] private TMP_Text traitHeader;
        [SerializeField] private TMP_Text selectedUnitName;
        [SerializeField] private Image selectedUnitIcon;
        [SerializeField] private TrainingSelectionCard[] unitRows;
        [SerializeField] private TrainingSelectionCard[] traitSlots;
        [SerializeField] private ScrollRect unitScroll;
        [SerializeField] private Scrollbar leftScrollbar;
        [SerializeField] private TMP_Text detailTitle;
        [SerializeField] private TMP_Text currentHeader;
        [SerializeField] private TMP_Text nextHeader;
        [SerializeField] private TMP_Text currentRank;
        [SerializeField] private TMP_Text nextRank;
        [SerializeField] private TMP_Text currentDescription;
        [SerializeField] private TMP_Text nextDescription;
        [SerializeField] private ScrollRect currentDescriptionScroll;
        [SerializeField] private ScrollRect nextDescriptionScroll;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private Button exitButton;
        [SerializeField] private TMP_Text exitLabel;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text upgradeLabel;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private GameObject upgradeCostRoot;
        // 실패 안내는 화면이 갖지 않고 컨트롤러가 Global의 공용 안내창으로 냅니다.
        private IStageOfferInput _input;
        private TrainingScreenModel _model;
        private bool _prepared;
        private bool _canSubmit;

        public override UIId ID => UIId.Training;
        public override UIId ParentID => UIId.StageScreenRoot;
        public bool IsOpen { get; private set; }
        public ScrollPanelPresentation ScrollPresentation => scrollPresentation != null ? scrollPresentation :
            throw new InvalidOperationException("[TrainingUI] UIId.Training의 scrollPresentation 참조가 필요합니다.");
        public ScrollPopupMinimizeControl MinimizeControl => minimizeControl != null ? minimizeControl :
            throw new InvalidOperationException("[TrainingUI] UIId.Training의 minimizeControl(종이 접기·펴기 위젯) 참조가 필요합니다.");
        public event Action<bool> OpenStateChanged;

        internal void BindUnitInfo(NonCombatUnitInfoUI detail)
        {
            foreach (var row in unitRows) row.BindUnitInfo(detail);
        }

        internal void Validate()
        {
            RequireField(layout, nameof(layout));
            if (layout == gameObject || !layout.transform.IsChildOf(transform))
                throw new InvalidOperationException("[TrainingUI] Inspector의 Layout (layout)에 TrainingUI 아래의 표시 오브젝트를 연결하세요.");
            RequireField(titleText, nameof(titleText));
            RequireField(promptText, nameof(promptText));
            RequireField(rosterHeader, nameof(rosterHeader));
            RequireField(traitHeader, nameof(traitHeader));
            RequireField(selectedUnitName, nameof(selectedUnitName));
            RequireField(selectedUnitIcon, nameof(selectedUnitIcon));
            RequireField(detailTitle, nameof(detailTitle));
            RequireField(currentHeader, nameof(currentHeader));
            RequireField(nextHeader, nameof(nextHeader));
            RequireField(currentRank, nameof(currentRank));
            RequireField(nextRank, nameof(nextRank));
            RequireField(currentDescription, nameof(currentDescription));
            RequireField(nextDescription, nameof(nextDescription));
            RequireField(goldText, nameof(goldText));
            RequireField(exitButton, nameof(exitButton));
            RequireField(exitLabel, nameof(exitLabel));
            RequireField(upgradeButton, nameof(upgradeButton));
            RequireField(upgradeLabel, nameof(upgradeLabel));
            RequireField(priceText, nameof(priceText));
            RequireField(upgradeCostRoot, nameof(upgradeCostRoot));
            if (!upgradeCostRoot.transform.IsChildOf(upgradeButton.transform) ||
                !priceText.transform.IsChildOf(upgradeCostRoot.transform))
                throw new InvalidOperationException("[TrainingUI] 강화 비용은 강화 버튼의 upgradeCostRoot 아래에 있어야 합니다.");
            RequireField(scrollPresentation, nameof(scrollPresentation));
            try
            {
                scrollPresentation.ValidateForOpen();
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException(
                    $"[TrainingUI] Scroll Presentation (scrollPresentation)에 연결된 '{scrollPresentation.name}'의 ScrollPanelPresentation을 확인하세요. {error.Message}", error);
            }
            RequireField(minimizeControl, nameof(minimizeControl));
            minimizeControl.Validate(scrollPresentation, transform);
            if (unitRows == null || unitRows.Length != TrainingScreenModel.UnitCapacity ||
                traitSlots == null || traitSlots.Length != TrainingScreenModel.TraitCapacity)
                throw new InvalidOperationException("[TrainingUI] Inspector의 Unit Rows (unitRows)에 유닛 행 7개, Trait Slots (traitSlots)에 특성 슬롯 2개를 연결하세요.");
            if (unitScroll == null || unitScroll.content == null || unitScroll.viewport == null ||
                !unitScroll.vertical || unitScroll.horizontal || leftScrollbar == null || unitScroll.verticalScrollbar != leftScrollbar)
                throw new InvalidOperationException("[TrainingUI] Inspector의 Unit Scroll (unitScroll)에 세로 ScrollRect, Left Scrollbar (leftScrollbar)에 그 ScrollRect의 Vertical Scrollbar를 연결하세요.");
            for (int i = 0; i < unitRows.Length; i++)
            {
                TrainingSelectionCard card = unitRows[i];
                if (card == null || card.transform.parent != unitScroll.content)
                    throw new InvalidOperationException($"[TrainingUI] Inspector의 unitRows[{i}]에 Unit Scroll의 Content 바로 아래 유닛 카드를 연결하세요.");
                card.Validate();
            }
            for (int i = 0; i < traitSlots.Length; i++)
            {
                TrainingSelectionCard card = traitSlots[i];
                if (card == null || !card.transform.IsChildOf(layout.transform))
                    throw new InvalidOperationException($"[TrainingUI] Inspector의 traitSlots[{i}]에 Layout 아래 특성 카드를 연결하세요.");
                card.Validate();
            }
            ValidateDescriptionScroll(currentDescriptionScroll, currentDescription, nameof(currentDescriptionScroll));
            ValidateDescriptionScroll(nextDescriptionScroll, nextDescription, nameof(nextDescriptionScroll));
        }

        private void RequireField(UnityEngine.Object reference, string field)
        {
            if (reference == null)
                throw new InvalidOperationException($"[TrainingUI] '{name}'의 Inspector에서 {field} 필드를 연결하세요.");
        }

        private static void ValidateDescriptionScroll(ScrollRect scroll, TMP_Text text, string field)
        {
            if (scroll == null || scroll.content != text.rectTransform || scroll.viewport == null ||
                text.transform.parent != scroll.viewport || !scroll.vertical || scroll.horizontal)
                throw new InvalidOperationException($"[TrainingUI] Inspector의 {field}에 세로 ScrollRect를 연결하고 Content에 '{text.name}'을 지정하세요.");
        }

        private void Prepare()
        {
            if (_prepared) return;
            Validate();
            for (int i = 0; i < unitRows.Length; i++) unitRows[i].Prepare(this, this, i);
            for (int i = 0; i < traitSlots.Length; i++) traitSlots[i].Prepare(this, this, TrainingScreenModel.TraitSlotStart + i);
            UIInputBinding.Attach(exitButton, this, TrainingScreenModel.ExitSlot);
            UIInputBinding.Attach(upgradeButton, this, TrainingScreenModel.UpgradeSlot);
            minimizeControl.Prepare(scrollPresentation, transform);
            _prepared = true;
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            // 참조 없이 임포트된 화면은 별도 훈련소 검증에서 사용 불가로 처리합니다.
            if (scrollPresentation != null)
                scrollPresentation.BindAudio(resolver.GetService(SystemGroupsService.Global).AudioServiceCommand);
        }

        public override void Open()
        {
            Prepare();
            gameObject.SetActive(true);
            bool wasOpen = IsOpen;
            IsOpen = true;
            layout.SetActive(true);
            if (!wasOpen)
            {
                unitScroll.verticalNormalizedPosition = 1f;
                ScrollPresentation.PlayOpen();
            }
            RefreshInput();
            if (!wasOpen) Notify(true);
        }

        public override void Hide() => ClosePresentation();
        protected override void OnUIHidden() => ClosePresentation();

        private void ClosePresentation()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            try
            {
                RefreshInput();
                if (wasOpen) Notify(false);
            }
            finally
            {
                if (!IsOpen && layout != null)
                {
                    _model = null;
                    if (_prepared && scrollPresentation != null) scrollPresentation.ResetHidden();
                    // 접힌 채 닫혀도 다음 열림에 펴기 버튼·가림 그래픽 상태가 남지 않게 되돌립니다.
                    if (minimizeControl != null) minimizeControl.ResetState();
                    layout.SetActive(false);
                }
            }
        }

        public void BindInput(IStageOfferInput input) { _input = input; RefreshInput(); }
        public void SetCanSubmit(bool canSubmit) { _canSubmit = canSubmit; RefreshInput(); }

        public void Render(StageOfferPopupModel model)
        {
            Prepare();
            _model = model as TrainingScreenModel ??
                throw new InvalidOperationException("[TrainingUI] 훈련소 전용 표시 모델이 필요합니다.");
            if (_model.Units.Count > unitRows.Length || _model.Traits.Count != traitSlots.Length)
                throw new InvalidOperationException("[TrainingUI] 표시 모델의 행·슬롯 수가 구성과 다릅니다.");
            titleText.text = model.EventName;
            promptText.text = model.EventDescription;
            rosterHeader.text = _model.RosterHeader;
            traitHeader.text = _model.TraitHeader;
            selectedUnitName.text = _model.SelectedUnitName;
            selectedUnitIcon.sprite = _model.SelectedUnitIcon;
            selectedUnitIcon.enabled = _model.SelectedUnitIcon != null;
            for (int i = 0; i < unitRows.Length; i++)
                if (i < _model.Units.Count) unitRows[i].Render(_model.Units[i], CanInteract);
                else unitRows[i].Hide();
            for (int i = 0; i < traitSlots.Length; i++) traitSlots[i].Render(_model.Traits[i], CanInteract);
            detailTitle.text = _model.DetailTitle;
            currentHeader.text = _model.CurrentHeader;
            nextHeader.text = _model.NextHeader;
            currentRank.text = _model.CurrentRank;
            nextRank.text = _model.NextRank;
            SetDescription(currentDescription, currentDescriptionScroll, _model.CurrentDescription);
            SetDescription(nextDescription, nextDescriptionScroll, _model.NextDescription);
            goldText.text = model.GoldText;
            exitLabel.text = model.ExitText;
            upgradeLabel.text = _model.UpgradeLabel;
            priceText.text = _model.Price;
            upgradeCostRoot.SetActive(!string.IsNullOrEmpty(_model.Price));
            RefreshInput();
        }

        private static void SetDescription(TMP_Text text, ScrollRect scroll, string value)
        {
            if (text.text == value) return;
            text.text = value;
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
        }

        private bool CanInteract => IsOpen && _canSubmit && _model != null && _input != null;

        private void RefreshInput()
        {
            if (!_prepared) return;
            foreach (TrainingSelectionCard row in unitRows) row.SetCanSubmit(CanInteract);
            foreach (TrainingSelectionCard slot in traitSlots) slot.SetCanSubmit(CanInteract);
            exitButton.interactable = CanInteract && _model.CanExit;
            upgradeButton.interactable = CanInteract && _model.CanUpgrade;
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (!CanInteract) return;
            if (slot == TrainingScreenModel.ExitSlot) _input.Exit();
            else if (slot != TrainingScreenModel.UpgradeSlot || _model.CanUpgrade) _input.SelectCard(slot);
        }
        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        private void Notify(bool open)
        {
            Action<bool> changed = OpenStateChanged;
            if (changed == null) return;
            List<Exception> failures = null;
            foreach (Action<bool> observer in changed.GetInvocationList())
                try { observer(open); }
                catch (Exception error) { (failures ??= new()).Add(error); }
            if (failures != null) throw new AggregateException("[TrainingUI] 화면 수명 알림이 실패했습니다.", failures);
        }
    }
}
