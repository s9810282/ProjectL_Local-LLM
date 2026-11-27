using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 1장 보스 확성기 하나의 공격 클립을 조각 시계로 재생하는 조각입니다(1장 보스 설계 §7 SW14, 계획 §4.1 Tc.1).
    /// 신호: 시작(<see cref="CombatPieceSignal.ClipStart"/>)·쏘는 순간(기준 이벤트 신호, 클립 표식 <c>ClipEvent</c>)이고, 끝 = 클립 끝 표식입니다.
    /// </summary>
    /// <remarks>
    /// 확성기는 유닛이 아니라 유닛 클립 채널을 빌리지 않습니다. 시각은 확성기 부품에 직접 넣습니다(<see cref="FieldStage1BossSpeaker.BeginDriven"/>).
    /// 끝나거나 취소되면 확성기는 Idle 처음으로 돌아갑니다. 확성기가 지워졌으면 신호만 내고 바로 끝나, 음파 피격이 멈추지 않습니다.
    /// </remarks>
    internal sealed class CombatSpeakerClipPiece : ICombatPresentationPiece
    {
        private readonly FieldStage1BossSpeaker _speaker;
        private readonly AnimationClip _clip;
        private readonly CombatClipTimings _timings;
        private Action _startSignal;
        private Action _fireSignal;
        private float _elapsed;
        private bool _started;
        private bool _fired;

        /// <param name="timings">클립 표식에서 읽은 시각입니다(값 표 <c>SpeakerAttackTimings</c>).</param>
        internal CombatSpeakerClipPiece(FieldStage1BossSpeaker speaker, AnimationClip clip, CombatClipTimings timings)
        {
            _speaker = speaker != null ? speaker : throw new ArgumentNullException(nameof(speaker));
            _clip = clip != null ? clip : throw new ArgumentNullException(nameof(clip));
            _timings = timings ?? throw new ArgumentNullException(nameof(timings));
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            _startSignal = context.SignalCallback(CombatPieceSignal.ClipStart);
            _fireSignal = context.SignalCallback(CombatClipEventSignals.SignalOf(CombatClipEventIds.Primary));
            _elapsed = 0f;
            _started = false;
            _fired = false;
            IsEnded = false;
            if (_speaker != null)
                _speaker.BeginDriven(_clip);
            Advance(0f);
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            Advance(deltaTime);
        }

        public void Cancel()
        {
            if (IsEnded) return;
            IsEnded = true;
            if (_speaker != null)
                _speaker.EndDriven();
        }

        private void Advance(float deltaTime)
        {
            float end = _timings.EndTime;
            _elapsed = Mathf.Min(_elapsed + deltaTime, end);
            if (_speaker != null)
                _speaker.SetDrivenTime(_elapsed);
            if (!_started && _elapsed >= _timings.StartTime)
            {
                _started = true;
                _startSignal();
            }
            if (!_fired && _elapsed >= _timings.EventTime)
            {
                _fired = true;
                _fireSignal();
            }
            if (IsEnded || _elapsed < end)
                return;
            IsEnded = true;
            if (_speaker != null)
                _speaker.EndDriven();
        }
    }
}
