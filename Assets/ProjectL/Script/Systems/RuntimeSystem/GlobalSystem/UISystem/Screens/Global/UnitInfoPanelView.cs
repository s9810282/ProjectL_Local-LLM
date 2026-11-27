using System;
using System.Collections.Generic;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>덱과 비전투 상세창이 공유하는 표시 원본입니다. 조회와 화면 개폐는 소유 UI가 담당합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class UnitInfoPanelView : UIWidgetBase
    {
        internal const int CloseSlot = 0;
        internal const int PreviousSlot = 1;
        internal const int NextSlot = 2;

        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Button leftButton;
        [SerializeField] private UnityEngine.UI.Button rightButton;
        [SerializeField] private DeckSlotInfoStats stats = new();
        [SerializeField] private DeckSlotInfoExperience experience = new();
        [SerializeField] private DeckSlotInfoAbilities abilities = new();
        [SerializeField] private DeckSlotInfoRanges ranges = new();
        private bool _prepared;

        internal UnityEngine.UI.Button CloseButton => closeButton;

        internal void BindVisuals(IServiceModule query) => abilities.BindVisuals(query);

        internal void ValidateReferences()
        {
            ValidateButton(closeButton, nameof(closeButton));
            ValidateButton(leftButton, nameof(leftButton));
            ValidateButton(rightButton, nameof(rightButton));
            if (closeButton == leftButton || closeButton == rightButton || leftButton == rightButton)
                throw DeckSlotInfoReferences.Error(transform, "닫기·이전·다음 버튼은 서로 달라야 합니다.");
            if (stats == null || experience == null || abilities == null || ranges == null)
                throw DeckSlotInfoReferences.Error(transform, "기본 정보·경험치·특성·범위 표시 참조가 필요합니다.");
            stats.Validate(transform);
            experience.Validate(transform);
            abilities.Validate(transform);
            ranges.Validate(transform);
        }

        private void ValidateButton(UnityEngine.UI.Button button, string field)
        {
            DeckSlotInfoReferences.RequireChild(button, transform, field);
            if (button.targetGraphic == null || !button.targetGraphic.raycastTarget ||
                !button.targetGraphic.transform.IsChildOf(button.transform))
                throw DeckSlotInfoReferences.Error(transform, field + "에 내부 Raycast Target Graphic이 필요합니다.");
        }

        internal void Bind(UIBase owner, IUIInputReceiver receiver, bool showNavigation)
        {
            if (receiver == null) throw new ArgumentNullException(nameof(receiver));
            ValidateReferences();
            BindOwner(owner);
            UIInputBinding.Attach(closeButton, receiver, CloseSlot);
            UIInputBinding.Attach(leftButton, receiver, PreviousSlot);
            UIInputBinding.Attach(rightButton, receiver, NextSlot);
            SetNavigationVisible(showNavigation);
            if (_prepared) return;
            experience.RenderPending();
            abilities.BindInput();
            _prepared = true;
        }

        internal void SetNavigationVisible(bool visible)
        {
            leftButton.gameObject.SetActive(visible);
            rightButton.gameObject.SetActive(visible);
        }

        internal void Render(UnitInfoContent content, ExperienceProgressSnapshot progress,
            AttackPatternSnapshot attackPattern, IReadOnlyDictionary<TraitKey, int> ownedRanks = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (!_prepared)
                throw DeckSlotInfoReferences.Error(transform, "표시 전에 소유 화면과 입력을 Bind해야 합니다.");
            abilities.ValidateContent(content.Abilities);
            stats.Render(content);
            experience.Render(progress);
            abilities.Render(content, attackPattern, ownedRanks);
            abilities.ResetForSelection();
            ranges.Render(content.MoveMethod, content.MoveDistance, attackPattern);
        }
    }
}
