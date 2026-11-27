using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 시작하는 순간 한 번 일을 하고 바로 끝나는 시간 없는 조각입니다. 조립의 어떤 순간에 표시 사실을 바꿀 때 씁니다
    /// (예: 1장 보스 발구르기 잔해는 떨어지는 돌이 칸에 닿는 순간 표시 사실에 더함). 취소되면 하지 않습니다.
    /// </summary>
    internal sealed class CombatInvokePiece : ICombatPresentationPiece
    {
        private readonly Action _action;

        /// <param name="action">시작하는 순간 한 번 부를 일입니다.</param>
        internal CombatInvokePiece(Action action)
        {
            _action = action ?? throw new ArgumentNullException(nameof(action));
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            IsEnded = true;
            _action();
        }

        public void Tick(float deltaTime)
        {
        }

        public void Cancel()
        {
            IsEnded = true;
        }
    }
}
