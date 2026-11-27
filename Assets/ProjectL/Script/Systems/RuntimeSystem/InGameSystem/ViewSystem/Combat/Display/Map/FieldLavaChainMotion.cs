using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>한 발동 동안 접촉 사이에도 유지하는 머리·몸통의 위치입니다. 거리는 실제 보드 표면의 월드 경로를 따릅니다.</summary>
    internal sealed class FieldLavaChainMotion
    {
        private const float CoolingSeconds = .22f;
        private float _heatProgress;
        private readonly Transform _head;
        private readonly FieldLavaChainBody _body;
        private readonly Vector3[] _points;
        private readonly float[] _distances;
        private readonly int _last;
        private readonly Vector3 _lift;
        private readonly Action _onSnap;
        private int _count;
        private int _lastContactIndex;

        /// <param name="onSnap">회수가 끝나 마지막 고리가 머리로 들어가는 순간 한 번 부릅니다(취소로 닫힐 때는 부르지 않음).</param>
        internal FieldLavaChainMotion(CombatLavaChainEvent chain, FieldGridMapper mapper, Vector3 lift,
            Transform head, FieldLavaChainBody body, Action onSnap = null)
        {
            Chain = chain;
            _head = head;
            _body = body;
            _onSnap = onSnap;
            _lift = lift;
            _count = chain.HeadPath.Count;
            _last = _count - 1;
            // 성공 경로 뒤 한 자리는 진입이 막힌 칸과의 접촉에만 씁니다.
            _points = new Vector3[_count + 1];
            _distances = new float[_count + 1];
            for (int i = 0; i < _count; i++)
                SetPoint(i, mapper.CellSurfaceToWorld(chain.HeadPath[i]) + lift);
        }

        internal CombatLavaChainEvent Chain { get; }
        internal float HeadDistance { get; private set; }
        internal float FinalDistance => _distances[_last];
        internal bool Closed { get; private set; }

        /// <summary>머리가 마지막으로 드릴처럼 돌아야 했던 프레임 번호입니다(앞으로 나아갔거나 뻗기 전 제자리 회전). 머리 회전 연출이 읽습니다.</summary>
        internal int DrillFrame { get; private set; } = int.MinValue;

        /// <summary>이번 프레임에 머리가 제자리에서 돌게 합니다(뻗기 전 대기). 위치는 바꾸지 않습니다.</summary>
        internal void MarkDrilling() => DrillFrame = Time.frameCount;

        /// <summary>머리가 마지막으로 사슬을 감아들인 프레임 번호입니다(회수 중, 드릴과 반대로 돎). 머리 회전 연출이 읽습니다.</summary>
        internal int WindFrame { get; private set; } = int.MinValue;

        /// <summary>이번 프레임에 머리가 사슬을 감아들이며 반대로 돌게 합니다.</summary>
        internal void MarkWinding() => WindFrame = Time.frameCount;

        internal float ContactDistance(CombatLavaChainContactEvent contact, FieldGridMapper mapper, CombatBody? recipient, float tipOffset)
        {
            if (contact.PathIndex == _lastContactIndex) return HeadDistance;
            _lastContactIndex = contact.PathIndex;
            bool blocked = contact.PathIndex > _last;
            int end = blocked ? _last + 1 : contact.PathIndex;
            if (blocked)
            {
                SetPoint(end, mapper.CellSurfaceToWorld(contact.ContactCell) + _lift);
                _count = end + 1;
            }
            else if (Chain.HeadPath[end] != contact.ContactCell)
            {
                throw new InvalidOperationException("[FieldLavaChainMotion] 접촉 칸과 사슬 경로가 일치하지 않습니다.");
            }

            // 외형 접촉은 시각만 정합니다. 몸을 못 찾거나 궤적 밖이면 성공 칸의 중심 또는 막힌 칸의 앞 경계를 씁니다.
            if (recipient is CombatBody body)
            {
                int cursor = Array.BinarySearch(_distances, 0, _count, HeadDistance);
                int firstSegment = cursor >= 0 ? cursor + 1 : ~cursor;
                for (int i = firstSegment; i <= end; i++)
                {
                    float startDistance = Mathf.Max(HeadDistance, _distances[i - 1]);
                    if (startDistance >= _distances[i]) continue;
                    Vector3 start = mapper.WorldToLocal(PointAt(startDistance));
                    Vector3 finish = mapper.WorldToLocal(_points[i]);
                    Vector3 tip = (finish - start).normalized * tipOffset;
                    if (CombatContactGeometry.TrySegmentContact(CombatBody.Flatten(start + tip), CombatBody.Flatten(finish + tip),
                        Vector2.zero, body, out float touch))
                        return Mathf.Lerp(startDistance, _distances[i], touch);
                }
            }
            return blocked ? Mathf.Lerp(_distances[end - 1], _distances[end], 0.5f) : _distances[end];
        }

        private void SetPoint(int index, Vector3 point)
        {
            _points[index] = point;
            if (index > 0)
                _distances[index] = _distances[index - 1] + Vector3.Distance(_points[index - 1], point);
        }

        // 중간 접촉은 같은 발사에 속하므로 가열 진행률을 이어받습니다.
        internal void PoseFlight(float distance, float target)
        {
            float progress = Mathf.InverseLerp(0f, Mathf.Max(FinalDistance, target), distance);
            _heatProgress = Mathf.Max(_heatProgress, progress);
            Pose(distance, 0f, 1f);
        }

        internal void PoseArrived(float distance, float tail, float sinceArrival, FieldLavaChainSway sway = default, float thrust = 0f)
        {
            _heatProgress = 1f;
            float remaining = 1f - Mathf.SmoothStep(0f, 1f, sinceArrival / CoolingSeconds);
            Pose(distance, tail, remaining, sway, thrust);
        }

        /// <param name="sway">몸통이 곧은 줄에서 벗어나는 세기입니다(뻗은 채 멈춘 동안의 떨림, 회수 중의 채찍). 기본값이면 곧은 줄입니다.</param>
        /// <param name="thrust">
        /// 머리 외형이 경로 위 자리보다 진행 방향으로 더 나아간 거리입니다(월드 단위, 벽에 박힌 모습).
        /// 보이는 자리만 옮기고 <see cref="HeadDistance"/>·접촉 계산은 그대로입니다. 몸통은 머리에 붙어 그만큼 따라 늘어납니다.
        /// </param>
        private void Pose(float headDistance, float tailDistance, float remainingHeat, FieldLavaChainSway sway = default, float thrust = 0f)
        {
            if (headDistance > HeadDistance) MarkDrilling();
            HeadDistance = headDistance;
            _body.SetHeadHeat(FieldLavaChainBody.HeatAt(_heatProgress, 0f, remainingHeat));
            Vector3 head = PointAt(headDistance);
            Vector3 tail = PointAt(tailDistance);
            Vector3 span = head - tail;
            Vector3 direction = _head.parent.InverseTransformVector(span);
            if (direction.sqrMagnitude > 0.00000001f)
            {
                // 박힘은 사슬이 뻗은 방향으로만 더합니다. 방향을 알 수 없으면(길이 0) 더하지 않습니다.
                _head.position = thrust == 0f ? head : head + span.normalized * thrust;
                _head.localRotation = Quaternion.LookRotation(direction, Vector3.up);
                _body.ShowTo(tail, _points[0], sway, _heatProgress, remainingHeat);
            }
            else
            {
                _head.position = head;
                _body.Hide();
            }
        }

        private Vector3 PointAt(float distance)
        {
            if (distance >= _distances[_count - 1]) return _points[_count - 1];
            int index = Array.BinarySearch(_distances, 0, _count, distance);
            if (index >= 0) return _points[index];
            int end = ~index;
            float t = Mathf.InverseLerp(_distances[end - 1], _distances[end], distance);
            return Vector3.Lerp(_points[end - 1], _points[end], t);
        }

        /// <summary>회수를 마칩니다. 마지막 고리가 머리로 들어가는 순간의 연출을 알린 뒤 닫습니다.</summary>
        internal void Snap()
        {
            if (Closed) return;
            Close();
            _onSnap?.Invoke();
        }

        internal void Close()
        {
            if (Closed) return;
            Closed = true;
            if (_head == null) return;
            _body.SetHeadHeat(0f);
            _body.Hide();
            _head.position = _points[_last];
            Vector3 facing = _last > 0
                ? _head.parent.InverseTransformVector(_points[_last] - _points[_last - 1])
                : _head.localRotation * Vector3.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0f)
                _head.localRotation = Quaternion.LookRotation(facing, Vector3.up);
        }
    }
}
