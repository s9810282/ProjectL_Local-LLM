using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 1장 보스 확성기(음파 발동 물체) 하나입니다(1장 보스 설계 §7 SW10·SW16, 계획 §4.1 Tb.2). 모델 루트에 붙어 Idle을 반복하고,
    /// 한 번 클립(나옴·공격)을 처음부터 재생한 뒤 Idle 처음으로 돌아갑니다.
    /// </summary>
    /// <remarks>
    /// <para>확성기 클립은 <see cref="CombatClipSampling"/>으로 재생 시각을 직접 넣습니다. 클립 경로 기준은 모델 루트(스피커 FBX 루트)입니다.
    /// 빌드에서 샘플하려면 그 루트에 <see cref="Animator"/>가 있어야 해서, 처음 넣을 때 공용 부품이 붙입니다(이미 있으면 그것을 쓰고 컨트롤러는 지움,
    /// View 전용 클립 모델 재생 설계 CM2).
    /// 클립은 그 아래(<c>StandSpeaker_Rig</c>)만 움직여 루트 자리·방향은 묶음(<see cref="FieldStage1BossSpeakers"/>)이 정합니다.</para>
    /// <para>시간은 Unity 프레임 시간이고, 꺼진 동안(숨김)은 멈춥니다. 맡은 열(<see cref="Column"/>)은 묶음이 정하는 View 상태입니다(Core에 없음).</para>
    /// <para>음파 공격 클립은 조각의 시계로 돕니다(<see cref="BeginDriven"/>·<see cref="SetDrivenTime"/>·<see cref="EndDriven"/>, 계획 §4.1 Tc.1). 쏘는 순간이 피격 해제와 같은 시계여야 해서입니다.</para>
    /// <para>음파 예고 때 맡은 열로 가는 이동(<see cref="MoveTo"/>, 설계 §7.8 SW17)은 이 부품이 스스로 돌립니다. 예고는 다음 사건을 막지 않는 순간이라 조각 실행 밖입니다.
    /// 가는 동안 자리 다시 맞추기(<see cref="Place"/>)는 도착 자리만 바꿉니다(결과 끝 다시 맞추기가 이동을 끊지 않게).</para>
    /// </remarks>
    internal sealed class FieldStage1BossSpeaker : MonoBehaviour
    {
        private Animator _animator;
        private AnimationClip _idle;
        private AnimationClip _once;
        private float _idleTime;
        private float _onceTime;
        private bool _driven;
        private bool _moving;
        private Pose _moveFrom;
        private Pose _moveTo;
        private float _moveSeconds;
        private float _moveElapsed;
        private bool _moveSmooth;

        /// <summary>맡은 열입니다. 예고 이동 중이면 가고 있는 열입니다.</summary>
        internal int Column { get; set; }

        /// <summary>예고 이동 중인지입니다.</summary>
        internal bool IsMoving => _moving;

        /// <summary>그 자리에 세웁니다. 예고 이동 중이면 도착 자리만 바꿉니다.</summary>
        internal void Place(Pose pose)
        {
            if (_moving)
            {
                _moveTo = pose;
                return;
            }
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        /// <summary>
        /// 지금 자리에서 그 자리로 <paramref name="seconds"/>초 동안 옮깁니다(프레임 시간). 시간이 0이거나 이미 그 자리면 바로 세웁니다.
        /// </summary>
        internal void MoveTo(Pose pose, float seconds, bool smooth)
        {
            if (!float.IsFinite(seconds) || seconds < 0f) throw new ArgumentOutOfRangeException(nameof(seconds));
            Transform root = transform;
            bool already = (root.position - pose.position).sqrMagnitude < 1e-8f && Quaternion.Angle(root.rotation, pose.rotation) < .01f;
            if (seconds <= 0f || already)
            {
                _moving = false;
                root.SetPositionAndRotation(pose.position, pose.rotation);
                return;
            }
            _moveFrom = new Pose(root.position, root.rotation);
            _moveTo = pose;
            _moveSeconds = seconds;
            _moveElapsed = 0f;
            _moveSmooth = smooth;
            _moving = true;
        }

        /// <summary>예고 이동을 그 자리에서 멈춥니다(음파 충격 이동 조각이 자리를 넘겨받을 때).</summary>
        internal void StopMove() => _moving = false;

        /// <summary>Idle 클립을 정하고 처음 자세를 넣습니다.</summary>
        internal void Bind(AnimationClip idle)
        {
            _idle = idle != null ? idle : throw new ArgumentNullException(nameof(idle));
            _once = null;
            _idleTime = 0f;
            _onceTime = 0f;
            Sample();
        }

        /// <summary>클립을 처음부터 한 번 재생하고, 끝나면 Idle 처음으로 돌아갑니다. null이면 Idle 그대로입니다.</summary>
        internal void PlayOnce(AnimationClip clip)
        {
            _once = clip;
            _onceTime = 0f;
            _driven = false;
            Sample();
        }

        /// <summary>클립을 바깥 시계로 재생하기 시작합니다(0초 자세). 그동안 이 부품은 시각을 넣지 않고, <see cref="SetDrivenTime"/>이 넣습니다.</summary>
        internal void BeginDriven(AnimationClip clip)
        {
            _once = clip != null ? clip : throw new ArgumentNullException(nameof(clip));
            _onceTime = 0f;
            _driven = true;
            Sample();
        }

        /// <summary>바깥 시계로 재생 중인 클립의 시각을 넣습니다.</summary>
        internal void SetDrivenTime(float time)
        {
            if (!_driven)
                return;
            _onceTime = Mathf.Max(0f, time);
            Sample();
        }

        /// <summary>바깥 시계 재생을 끝내고 Idle 처음으로 돌아갑니다(조각 끝·취소).</summary>
        internal void EndDriven()
        {
            if (!_driven)
                return;
            _driven = false;
            _once = null;
            _idleTime = 0f;
            Sample();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (_moving)
                TickMove(deltaTime);
            if (_driven)
            {
                // 바깥 시계(조각)가 시각을 넣습니다. 자세는 그때 넣었습니다.
                return;
            }
            if (_once != null)
            {
                _onceTime += deltaTime;
                if (_onceTime >= _once.length)
                {
                    _once = null;
                    _idleTime = 0f;
                }
            }
            else
            {
                _idleTime += deltaTime;
            }
            Sample();
        }

        private void TickMove(float deltaTime)
        {
            _moveElapsed = Mathf.Min(_moveElapsed + deltaTime, _moveSeconds);
            float t = _moveElapsed / _moveSeconds;
            if (_moveSmooth) t = Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(Vector3.Lerp(_moveFrom.position, _moveTo.position, t),
                Quaternion.Slerp(_moveFrom.rotation, _moveTo.rotation, t));
            if (_moveElapsed >= _moveSeconds)
                _moving = false;
        }

        // 샘플 대상 Animator입니다. 처음 넣을 때 준비합니다(붙이는 순서에 기대지 않음, 계획 TP-1).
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
            if (_once != null)
                CombatClipSampling.Sample(Model, _once, Mathf.Min(_onceTime, _once.length));
            else if (_idle != null)
                CombatClipSampling.Sample(Model, _idle, _idle.length > 0f ? Mathf.Repeat(_idleTime, _idle.length) : 0f);
        }
    }
}
