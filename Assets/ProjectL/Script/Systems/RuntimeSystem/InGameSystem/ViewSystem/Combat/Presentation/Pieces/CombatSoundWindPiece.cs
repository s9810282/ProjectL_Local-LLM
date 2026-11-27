using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 1장 보스 음파 바람 하나입니다(1장 보스 계획 §5.19 — 2026-11-23 사용자 "투사체", 결정: 이펙트를 열 따라 옮김 · 바람이 닿을 때 피격).
    /// 시작에 확성기 자리에서 이펙트를 내고, 일정 빠르기로 끝 자리까지 옮기며, 지나가는 접촉 진행률마다 그 대상을 해제합니다(피해·피격·밀림이 그 순간).
    /// 끝에 닿으면 남은 접촉을 해제하고 방출만 멈춰(꼬리가 자연스럽게 사라짐) 끝납니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 시작하는 순간 타격 신호(<see cref="CombatPieceSignal.Hit"/>)를 한 번 냅니다. 음파의 "떠나는 순간"이라 카메라 흔들림·보스 공격 소리 줄의 FirstHit이 여기에 붙습니다.
    /// 출발 자리(진행률 0)에 있는 대상은 그 신호보다 먼저 해제합니다(해제 뒤 신호 순서, <c>CombatHitMoment.ReleaseThenSignal</c>과 같음).
    /// </para>
    /// <para>
    /// 이펙트는 창구(<see cref="CombatEffectWindow"/>)가 따라가지 않는 받침에 내고(부르는 쪽이 거둠), 이 조각이 손잡이로 받침을 옮깁니다
    /// (<see cref="CombatEffectHandle.MoveTo"/>, 백염·하붑과 같은 길). 받침은 낸 자리의 표면에 놓이므로 출발 표면 + 이동한 만큼으로 옮겨 높이를 지킵니다.
    /// 취소되면 대상은 풀지 않고(출처는 실행이 비움) 이펙트만 거둡니다. 이펙트가 남아 있다가 결과 재생 취소·해제 때 창구가 모두 지웁니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatSoundWindPiece : ICombatPresentationPiece
    {
        private readonly CombatEffectWindow _effects;
        private readonly EffectType _effect;
        private readonly Pose _start;
        private readonly Vector3 _end;
        private readonly float _seconds;
        private readonly IReadOnlyList<(float Progress, EntityId Target)> _contacts;
        private readonly Action<EntityId> _release;
        private CombatEffectHandle _handle;
        private Vector3 _anchorStart;
        private float _elapsed;
        private int _next;

        /// <param name="start">바람이 나오는 자리입니다(확성기 자리 + 보정). 회전이 이펙트의 방향입니다.</param>
        /// <param name="end">바람이 닿는 끝 자리입니다(월드). 출발 자리와 같으면 시작에 바로 끝납니다.</param>
        /// <param name="speed">빠르기입니다(월드 단위/초, 0보다 큼).</param>
        /// <param name="contacts">지나가며 닿는 대상과 그 진행률(0~1, 오름차순)입니다. 진행률 0은 출발 순간입니다.</param>
        /// <param name="release">대상 하나를 해제하는 입구입니다(출처의 히트 대상이 아니거나 이미 풀렸으면 아무 일도 없음).</param>
        internal CombatSoundWindPiece(CombatEffectWindow effects, EffectType effect, Pose start, Vector3 end, float speed,
            IReadOnlyList<(float Progress, EntityId Target)> contacts, Action<EntityId> release)
        {
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            if (!CombatPresentationEffectRules.IsPlayable(effect))
                throw new ArgumentOutOfRangeException(nameof(effect), effect, CombatPresentationEffectRules.PlayableRule);
            if (!float.IsFinite(speed) || speed <= 0f) throw new ArgumentOutOfRangeException(nameof(speed), speed, "빠르기는 유한한 양수여야 합니다.");
            _contacts = contacts ?? throw new ArgumentNullException(nameof(contacts));
            for (int i = 0; i < contacts.Count; i++)
            {
                float progress = contacts[i].Progress;
                if (!float.IsFinite(progress) || progress < 0f || progress > 1f)
                    throw new ArgumentOutOfRangeException(nameof(contacts), progress, "접촉 진행률은 0~1이어야 합니다.");
                if (i > 0 && progress < contacts[i - 1].Progress)
                    throw new ArgumentException("접촉 진행률은 오름차순이어야 합니다.", nameof(contacts));
            }
            _release = release ?? throw new ArgumentNullException(nameof(release));
            _effect = effect;
            _start = start;
            _end = end;
            _seconds = Vector3.Distance(start.position, end) / speed;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            IsEnded = false;
            _elapsed = 0f;
            _next = 0;
            _anchorStart = _effects.SurfaceOf(_start.position);
            _handle = _effects.Play(_effect, _start, CombatEffectPlacement.Stay.AsHeld());
            ReleaseUpTo(0f);
            context.SignalCallback(CombatPieceSignal.Hit)();
            if (_seconds <= 0f)
                Arrive();
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed = Mathf.Min(_elapsed + deltaTime, _seconds);
            float progress = _elapsed / _seconds;
            _handle.MoveTo(_anchorStart + (Vector3.Lerp(_start.position, _end, progress) - _start.position));
            ReleaseUpTo(progress);
            if (_elapsed >= _seconds)
                Arrive();
        }

        public void Cancel()
        {
            if (IsEnded) return;
            IsEnded = true;
            _handle.Recall();
        }

        // 끝 자리에 닿음: 남은 접촉을 모두 풀고 방출만 멈춥니다(꼬리는 수명대로 사라짐).
        private void Arrive()
        {
            _handle.MoveTo(_anchorStart + (_end - _start.position));
            ReleaseUpTo(1f);
            IsEnded = true;
            _handle.Recall();
        }

        private void ReleaseUpTo(float progress)
        {
            while (_next < _contacts.Count && _contacts[_next].Progress <= progress)
                _release(_contacts[_next++].Target);
        }
    }
}
