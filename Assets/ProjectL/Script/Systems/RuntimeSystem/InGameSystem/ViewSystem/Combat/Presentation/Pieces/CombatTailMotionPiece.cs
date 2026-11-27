using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 꼬리를 솟게 하거나 가라앉히는 시간 조각입니다(꼬리 보스 View 계획 Tc.2·TP-38). 꼬리 표시의 솟은 정도(솟아 뚫기 클립의 정규 시각, 0 = 첫 프레임, 1 = 다 솟음)를
    /// 시간에 따라 옮기고, 가라앉기는 끝나면 꼬리를 거둡니다. 가라앉기는 같은 시간 동안 꼬리를 칸 아래로 곧게 내립니다(회수 깊이, 설계 TB20·계획 TP-56).
    /// 취소되면 끝 상태로 바로 둡니다(결과 끝 <c>Render</c>가 표시 사실로 다시 맞춤).
    /// </summary>
    internal sealed class CombatTailMotionPiece : ICombatPresentationPiece
    {
        private readonly ICombatTailBossField _field;
        private readonly float _from;
        private readonly float _to;
        private readonly float _seconds;
        private readonly float _depth;
        private float _elapsed;
        private bool _began;

        /// <summary>솟기입니다. 0에서 1로 갑니다. 꼬리는 처리기가 칸에 0으로 둔 뒤 이 조각을 시작합니다.</summary>
        internal static CombatTailMotionPiece Rise(ICombatTailBossField field, float seconds) => new(field, 0f, 1f, seconds, 0f);

        /// <summary>가라앉기입니다. 1에서 0으로 가며 같은 시간 동안 <paramref name="depth"/>(월드 단위, 0 이상)만큼 내려가고, 끝나면 꼬리를 거둡니다.</summary>
        internal static CombatTailMotionPiece Sink(ICombatTailBossField field, float seconds, float depth) => new(field, 1f, 0f, seconds, depth);

        private CombatTailMotionPiece(ICombatTailBossField field, float from, float to, float seconds, float depth)
        {
            if (!float.IsFinite(seconds) || seconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "꼬리 움직임 시간은 유한한 양수여야 합니다.");
            if (!float.IsFinite(depth) || depth < 0f)
                throw new ArgumentOutOfRangeException(nameof(depth), depth, "꼬리 회수 깊이는 0 이상의 유한한 값이어야 합니다.");
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _from = from;
            _to = to;
            _seconds = seconds;
            _depth = depth;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            _began = true;
            _elapsed = 0f;
            _field.SetTailRaise(_from);
            _field.SetTailLower(0f);
        }

        public void Tick(float deltaTime)
        {
            if (!_began || IsEnded) return;
            _elapsed += Math.Max(0f, deltaTime);
            float t = Mathf.Clamp01(_elapsed / _seconds);
            // 솟은 정도는 솟아 뚫기 클립의 정규 시각이라(꼬리 보스 View 설계 TB17, 계획 TP-35·TP-38) 곡선 없이 시간 그대로 옮깁니다.
            // 솟기는 클립 정방향, 가라앉기는 끝에서 처음으로(역재생)입니다. 내려가기도 같은 진행 비율입니다(설계 Q-TB28 A).
            _field.SetTailRaise(Mathf.Lerp(_from, _to, t));
            if (_depth > 0f)
                _field.SetTailLower(_depth * t);
            if (t >= 1f)
                Finish();
        }

        public void Cancel()
        {
            if (!_began || IsEnded) return;
            Finish();
        }

        private void Finish()
        {
            IsEnded = true;
            if (_to <= 0f)
                _field.HideTail();
            else
                _field.SetTailRaise(_to);
        }
    }
}
