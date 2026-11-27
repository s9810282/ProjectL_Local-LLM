using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 이동 플랫폼 한 칸 프레임입니다(기둥·플랫폼 View 설계 PP5). 플랫폼 몸과 탑승자 몸을 같은 시간·같은 곡선으로 함께 미끄러뜨립니다.
    /// 탑승자 자세는 실행이 빌린 자세 대여(맥락)로 옮기고, 끝 자세는 도착 사실의 서 있는 자세라서 호출자가 사실을 반영해 그려도 튀지 않습니다.
    /// 화면 표시일 뿐이라 지나가는 칸·유닛에 아무 판정도 만들지 않습니다.
    /// </summary>
    internal sealed class CombatPlatformFramePiece : ICombatPresentationPiece
    {
        internal readonly struct Rider
        {
            internal Rider(EntityId unit, Pose from, Pose to)
            {
                Unit = unit;
                From = from;
                To = to;
            }

            internal EntityId Unit { get; }
            internal Pose From { get; }
            internal Pose To { get; }
        }

        private readonly ICombatPlatformField _field;
        private readonly MovingPlatformFact _from;
        private readonly MovingPlatformFact _to;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly IReadOnlyList<Rider> _riders;
        private readonly float _seconds;
        private ICombatUnitPose[] _poses;
        private float _elapsed;

        internal CombatPlatformFramePiece(ICombatPlatformField field, MovingPlatformFact from, MovingPlatformFact to,
            Func<FieldGridMapper> mapper, IReadOnlyList<Rider> riders, float seconds)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _from = from ?? throw new ArgumentNullException(nameof(from));
            _to = to ?? throw new ArgumentNullException(nameof(to));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _riders = riders ?? throw new ArgumentNullException(nameof(riders));
            if (!(seconds > 0f)) throw new ArgumentOutOfRangeException(nameof(seconds));
            _seconds = seconds;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            _poses = new ICombatUnitPose[_riders.Count];
            for (int i = 0; i < _riders.Count; i++)
                _poses[i] = context.Pose(_riders[i].Unit);
            _field.BeginFrame(_from, _to, _mapper());
            _elapsed = 0f;
            IsEnded = false;
            Apply(0f);
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed = Mathf.Min(_elapsed + deltaTime, _seconds);
            // 칸마다 멈춰 보이지 않게 일정한 속도로 옮깁니다(2026-11-19 사용자 "칸마다 끊김 제거"). 다음 칸 프레임이 같은 속도로 이어집니다.
            Apply(_elapsed / _seconds);
            IsEnded = _elapsed >= _seconds;
        }

        public void Cancel()
        {
            if (IsEnded) return;
            IsEnded = true;
            _field.TickFrame(1f);
            _poses = null;
        }

        private void Apply(float progress)
        {
            _field.TickFrame(progress);
            if (_poses == null) return;
            for (int i = 0; i < _poses.Length; i++)
            {
                Rider rider = _riders[i];
                _poses[i]?.ApplyPose(Vector3.LerpUnclamped(rider.From.position, rider.To.position, progress), rider.From.rotation);
            }
        }
    }
}
