using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>확인창 안에서 필요한 수만큼 초상화를 가운데에 배치하고 다음 확인 때 슬롯을 재사용합니다.</summary>
    [Serializable]
    internal sealed class NoticePortraitRow
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private Image portraitTemplate;
        [SerializeField, Min(0f)] private float spacing = 16f;
        private readonly List<(Image Portrait, TMP_Text Name)> _slots = new();
        private RectTransform _expandedPanel;
        private float _originalHeight;

        internal void Show(RectTransform panel, IReadOnlyList<UIConfirmationPortrait> portraits)
        {
            Hide();
            if (portraits == null || portraits.Count == 0) return;
            if (root == null || portraitTemplate == null || portraitTemplate.transform.parent != root)
                throw new InvalidOperationException($"[TextNoticeUI] '{panel.name}' (UIId.Notice)의 portraitRow에 Root와 그 자식 PortraitTemplate을 연결하세요.");

            while (_slots.Count < portraits.Count)
            {
                var image = UnityEngine.Object.Instantiate(portraitTemplate, root, false);
                var label = image.GetComponentInChildren<TMP_Text>(true);
                _slots.Add((image, label));
            }

            float templateWidth = portraitTemplate.rectTransform.rect.width;
            float pitch = Mathf.Min(templateWidth + spacing, root.rect.width / portraits.Count);
            for (int i = 0; i < portraits.Count; i++)
            {
                var (image, label) = _slots[i];
                var portrait = portraits[i];
                image.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(pitch, templateWidth));
                image.rectTransform.anchoredPosition = new Vector2((i - (portraits.Count - 1) * 0.5f) * pitch, 0f);
                image.sprite = portrait.Icon;
                image.enabled = portrait.Icon != null;
                if (label != null)
                {
                    label.text = image.enabled ? string.Empty : portrait.DisplayName;
                    label.enabled = !image.enabled;
                }
                image.gameObject.SetActive(true);
            }
            _originalHeight = panel.sizeDelta.y;
            _expandedPanel = panel;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, _originalHeight + root.rect.height);
            root.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (_expandedPanel == null) return;
            root.gameObject.SetActive(false);
            foreach (var (image, label) in _slots)
            {
                image.gameObject.SetActive(false);
                image.sprite = null;
                if (label != null) label.text = string.Empty;
            }
            _expandedPanel.sizeDelta = new Vector2(_expandedPanel.sizeDelta.x, _originalHeight);
            _expandedPanel = null;
        }
    }
}
