using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>소유 화면 내부의 특성 버튼과 아이콘 참조입니다. 입력 수신자는 소유 화면이 연결합니다.</summary>
    [Serializable]
    internal sealed class UnitAbilitySlot
    {
        [SerializeField] private Button button;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image levelBadge;
        [SerializeField] private TMP_Text levelText;
        [Tooltip("공용 설명창의 표시 위치입니다. 전투 정보창에서는 아이콘 내부에 연결합니다.")]
        [SerializeField] private RectTransform tooltipAnchor;
        [SerializeField] private GameObject lockedOverlay;

        internal Button Button => button;
        internal RectTransform TooltipAnchor => tooltipAnchor;
        internal UnitCardTraitContent Content { get; private set; }

        internal void ValidateTooltipAnchor(Transform owner, int index)
        {
            if (tooltipAnchor == null || tooltipAnchor == icon.transform || !tooltipAnchor.IsChildOf(icon.transform))
                throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': abilitySlots[{index}].tooltipAnchor는 아이콘 내부의 별도 기준점이어야 합니다.");
        }

        internal void Validate(Transform owner, string field, bool requireName = false, bool requireLevel = false)
        {
            if (button == null || icon == null)
                throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}.button·icon 참조가 필요합니다.");
            if (!button.transform.IsChildOf(owner) || button.transform == owner ||
                (icon.transform != button.transform && !icon.transform.IsChildOf(button.transform)))
                throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}의 버튼은 화면 내부, 아이콘은 버튼 내부에 있어야 합니다.");
            // 이름을 표시하지 않는 기존 공용 카드는 이 참조를 생략합니다.
            if (requireName && nameText == null)
                throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}.nameText(AbilIcon/Name) 참조가 필요합니다.");
            if (nameText != null && (nameText.transform == icon.transform || !nameText.transform.IsChildOf(icon.transform)))
                throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}.nameText는 아이콘 내부의 별도 텍스트여야 합니다.");
            // 등급 배지를 쓰는 슬롯만 두 참조를 연결합니다.
            if (requireLevel || levelBadge != null || levelText != null)
            {
                if (levelBadge == null || levelText == null)
                    throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}.levelBadge·levelText 참조가 필요합니다.");
                Transform badge = levelBadge.transform;
                bool validBadgeParent = badge.parent == button.transform || badge.parent == icon.transform;
                if (!validBadgeParent || icon.transform.IsChildOf(badge) ||
                    levelText.transform.parent != badge || levelBadge.raycastTarget || levelText.raycastTarget)
                    throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}.levelBadge는 버튼이나 아이콘의 직계 자식이며 levelText를 포함해야 합니다. 두 그래픽의 Raycast Target은 꺼야 합니다.");
            }
            if (lockedOverlay != null && lockedOverlay.transform.parent != button.transform)
                throw new InvalidOperationException($"[UnitAbilitySlot] '{owner.name}': {field}.lockedOverlay는 버튼의 직계 자식이어야 합니다.");
        }

        internal void Render(UnitCardTraitContent content, bool visible, bool showLocked = false)
        {
            Content = visible ? content : default;
            Sprite sprite = Content.Icon;
            // Sprite 미입력은 허용하지만 특성 부재와 구분합니다. 버튼의 입력 영역을 없애지 않습니다.
            if (icon.sprite != sprite) icon.sprite = sprite;
            icon.enabled = visible && sprite != null;
            if (nameText != null) nameText.text = Content.Name ?? string.Empty;
            if (levelText != null)
            {
                string label = Content.FormatLevel();
                levelText.text = label;
                levelBadge.gameObject.SetActive(label.Length > 0);
            }
            bool locked = !visible && showLocked;
            if (lockedOverlay != null)
            {
                button.interactable = visible;
                if (lockedOverlay.activeSelf != locked) lockedOverlay.SetActive(locked);
            }
            bool showSlot = visible || locked;
            if (button.gameObject.activeSelf != showSlot) button.gameObject.SetActive(showSlot);
        }

        /// <summary>목록 갱신 때만 호출합니다. 버튼의 자식 인덱스를 따라 복제본의 참조를 연결합니다.</summary>
        internal UnitAbilitySlot Clone(Transform parent)
        {
            Button clone = UnityEngine.Object.Instantiate(button, parent, false);
            clone.gameObject.SetActive(false);
            return new UnitAbilitySlot
            {
                button = clone,
                icon = MapTransform(icon.transform, button.transform, clone.transform).GetComponent<Image>(),
                nameText = nameText == null ? null :
                    MapTransform(nameText.transform, button.transform, clone.transform).GetComponent<TMP_Text>(),
                levelBadge = levelBadge == null ? null :
                    MapTransform(levelBadge.transform, button.transform, clone.transform).GetComponent<Image>(),
                levelText = levelText == null ? null :
                    MapTransform(levelText.transform, button.transform, clone.transform).GetComponent<TMP_Text>(),
                tooltipAnchor = tooltipAnchor == null ? null :
                    (RectTransform)MapTransform(tooltipAnchor, button.transform, clone.transform),
                lockedOverlay = lockedOverlay == null ? null :
                    MapTransform(lockedOverlay.transform, button.transform, clone.transform).gameObject
            };
        }

        private static Transform MapTransform(Transform source, Transform original, Transform clone)
        {
            if (source == original) return clone;
            return MapTransform(source.parent, original, clone).GetChild(source.GetSiblingIndex());
        }
    }
}
