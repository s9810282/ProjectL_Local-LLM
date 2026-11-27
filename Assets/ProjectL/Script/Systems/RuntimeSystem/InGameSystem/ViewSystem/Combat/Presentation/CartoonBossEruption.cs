using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;
using UnityEngine.Playables;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation
{
    /// <summary>
    /// 보스의 등장 클립에 맞춰 모델을 보이고 지면 파열을 재생합니다.
    /// 보스 숨김은 <see cref="BossIntroTimeline"/>이 쥐고, 이 부품은 신호 순간에 받은 공개 함수를 부르기만 합니다(보스 예외 설계 BE2, 2026-11-24).
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class CartoonBossEruption : MonoBehaviour
    {
        [SerializeField] private MeshRenderer groundBurst;
        [SerializeField] private MeshRenderer airborneDebris;
        [SerializeField] private ParticleSystem groundDust;
        [SerializeField, Min(0.01f)] private float duration = 1.18f;

        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int EffectModeId = Shader.PropertyToID("_EffectMode");
        private PlayableDirector _director;
        private FieldUnitView _boss;
        // 신호 순간에 보스를 보이는 함수입니다(시네마틱이 쥔 숨김을 풂). 한 번 부르면 비웁니다.
        private Action _reveal;
        private MaterialPropertyBlock _groundProperties;
        private MaterialPropertyBlock _debrisProperties;
        private double _startedAt;
        private bool _playing;

        /// <param name="reveal">파열 신호 순간에 숨긴 보스를 보이는 함수입니다.</param>
        internal void Bind(PlayableDirector director, FieldUnitView boss, Action reveal)
        {
            if (director == null) throw new ArgumentNullException(nameof(director));
            if (boss == null) throw new ArgumentNullException(nameof(boss));
            if (reveal == null) throw new ArgumentNullException(nameof(reveal));
            if (groundBurst == null || airborneDebris == null)
                throw new InvalidOperationException($"[CartoonBossEruption] {name}에 지면과 파편 렌더러가 필요합니다.");

            ResetEffect();
            _boss = boss;
            _director = director;
            _reveal = reveal;
        }

        public void PlayEruption()
        {
            if (_director == null || _boss == null || _reveal == null || _playing) return;

            Camera output = Camera.main;
            if (output == null)
                throw new InvalidOperationException("[CartoonBossEruption] MainCamera가 필요합니다.");

            Vector3 center = _boss.transform.position;
            Vector3 groundOrigin = center + Vector3.up * 0.09f;
            Vector3 flatForward = Vector3.ProjectOnPlane(output.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = _boss.transform.forward;
            if (groundDust != null)
            {
                groundDust.transform.position = groundOrigin;
                groundDust.Simulate(0.08f, withChildren: true, restart: true);
                groundDust.Play(true);
            }

            Action reveal = _reveal;
            _reveal = null;
            reveal();

            groundBurst.transform.position = groundOrigin;
            airborneDebris.transform.SetPositionAndRotation(
                center - flatForward * 0.20f + Vector3.up * (airborneDebris.transform.lossyScale.y * 0.40f),
                Quaternion.LookRotation(flatForward, Vector3.up));

            _groundProperties ??= new MaterialPropertyBlock();
            _debrisProperties ??= new MaterialPropertyBlock();
            _groundProperties.SetFloat(EffectModeId, 1f);
            _debrisProperties.SetFloat(EffectModeId, 2f);
            _startedAt = _director.time;
            _playing = true;
            SampleEffects(0f);
            groundBurst.enabled = true;
            airborneDebris.enabled = true;
        }

        private void LateUpdate()
        {
            if (!_playing) return;
            if (_director == null || _boss == null)
            {
                ResetEffect();
                return;
            }

            float elapsed = (float)(_director.time - _startedAt);
            if (elapsed < 0f || elapsed >= duration)
            {
                ResetEffect();
                return;
            }
            SampleEffects(elapsed / duration);
        }

        private void SampleEffects(float phase)
        {
            _groundProperties.SetFloat(PhaseId, phase);
            groundBurst.SetPropertyBlock(_groundProperties);
            _debrisProperties.SetFloat(PhaseId, phase);
            airborneDebris.SetPropertyBlock(_debrisProperties);
        }

        private void OnDisable() => ResetEffect();

        /// <summary>효과를 끄고 연결을 비웁니다. 숨긴 보스를 보이는 일은 <see cref="BossIntroTimeline.CancelEntrance"/>가 맡습니다.</summary>
        internal void ResetEffect()
        {
            _playing = false;
            _director = null;
            _boss = null;
            _reveal = null;
            if (groundBurst != null) groundBurst.enabled = false;
            if (airborneDebris != null) airborneDebris.enabled = false;
            if (groundDust != null)
                groundDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
