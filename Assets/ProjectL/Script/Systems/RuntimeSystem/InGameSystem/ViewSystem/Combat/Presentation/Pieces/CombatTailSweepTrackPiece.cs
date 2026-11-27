using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 꼬리 휩쓸기의 꼬리 끝 각도 추적입니다(꼬리 보스 View 설계 TB13·TB14, 계획 TP-26~TP-29·TP-32). 휘두르기 시작부터 끝까지 매 프레임 꼬리 끝 지점의
    /// 회전 중심 둘레 각도를 읽어, 꼬리 끝이 지나간 각도 구간에 든 대상을 하나씩 해제합니다(그 대상의 피격·피해 숫자·밀림이 그 순간 시작).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 각도는 칸 단위 좌표(<see cref="FieldGridMapper.WorldToGrid"/>)에서 잽니다. 꼬리 끝과 대상이 같은 공간이라 필드 회전·칸 크기와 무관합니다.
    /// 지나감은 시작 각도부터 쌓은 각도(프레임마다 <see cref="Mathf.DeltaAngle"/>)의 [최소, 최대] 구간입니다. 방향(시계/반시계)은 고르지 않고 클립이 정합니다.
    /// 끝에서 되돌아오는 동작은 구간을 넓히지 않아 이미 푼 대상을 다시 풀지 않습니다(해제 입구도 같은 대상을 두 번 풀지 않음).
    /// </para>
    /// <para>
    /// 휘두르기 끝은 부르는 쪽이 <see cref="Finish"/>로 알립니다(남은 대상 모두 해제). 꼬리 끝 지점을 읽지 못하면 경고 한 번 뒤 남은 대상을 모두 풀고 끝납니다.
    /// 취소되면 대상은 풀지 않고 끝납니다(출처는 실행이 비움). 대상 목록·각도 배열은 만들 때 한 번이고 프레임마다 새로 할당하지 않습니다.
    /// 클립 채널은 조립이 빌린 것을 맥락에서 받습니다(이 조각은 빌리지 않음).
    /// </para>
    /// </remarks>
    internal sealed class CombatTailSweepTrackPiece : ICombatPresentationPiece
    {
        private readonly EntityId _unit;
        private readonly int _point;
        private readonly FieldGridMapper _mapper;
        private readonly Vector2 _pivot;
        private readonly EntityId[] _targets;
        private readonly (float Center, float Min, float Max)[] _angles;
        private readonly bool[] _released;
        private readonly Action<EntityId> _release;
        private ICombatUnitClip _clip;
        private float _previous;
        private float _swept;
        private float _min;
        private float _max;
        private int _remaining;
        private bool _finished;

        /// <param name="unit">꼬리 끝 지점을 가진 유닛(보스)입니다. 조립이 이 유닛의 클립 채널을 빌려야 합니다.</param>
        /// <param name="point">꼬리 끝 이벤트 지점 번호입니다(0 이상).</param>
        /// <param name="mapper">월드 → 칸 단위 좌표 변환입니다.</param>
        /// <param name="pivot">회전 중심입니다(칸 단위 좌표).</param>
        /// <param name="targets">대상과 그 대상의 접촉 칸 중심(칸 단위 좌표)입니다.</param>
        /// <param name="release">대상 하나를 해제하는 입구입니다(출처의 히트 대상이 아니거나 이미 풀렸으면 아무 일도 없음).</param>
        internal CombatTailSweepTrackPiece(EntityId unit, int point, FieldGridMapper mapper, Vector2 pivot,
            IReadOnlyList<(Vector2 Grid, EntityId Target)> targets, Action<EntityId> release)
        {
            if (point < 0) throw new ArgumentOutOfRangeException(nameof(point), point, "꼬리 끝 지점 번호는 0 이상이어야 합니다.");
            if (!float.IsFinite(pivot.x) || !float.IsFinite(pivot.y))
                throw new ArgumentOutOfRangeException(nameof(pivot), pivot, "회전 중심은 유한한 값이어야 합니다.");
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _release = release ?? throw new ArgumentNullException(nameof(release));
            _unit = unit;
            _point = point;
            _pivot = pivot;
            _targets = new EntityId[targets.Count];
            _angles = new (float Center, float Min, float Max)[targets.Count];
            _released = new bool[targets.Count];
            for (int i = 0; i < targets.Count; i++)
            {
                _targets[i] = targets[i].Target;
                _angles[i] = CellAngles(pivot, targets[i].Grid);
            }
        }

        public bool IsEnded { get; private set; }

        /// <summary>
        /// 회전 중심 → 그 자리의 각도(도, 칸 단위 좌표의 +X가 0, +Y가 90)입니다. 대상 각도와 꼬리 끝 각도가 이 함수 하나를 씁니다(계획 TP-26).
        /// </summary>
        internal static float AngleOf(Vector2 pivot, Vector2 grid) =>
            Mathf.Atan2(grid.y - pivot.y, grid.x - pivot.x) * Mathf.Rad2Deg;

        // 꼬리가 접촉 칸의 첫 가장자리에 닿으면 해제합니다. 중앙 기준 각도 차를 써서 ±180도를 걸친 칸도 한 구간으로 다룹니다.
        private static (float Center, float Min, float Max) CellAngles(Vector2 pivot, Vector2 middle)
        {
            float center = AngleOf(pivot, middle);
            float min = 0f;
            float max = 0f;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    Vector2 corner = middle + new Vector2(x * .5f, y * .5f);
                    float offset = Mathf.DeltaAngle(center, AngleOf(pivot, corner));
                    min = Mathf.Min(min, offset);
                    max = Mathf.Max(max, offset);
                }
            }
            return (center, min, max);
        }

        public void Begin(CombatPieceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (_finished)
            {
                IsEnded = true;
                return;
            }
            IsEnded = false;
            _remaining = _targets.Length;
            _clip = context.Clip(_unit);
            if (!TryReadAngle(out float start))
            {
                Fail();
                return;
            }
            // 접촉 칸의 구간을 시작 각도 기준으로 옮깁니다. 시작 방향에 걸친 칸은 즉시 풀립니다.
            for (int i = 0; i < _angles.Length; i++)
                _angles[i].Center = Mathf.DeltaAngle(start, _angles[i].Center);
            _previous = start;
            _swept = 0f;
            _min = 0f;
            _max = 0f;
            ReleaseSwept();
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            if (!TryReadAngle(out float now))
            {
                Fail();
                return;
            }
            _swept += Mathf.DeltaAngle(_previous, now);
            _previous = now;
            if (_swept < _min) _min = _swept;
            if (_swept > _max) _max = _swept;
            ReleaseSwept();
        }

        public void Cancel()
        {
            _finished = true;
            IsEnded = true;
        }

        /// <summary>휘두르기 끝입니다. 아직 안 풀린 대상을 모두 해제하고 끝납니다(설계 TB13 안전장치). 시작 전에 불려도 모두 풀고, 그 뒤 시작은 바로 끝납니다.</summary>
        internal void Finish()
        {
            if (_finished) return;
            _finished = true;
            ReleaseRest();
            IsEnded = true;
        }

        private bool TryReadAngle(out float angle)
        {
            angle = 0f;
            if (!_clip.TryGetEventPoint(_point, out Vector3 position, out _))
                return false;
            angle = AngleOf(_pivot, _mapper.WorldToGrid(position));
            return float.IsFinite(angle);
        }

        // 꼬리 끝 지점을 읽지 못함: 경고 한 번 뒤 남은 대상을 모두 풀고 끝납니다(설계 Q-TB19 A — 피격은 반드시 보이게).
        private void Fail()
        {
            Debug.LogWarning($"[CombatTailSweepTrackPiece] 꼬리 끝 이벤트 지점 {_point}번을 읽지 못해 남은 휩쓸기 대상을 모두 함께 맞힙니다. " +
                $"보스 프리팹의 CombatAnimationEvents Event Points와 TailBossVisual의 sweepTipPoint를 확인해 주세요. 유닛: {_unit}");
            _finished = true;
            ReleaseRest();
            IsEnded = true;
        }

        private void ReleaseSwept()
        {
            bool all = _max - _min >= 360f;
            for (int i = 0; i < _targets.Length; i++)
            {
                if (_released[i]) continue;
                var angle = _angles[i];
                float low = angle.Center + angle.Min;
                float high = angle.Center + angle.Max;
                if (all || Overlaps(low, high) || Overlaps(low + 360f, high + 360f) || Overlaps(low - 360f, high - 360f))
                    ReleaseAt(i);
            }
            if (_remaining == 0)
            {
                _finished = true;
                IsEnded = true;
            }
        }

        private bool Overlaps(float low, float high) => low <= _max && high >= _min;

        private void ReleaseRest()
        {
            for (int i = 0; i < _targets.Length; i++)
                if (!_released[i]) ReleaseAt(i);
        }

        private void ReleaseAt(int index)
        {
            _released[index] = true;
            _remaining--;
            _release(_targets[index]);
        }
    }
}
