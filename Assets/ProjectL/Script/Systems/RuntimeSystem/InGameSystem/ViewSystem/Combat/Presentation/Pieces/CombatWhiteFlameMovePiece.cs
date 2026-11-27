using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 백염 불꽃을 2칸 미끄러뜨리는 조각입니다(백염 View 설계 WF4, 계획 TP-9). 천천히 출발해 천천히 멈춥니다(하붑 구름과 같은 곡선).
    /// 어느 불꽃이 어디로 가는지는 표시가 알고(<see cref="ICombatWhiteFlameField.BeginMove"/>는 처리기가 부름), 끝나면 표시가 끝 모습(쿨다운이 끝난 불꽃은 흰색)과 미뤄 둔 예고를 맞춥니다.
    /// 화면 표시일 뿐이라 지나가는 칸·유닛에 아무 판정도 만들지 않습니다. 쓸기 접촉의 큐·대상 기다림은 처리기가 <see cref="ContactSeconds"/>로 같은 시간 축에 맞춥니다.
    /// </summary>
    internal sealed class CombatWhiteFlameMovePiece : ICombatPresentationPiece
    {
        private readonly ICombatWhiteFlameField _field;
        private readonly int _move;
        private readonly float _seconds;
        private float _elapsed;

        /// <param name="move">표시가 <see cref="ICombatWhiteFlameField.BeginMove"/>에서 준 이동 번호입니다.</param>
        internal CombatWhiteFlameMovePiece(ICombatWhiteFlameField field, int move, float seconds)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            if (!(seconds > 0f)) throw new ArgumentOutOfRangeException(nameof(seconds));
            _move = move;
            _seconds = seconds;
        }

        /// <summary>
        /// 불꽃이 칸에 닿는 시각(이동 시작부터 초)입니다(계획 TP-10). 진행 곡선(<see cref="Progress"/>)이 가운데에서 대칭이라 가운데 칸은 절반, 도착 칸은 끝입니다.
        /// 곡선과 접촉 시각을 함께 바꾸도록 이 조각 한 곳에 둡니다(묶음 끝 검토 L1).
        /// </summary>
        internal static float ContactSeconds(float seconds, bool destination) => destination ? seconds : seconds * .5f;

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            _elapsed = 0f;
            IsEnded = false;
        }

        public void Tick(float deltaTime)
        {
            if (IsEnded) return;
            _elapsed = Mathf.Min(_elapsed + deltaTime, _seconds);
            _field.TickMove(_move, Progress(_elapsed / _seconds));
            if (_elapsed < _seconds) return;
            IsEnded = true;
            _field.EndMove(_move);
        }

        // 취소되면 도착 자리·끝 모습으로 맞춥니다. 결과 끝 그리기·다음 이동이 먼저 이 이동을 버렸으면 표시가 아무것도 하지 않습니다.
        public void Cancel()
        {
            if (IsEnded) return;
            IsEnded = true;
            _field.TickMove(_move, 1f);
            _field.EndMove(_move);
        }

        // 진행 곡선입니다. 천천히 출발해 천천히 멈추고, 가운데(0.5)에서 대칭입니다.
        private static float Progress(float time) => Mathf.SmoothStep(0f, 1f, time);
    }
}
