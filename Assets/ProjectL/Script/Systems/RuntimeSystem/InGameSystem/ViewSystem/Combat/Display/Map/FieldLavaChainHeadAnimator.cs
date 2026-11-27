using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 용암 사슬 머리의 생동감입니다. 멈춰 있는 동안에는 숨 쉬듯 위아래로 오르내리고, 앞으로 뻗는 동안에는 진행 축을 따라 드릴처럼 돕니다.
    /// 머리 외형(<c>HeadMesh</c>)만 움직이고, 몸통의 기준이 되는 머리 좌표(<c>Head</c>)와 사슬 위치·방향은 건드리지 않습니다.
    /// </summary>
    /// <remarks>
    /// 대기 머리는 결과 재생이 끝난 뒤(플레이어 차례)에도 움직여야 해서 재생 Tick이 아니라 Unity 프레임 콜백을 씁니다(토네이도 화살촉 점등과 같은 까닭).
    /// 사슬이 움직이는지·앞으로 뻗었는지는 <see cref="FieldLavaChainMotion"/>에서 읽기만 합니다. <see cref="FieldLavaChainPresenter"/>가 마커에 붙이고 마커와 함께 없어집니다.
    /// </remarks>
    public sealed class FieldLavaChainHeadAnimator : MonoBehaviour
    {
        private const float FullTurn = 360f;
        // 뻗기가 끝나면 이 비율의 속도까지 감속하며 한 바퀴 단위의 원래 자세까지 돌고 섭니다(0이면 그 자리에서 서 버림).
        private const float SettleSpeedRatio = .25f;

        private Transform _up;
        private Transform _space;
        private Transform _visual;
        private Vector3 _pivot;
        private float _bobHeight;
        private float _bobSeconds;
        private float _drillSpeed;
        private float _blendSeconds;
        private float _bobTime;
        private float _bobWeight = 1f;
        private float _angle;
        private float _spinSpeed;
        private float _kickDistance;
        private float _kickSeconds;
        // 스냅 튕김이 시작된 뒤 지난 시간입니다. 음수면 튕기는 중이 아닙니다.
        private float _kickTime = -1f;
        private FieldLavaChainMotion _motion;

        /// <param name="up">위 방향의 기준입니다(필드 루트).</param>
        /// <param name="space">몸통과 공유하는 머리 좌표입니다. 이 좌표의 Z축이 사슬 진행 축입니다.</param>
        /// <param name="visual">움직일 머리 외형입니다. <paramref name="space"/>의 자식입니다.</param>
        /// <param name="pivot">진행 축이 지나는 머리 좌표 위의 점입니다(머리 메시 가운데의 X·Y).</param>
        internal void Configure(Transform up, Transform space, Transform visual, Vector3 pivot, LavaChainVisualData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            _up = up != null ? up : throw new ArgumentNullException(nameof(up));
            _space = space != null ? space : throw new ArgumentNullException(nameof(space));
            _visual = visual != null ? visual : throw new ArgumentNullException(nameof(visual));
            _pivot = new Vector3(pivot.x, pivot.y, 0f);
            _bobHeight = settings.IdleBobHeight;
            _bobSeconds = settings.IdleBobSeconds;
            _drillSpeed = settings.DrillDegreesPerSecond;
            _blendSeconds = settings.HeadMotionBlendSeconds;
            _kickDistance = settings.RetractFeel.SnapKickDistance;
            _kickSeconds = settings.RetractFeel.SnapKickSeconds;
        }

        /// <summary>마지막 고리가 머리로 들어간 순간입니다. 머리가 진행 방향으로 툭 튕겼다가 몇 번 흔들리며 제자리로 돌아옵니다.</summary>
        internal void Kick()
        {
            if (_kickDistance > 0f) _kickTime = 0f;
        }

        /// <summary>지금 재생 중인 사슬 움직임입니다. 없으면(null) 멈춰 있는 머리입니다.</summary>
        internal FieldLavaChainMotion Motion
        {
            set => _motion = value;
        }

        private void Update()
        {
            if (_visual == null) return;
            Advance(Time.deltaTime);
        }

        private void Advance(float deltaTime)
        {
            bool moving = _motion != null && !_motion.Closed;
            // 머리는 접촉 사이·뻗은 채 멈춤에도 움직임 안에 있지만, 앞으로 나아가거나 뻗기 전 제자리 회전 중인 프레임에만 드릴로 돌고,
            // 회수 중에는 사슬을 감아들이듯 반대로 돕니다.
            int recent = Time.frameCount - 1;
            float target = !moving ? 0f
                : _motion.DrillFrame >= recent ? _drillSpeed
                : _motion.WindFrame >= recent ? -_drillSpeed
                : 0f;
            float blend = deltaTime / _blendSeconds;

            _bobWeight = Mathf.MoveTowards(_bobWeight, moving ? 0f : 1f, blend);
            _bobTime = (_bobTime + deltaTime) % _bobSeconds;
            AdvanceSpin(target, deltaTime, blend);

            Quaternion spin = Quaternion.AngleAxis(_angle, Vector3.forward);
            float lift = _bobHeight * _bobWeight * Mathf.Sin(_bobTime / _bobSeconds * (2f * Mathf.PI));
            // 위아래·튕김은 필드·마커 기준이라 머리 좌표의 회전·배율을 거쳐 바꿉니다.
            Vector3 world = _up.up * lift + _space.parent.forward * AdvanceKick(deltaTime);
            Vector3 offset = world == Vector3.zero ? Vector3.zero : _space.InverseTransformVector(world);
            _visual.SetLocalPositionAndRotation(_pivot - (spin * _pivot) + offset, spin);
        }

        // 진행 방향(마커 앞)으로 밀려난 거리입니다. 빠르게 튀어 나갔다가 줄어드는 흔들림으로 제자리에 섭니다(끝에서 정확히 0).
        private float AdvanceKick(float deltaTime)
        {
            if (_kickTime < 0f) return 0f;
            _kickTime += deltaTime;
            float x = _kickTime / _kickSeconds;
            if (x >= 1f)
            {
                _kickTime = -1f;
                return 0f;
            }
            return _kickDistance * Mathf.Exp(-4f * x) * Mathf.Sin(3f * Mathf.PI * x);
        }

        private void AdvanceSpin(float target, float deltaTime, float blend)
        {
            float acceleration = _drillSpeed * blend;
            if (target != 0f)
            {
                _spinSpeed = Mathf.MoveTowards(_spinSpeed, target, acceleration);
                _angle = Mathf.Repeat(_angle + _spinSpeed * deltaTime, FullTurn);
                return;
            }
            if (_angle == 0f)
            {
                _spinSpeed = 0f;
                return;
            }
            // 돌던 방향 그대로 감속하며 한 바퀴 단위의 원래 자세(0도)까지 돌고 섭니다.
            float direction = _spinSpeed < 0f ? -1f : 1f;
            _spinSpeed = Mathf.MoveTowards(_spinSpeed, direction * _drillSpeed * SettleSpeedRatio, acceleration);
            float next = _angle + _spinSpeed * deltaTime;
            if (direction > 0f ? next >= FullTurn : next <= 0f)
            {
                _angle = 0f;
                _spinSpeed = 0f;
            }
            else
            {
                _angle = next;
            }
        }
    }
}
