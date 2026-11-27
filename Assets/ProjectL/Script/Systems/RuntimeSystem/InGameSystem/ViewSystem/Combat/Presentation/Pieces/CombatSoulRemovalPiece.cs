using System;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>수집한 불꽃은 수집자에게, 만료한 불꽃은 제자리에서 줄인 뒤 반환한다.</summary>
    internal sealed class CombatSoulRemovalPiece : ICombatPresentationPiece
    {
        private readonly Vector3 _start;
        private readonly Vector3 _target;
        private readonly Vector3 _scale;
        private readonly float _seconds;
        private readonly Action<CombatSoulRemovalPiece> _release;
        private float _elapsed;

        internal CombatSoulRemovalPiece(Transform body, Vector3 target, float seconds, Action<CombatSoulRemovalPiece> release)
        {
            Body = body != null ? body : throw new ArgumentNullException(nameof(body));
            _start = body.position;
            _scale = body.localScale;
            _target = target;
            _seconds = seconds > 0f ? seconds : throw new ArgumentOutOfRangeException(nameof(seconds));
            _release = release ?? throw new ArgumentNullException(nameof(release));
        }

        internal Transform Body { get; }
        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context) { }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed = Mathf.Min(_seconds, _elapsed + deltaTime);
            float progress = _elapsed / _seconds;
            Body.position = Vector3.Lerp(_start, _target, progress);
            Body.localScale = _scale * (1f - progress);
            if (_elapsed >= _seconds) Cancel();
        }

        public void Cancel()
        {
            if (IsEnded) return;
            IsEnded = true;
            _release(this);
        }
    }
}
