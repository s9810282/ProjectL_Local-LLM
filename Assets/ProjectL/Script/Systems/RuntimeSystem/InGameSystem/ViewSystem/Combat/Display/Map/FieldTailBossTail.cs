using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 챕터 2 꼬리 보스의 꼬리 모델 하나입니다(꼬리 보스 View 설계 TB18, 계획 TP-35·TP-36·TP-44). 꼬리 인스턴스 루트에 붙어 솟아 뚫기·Idle·Hit 클립을 재생합니다.
    /// </summary>
    /// <remarks>
    /// <para>클립은 <see cref="CombatClipSampling"/>으로 루트 기준 클립의 재생 시각을 직접 넣습니다.
    /// 빌드에서 샘플하려면 루트에 Animator가 있어야 해서, 처음 넣을 때 공용 부품이 루트에 붙입니다(이미 있으면 그것을 쓰고 컨트롤러는 지움 —
    /// 꼬리 프리팹에는 Animator가 없어도 됨, View 전용 클립 모델 재생 설계 CM2).</para>
    /// <para>솟은 정도(<see cref="SetRaise"/>, 0~1)가 1보다 작으면 솟아 뚫기 클립의 그 정규 시각에 멈춰 있고(바깥 조각이 시계를 냄), 1이면 Idle을 반복합니다.
    /// Hit은 다 솟은 동안만 한 번 재생하고 Idle 처음으로 돌아갑니다. 시간은 Unity 프레임 시간이고, 꺼진 동안(숨김)은 멈춥니다.</para>
    /// <para>꼬리 표시(<see cref="FieldTailBossPresenter"/>)가 인스턴스를 만들 때 붙입니다. 프리팹에는 붙이지 않습니다(계획 TP-36).</para>
    /// </remarks>
    internal sealed class FieldTailBossTail : MonoBehaviour
    {
        private enum State : byte
        {
            Emerge,
            Idle,
            Hit,
        }

        private Animator _animator;
        private AnimationClip _emerge;
        private AnimationClip _idle;
        private AnimationClip _hit;
        private State _state;
        private float _time;

        /// <summary>클립 셋을 정하고 솟아 뚫기 첫 자세를 넣습니다.</summary>
        internal void Bind(AnimationClip emerge, AnimationClip idle, AnimationClip hit)
        {
            _emerge = emerge != null ? emerge : throw new ArgumentNullException(nameof(emerge));
            _idle = idle != null ? idle : throw new ArgumentNullException(nameof(idle));
            _hit = hit != null ? hit : throw new ArgumentNullException(nameof(hit));
            _state = State.Emerge;
            _time = 0f;
            Sample();
        }

        /// <summary>
        /// 솟은 정도입니다. 1보다 작으면 솟아 뚫기 클립의 그 정규 시각 자세이고(조각이 시계를 냄), 1 이상이면 Idle입니다.
        /// 이미 다 솟아 Idle·Hit 중이면 1을 다시 받아도 그대로 둡니다(결과 끝 그리기에서 Idle이 처음으로 튀지 않게, 계획 TP-43).
        /// </summary>
        internal void SetRaise(float raise)
        {
            if (raise >= 1f)
            {
                if (_state != State.Emerge) return;
                _state = State.Idle;
                _time = 0f;
                Sample();
                return;
            }
            _state = State.Emerge;
            _time = Mathf.Clamp01(raise) * _emerge.length;
            Sample();
        }

        /// <summary>다 솟은 동안이면 Hit을 처음부터 한 번 재생합니다(맞는 중이면 다시 처음부터). 솟거나 들어가는 중이면 아무것도 하지 않습니다(계획 TP-44).</summary>
        internal void PlayHit()
        {
            if (_state == State.Emerge) return;
            _state = State.Hit;
            _time = 0f;
            Sample();
        }

        private void Update()
        {
            if (_emerge == null || _state == State.Emerge) return;
            _time += Time.deltaTime;
            if (_state == State.Hit && _time >= _hit.length)
            {
                _state = State.Idle;
                _time = 0f;
            }
            Sample();
        }

        // 샘플 대상 Animator입니다. 처음 넣을 때 준비합니다(꼬리는 숨긴 채 붙어 Awake가 늦음, 계획 TP-1).
        private Animator Model
        {
            get
            {
                if (_animator == null) _animator = CombatClipSampling.PrepareModel(gameObject);
                return _animator;
            }
        }

        private void Sample()
        {
            switch (_state)
            {
                case State.Emerge:
                    CombatClipSampling.Sample(Model, _emerge, Mathf.Min(_time, _emerge.length));
                    break;
                case State.Hit:
                    CombatClipSampling.Sample(Model, _hit, Mathf.Min(_time, _hit.length));
                    break;
                default:
                    CombatClipSampling.Sample(Model, _idle, _idle.length > 0f ? Mathf.Repeat(_time, _idle.length) : 0f);
                    break;
            }
        }
    }
}
