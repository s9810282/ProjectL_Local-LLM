using System;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 이펙트 하나를 내고 그 이펙트가 스스로 끝날 때까지 기다리는 조각입니다(기둥 파괴 연출, 기둥·플랫폼 View 설계 PP3).
    /// <see cref="CombatEffectPiece"/>와 달리 끝 = 이펙트 끝이라, 조립이 이 조각을 기다리면 그 뒤 사건(잔해 생성 등)이 이펙트가 끝난 뒤 시작합니다.
    /// 스스로 멈추지 않는 이펙트는 최대 시간에 거두고 끝납니다(검토 중간 1). 조각이 취소돼도 거둡니다.
    /// </summary>
    internal sealed class CombatEffectWaitPiece : ICombatPresentationPiece
    {
        private readonly CombatEffectWindow _effects;
        private readonly EffectType _effect;
        private readonly Pose _at;
        private readonly float _maxSeconds;
        private CombatEffectHandle _handle;
        private float _elapsed;

        internal CombatEffectWaitPiece(CombatEffectWindow effects, EffectType effect, Pose at, float maxSeconds)
        {
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            if (effect == EffectType.Empty)
                throw new ArgumentOutOfRangeException(nameof(effect), effect, "낼 이펙트가 없습니다.");
            if (!(maxSeconds > 0f)) throw new ArgumentOutOfRangeException(nameof(maxSeconds));
            _effect = effect;
            _at = at;
            _maxSeconds = maxSeconds;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            _handle = _effects.Play(_effect, _at, CombatEffectPlacement.Stay);
            _elapsed = 0f;
            IsEnded = !_handle.IsLive;
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed += deltaTime;
            if (!_handle.IsLive) { IsEnded = true; return; }
            if (_elapsed < _maxSeconds) return;
            _handle.Recall();
            IsEnded = true;
        }

        public void Cancel()
        {
            if (IsEnded) return;
            IsEnded = true;
            if (_handle.IsLive) _handle.Recall();
        }
    }
}
