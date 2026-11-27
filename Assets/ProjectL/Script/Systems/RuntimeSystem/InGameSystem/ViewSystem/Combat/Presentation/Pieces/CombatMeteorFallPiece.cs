using System;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 운석 낙하 이펙트 하나를 내고 땅에 닿는 순간까지 기다리는 조각입니다(메테오 View 설계 MT3 2판). 떨어짐·꼬리는 이펙트 프리팹이 모두 그리고,
    /// 이 조각의 끝(<see cref="CombatPieceSignal.End"/>) = 착지 순간이라 조립이 충돌 큐·소리·불길을 이 끝 신호에 잇습니다.
    /// </summary>
    /// <remarks>
    /// 착지 순간은 고정 지연입니다. Meteo.prefab의 꼬리(불·연기)는 반복 재생이라 스스로 끝나지 않아 "이펙트 끝"을 착지로 쓸 수 없습니다.
    /// 끝나거나 취소되면 이펙트를 거둬(방출 멈춤) 남은 꼬리가 자연스럽게 사그라듭니다.
    /// </remarks>
    internal sealed class CombatMeteorFallPiece : ICombatPresentationPiece
    {
        private readonly CombatEffectWindow _effects;
        private readonly EffectType _effect;
        private readonly Pose _at;
        private readonly float _seconds;
        private CombatEffectHandle _handle;
        private bool _playing;
        private float _elapsed;

        internal CombatMeteorFallPiece(CombatEffectWindow effects, EffectType effect, Pose at, float seconds)
        {
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            if (!(seconds > 0f)) throw new ArgumentOutOfRangeException(nameof(seconds));
            _effect = effect;
            _at = at;
            _seconds = seconds;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            _elapsed = 0f;
            IsEnded = false;
            _handle = _effects.Play(_effect, _at, CombatEffectPlacement.Stay.AsHeld());
            _playing = true;
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed += Mathf.Max(0f, deltaTime);
            if (_elapsed >= _seconds)
                Finish();
        }

        public void Cancel() => Finish();

        private void Finish()
        {
            IsEnded = true;
            if (!_playing) return;
            _playing = false;
            _handle.Recall();
        }
    }
}
