using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>훈련소 내부의 유닛 행 또는 특성 카드입니다. 선택 판정과 구매 규칙은 수신자가 담당합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingSelectionCard : UIWidgetBase
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private TMP_Text rank;
        [SerializeField] private GameObject rankBadge;
        [SerializeField] private GameObject selectedOutline;
        [SerializeField] private CanvasGroup contentGroup;
        [Tooltip("보유 유닛 행에만 연결합니다. 특성 카드에는 넣지 않습니다.")]
        [SerializeField] private OwnedUnitInfoButton unitInfoButton;
        private bool _canSelect;

        internal void BindUnitInfo(NonCombatUnitInfoUI detail)
        {
            if (unitInfoButton == null)
            {
                StageUIConfigurationWarning.Report(this, "훈련소 유닛 인포 버튼",
                    "Inspector의 Unit Info Button (unitInfoButton)에 이 유닛 행의 OwnedUnitInfoButton을 연결하세요.");
                return;
            }
            unitInfoButton.Bind(detail);
        }

        internal void Prepare(UIBase owner, IUIInputReceiver receiver, int slot)
        {
            Validate();
            BindOwner(owner);
            UIInputBinding.Attach(button, receiver, slot);
        }

        internal void Validate()
        {
            RequireField(button, nameof(button));
            RequireField(icon, nameof(icon));
            RequireField(title, nameof(title));
            RequireField(subtitle, nameof(subtitle));
            RequireField(rank, nameof(rank));
            RequireField(rankBadge, nameof(rankBadge));
            RequireField(selectedOutline, nameof(selectedOutline));
            RequireField(contentGroup, nameof(contentGroup));
        }

        private void RequireField(UnityEngine.Object reference, string field)
        {
            if (reference == null)
                throw new InvalidOperationException($"[TrainingSelectionCard] 유닛 행 또는 특성 카드 '{name}'의 Inspector에서 {field} 필드를 연결하세요.");
        }

        internal void Render(TrainingSelectionContent value, bool canSubmit)
        {
            if (unitInfoButton != null) unitInfoButton.Render(value.OwnedId, canSubmit);
            icon.sprite = value.Icon;
            icon.enabled = value.Icon != null;
            title.text = value.Title;
            subtitle.text = value.Subtitle;
            rank.text = value.Rank;
            rankBadge.SetActive(value.Rank.Length > 0);
            selectedOutline.SetActive(value.Selected);
            contentGroup.alpha = value.CanSelect || value.Selected ? 1f : 0.48f;
            _canSelect = value.CanSelect;
            Open();
            SetCanSubmit(canSubmit);
        }

        internal void SetCanSubmit(bool canSubmit)
        {
            if (unitInfoButton != null) unitInfoButton.SetCanInspect(canSubmit);
            button.interactable = canSubmit && _canSelect;
            if (!button.interactable) button.GetComponent<UIInputBinding>()?.OnHoverExit();
        }
    }
}
