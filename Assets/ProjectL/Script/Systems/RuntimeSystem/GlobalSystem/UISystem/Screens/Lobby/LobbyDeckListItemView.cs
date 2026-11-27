using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby
{
    /// <summary>로비 덱 목록 항목의 표현과 직접 입력 바인딩입니다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class LobbyDeckListItemView : MonoBehaviour, IUIInputReceiver
    {
        [SerializeField] private UnitCardView card;
        [SerializeField] private Button actionButton;
        [Tooltip("선택 사항입니다. 로비 카드의 초상화 Y 위치를 보정할 때 사용하는 Mask입니다.")]
        [SerializeField] private RectTransform portraitMask;
        [Tooltip("현재 메인으로 확정된 카드에 표시하는 종이 테두리입니다.")]
        [SerializeField] private Image confirmedMainOutline;

        private UIInputBinding _binding;
        private LobbyDeckUI _owner;
        private int _slot;
        private float _basePortraitY;

        internal bool CanInteract => actionButton != null && actionButton.IsActive() && actionButton.IsInteractable();

        internal void Validate()
        {
            if (card == null || actionButton == null || card.transform.parent != transform || actionButton.transform != card.transform)
                throw new InvalidOperationException($"[LobbyDeckListItemView] UIId.LobbyDeck, '{name}': card와 actionButton은 바로 아래 UnitCard에 있어야 합니다.");
        }

        internal void Bind(LobbyDeckUI owner, int slot)
        {
            _owner = owner;
            _slot = slot;
            if (portraitMask != null)
                _basePortraitY = portraitMask.anchoredPosition.y;
            card.BindOwner(owner);
            if (owner.HasUnitInfo) card.BindInfoInput(this);
            _binding = UIInputBinding.Attach(actionButton, owner, slot);
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (CanInteract) _owner.ShowUnitInfo(_slot);
        }
        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        internal void SetInputEnabled(bool enabled)
        {
            if (actionButton != null)
                actionButton.interactable = enabled;
            if (!enabled)
                _binding?.OnHoverExit();
        }

        internal void SetConfirmedMain(bool selected)
        {
            if (confirmedMainOutline != null)
                confirmedMainOutline.enabled = selected;
        }

        internal void Render(LobbyDeckCardContent content, float rosePortraitYOffset)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));
            if (portraitMask != null)
            {
                Vector2 position = portraitMask.anchoredPosition;
                position.y = _basePortraitY + (content.Key == EntityKey.Unit_Sniper ? rosePortraitYOffset : 0f);
                portraitMask.anchoredPosition = position;
            }
            card.ShowCharacter(content.Key, content.DisplayName, content.Icon, level: null, categoryIcon: content.CategoryIcon);
            var stats = content.Preview?.Stats;
            card.SetInfoInputEnabled(_owner.HasUnitInfo && stats != null);
            if (stats == null)
                card.ClearDetails();
            else
                card.ShowDetails(health: stats.CurrentHealth, maxHealth: stats.MaxHealth,
                    defense: stats.PhysicalDefense, attack: stats.AttackPower);
        }
    }
}
