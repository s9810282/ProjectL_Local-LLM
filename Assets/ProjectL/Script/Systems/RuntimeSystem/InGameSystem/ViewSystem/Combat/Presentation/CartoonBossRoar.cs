using System;
using UnityEngine;
using UnityEngine.Playables;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation
{
    /// <summary>타임라인 신호에 맞춰 보스 머리 앞에 포효 충격파를 그립니다.</summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class CartoonBossRoar : MonoBehaviour
    {
        [SerializeField] private string headPath;
        [SerializeField] private float forwardOffset = 0.48f;
        [SerializeField] private float verticalOffset = -0.16f;
        [SerializeField, Min(0.01f)] private float duration = 0.85f;
        [SerializeField, Min(0.01f)] private float diameter = 4.4f;
        [SerializeField] private ParticleSystem distortionWave;

        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private MeshRenderer _meshRenderer;
        private MaterialPropertyBlock _properties;
        private PlayableDirector _director;
        private Transform _head;
        private Camera _camera;
        private double _startTime;
        private bool _isPlaying;

        internal void Bind(PlayableDirector director, Transform boss)
        {
            Hide();
            _director = director;
            _head = boss.Find(headPath);
            _camera = Camera.main;
            if (_head == null || _camera == null)
                throw new InvalidOperationException($"[CartoonBossRoar] {name}에 보스 머리 경로 '{headPath}'와 MainCamera가 필요합니다.");
        }

        /// <summary>포효 타이밍에 배치한 Signal Receiver에서 호출합니다.</summary>
        public void PlayRoar()
        {
            if (_director == null || _head == null || _camera == null)
                return;

            _meshRenderer ??= GetComponent<MeshRenderer>();
            _properties ??= new MaterialPropertyBlock();
            _startTime = _director.time;
            _isPlaying = true;
            UpdateRoar(0f);
            _meshRenderer.enabled = true;
            if (distortionWave != null)
            {
                distortionWave.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                distortionWave.Play(true);
            }
        }

        private void LateUpdate()
        {
            if (!_isPlaying) return;
            if (_director == null || _head == null || _camera == null)
            {
                Hide();
                return;
            }

            float phase = (float)((_director.time - _startTime) / duration);
            if (phase < 0f || phase >= 1f)
            {
                Hide();
                return;
            }
            UpdateRoar(phase);
        }

        private void UpdateRoar(float phase)
        {
            Transform cameraTransform = _camera.transform;
            Vector3 towardCamera = (cameraTransform.position - _head.position).normalized;
            Vector3 mouth = _head.position + _head.forward * forwardOffset + _head.up * verticalOffset
                + towardCamera * 0.23f;
            // 원형 파형과 공간 왜곡이 같은 입 위치에서 퍼지게 합니다.
            transform.SetPositionAndRotation(mouth, cameraTransform.rotation);
            transform.localScale = new Vector3(diameter, diameter, 1f);
            if (distortionWave != null)
                distortionWave.transform.position = mouth;
            _properties.SetFloat(Phase, phase);
            _meshRenderer.SetPropertyBlock(_properties);
        }

        private void OnDisable() => Hide();

        internal void Hide()
        {
            _isPlaying = false;
            if (_meshRenderer != null)
                _meshRenderer.enabled = false;
            if (distortionWave != null)
                distortionWave.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
