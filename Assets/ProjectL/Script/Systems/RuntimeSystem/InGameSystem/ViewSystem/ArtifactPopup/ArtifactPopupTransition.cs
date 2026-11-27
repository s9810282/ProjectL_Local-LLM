using System;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>아티팩트 진입·복귀 때의 화면 페이드를 관리합니다.</summary>
    internal sealed class ArtifactPopupTransition : IDisposable
    {
        private const float CoverSeconds = 0.2f;
        private const float RevealSeconds = 0.25f;
        private readonly Transform _foreground;
        private Image _curtain;
        private Action _atBlack;
        private float _elapsed;

        internal ArtifactPopupTransition(Transform foreground)
        {
            _foreground = foreground;
        }

        internal bool IsPlaying => _curtain != null && _curtain.gameObject.activeSelf;

        internal void Begin(Action atBlack)
        {
            if (_curtain == null)
            {
                _curtain = CreateCurtain();
                Canvas canvas = _curtain.gameObject.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = short.MaxValue;
                _curtain.gameObject.AddComponent<GraphicRaycaster>();
            }
            _atBlack = atBlack;
            _elapsed = 0f;
            _curtain.gameObject.SetActive(true);
            _curtain.canvasRenderer.SetAlpha(0f);
        }

        internal void Tick(float deltaTime)
        {
            if (!IsPlaying) return;
            _elapsed += deltaTime;
            if (_atBlack != null)
            {
                _curtain.canvasRenderer.SetAlpha(Mathf.SmoothStep(0f, 1f, _elapsed / CoverSeconds));
                if (_elapsed < CoverSeconds) return;
                Action switchScreen = _atBlack;
                _atBlack = null;
                _elapsed = 0f;
                switchScreen();
                return;
            }
            _curtain.canvasRenderer.SetAlpha(Mathf.SmoothStep(1f, 0f, _elapsed / RevealSeconds));
            if (_elapsed >= RevealSeconds) _curtain.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            _atBlack = null;
            if (_curtain == null) return;
            _curtain.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_curtain.gameObject);
            _curtain = null;
        }

        private Image CreateCurtain()
        {
            var go = new GameObject("ArtifactScreenFade", typeof(RectTransform), typeof(Image));
            go.SetActive(false);
            go.layer = _foreground.gameObject.layer;
            go.transform.SetParent(_foreground, false);
            Image image = go.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = true;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return image;
        }
    }
}
