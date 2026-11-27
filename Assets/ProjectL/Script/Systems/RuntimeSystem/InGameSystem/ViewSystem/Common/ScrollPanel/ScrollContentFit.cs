using System;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel
{
    /// <summary>기존 화면의 고정 배치를 종이 안전 영역에 같은 비율로 맞춥니다. 펼침 마스크 폭은 읽지 않습니다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ScrollContentFit : MonoBehaviour
    {
        [SerializeField] private RectTransform viewport;
        [SerializeField] private Vector2 referenceSize = new Vector2(1920f, 1080f);
        [Tooltip("Scene에서 정한 프레임 크기·위치·배율을 유지하고 기준 표시 영역과의 비율만 적용합니다.")]
        [SerializeField] private bool preserveAuthoredLayout;
        [Tooltip("저작 배치가 맞춰진 표시 영역의 크기입니다. 저작 배치 유지 모드에서만 사용합니다.")]
        [SerializeField] private Vector2 referenceViewportSize;
        private RectTransform _rect;
        private Vector2 _lastSize = new Vector2(-1f, -1f);
        private bool _authoredLayoutCaptured;
        private Vector2 _authoredPosition;
        private Vector3 _authoredScale;

        private void OnEnable()
        {
            _rect = (RectTransform)transform;
            if (viewport == null || viewport != transform.parent)
                throw new InvalidOperationException($"[ScrollContentFit] '{name}'의 viewport는 직계 부모여야 합니다.");
            if (preserveAuthoredLayout)
            {
                if (!IsPositiveFinite(referenceViewportSize.x) || !IsPositiveFinite(referenceViewportSize.y))
                    throw new InvalidOperationException($"[ScrollContentFit] '{name}'의 referenceViewportSize는 유한한 양수여야 합니다.");
                if (!_authoredLayoutCaptured)
                {
                    Vector2 center = new Vector2(0.5f, 0.5f);
                    if (_rect.anchorMin != center || _rect.anchorMax != center || _rect.pivot != center ||
                        !IsPositiveFinite(_rect.localScale.x) || !IsPositiveFinite(_rect.localScale.y))
                        throw new InvalidOperationException($"[ScrollContentFit] '{name}'의 저작 배치는 중앙 앵커·피벗과 유한한 양수 배율이 필요합니다.");
                    _authoredPosition = _rect.anchoredPosition;
                    _authoredScale = _rect.localScale;
                    _authoredLayoutCaptured = true;
                }
                // 닫았다 다시 열어도 이미 축소된 값을 새 기준으로 삼지 않습니다.
                _lastSize = new Vector2(-1f, -1f);
            }
            else if (referenceSize.x <= 0f || referenceSize.y <= 0f)
            {
                throw new InvalidOperationException($"[ScrollContentFit] '{name}'의 referenceSize는 양수여야 합니다.");
            }
            Fit();
        }

        private void LateUpdate() => Fit();

        private void Fit()
        {
            if (_rect == null || viewport == null) return;
            Vector2 size = viewport.rect.size;
            if (size == _lastSize) return;
            _lastSize = size;
            if (preserveAuthoredLayout)
            {
                float authoredRatio = Mathf.Max(0f, Mathf.Min(size.x / referenceViewportSize.x, size.y / referenceViewportSize.y));
                _rect.anchoredPosition = _authoredPosition * authoredRatio;
                _rect.localScale = new Vector3(_authoredScale.x * authoredRatio, _authoredScale.y * authoredRatio, _authoredScale.z);
                return;
            }
            float scale = Mathf.Max(0f, Mathf.Min(size.x / referenceSize.x, size.y / referenceSize.y));
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.anchoredPosition = Vector2.zero;
            _rect.sizeDelta = referenceSize;
            _rect.localScale = new Vector3(scale, scale, 1f);
        }

        private static bool IsPositiveFinite(float value) => value > 0f && !float.IsInfinity(value) && !float.IsNaN(value);
    }
}
