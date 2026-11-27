using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>
    /// 꼬리 보스 표시 하나를 그 순간에 바꾸는 시간 없는 조각입니다(꼬리 보스 View 계획 Tc.2). 분쇄가 맞는 순간 경고를 끄고,
    /// 휩쓸기가 맞는 순간 사건 범위 보이기를 끝냅니다. 결과 끝 다시 맞추기가 표시 사실로 같은 상태를 맞추므로 여기서는 사건 시점에만 앞당깁니다.
    /// </summary>
    internal sealed class CombatTailBossMarkPiece : ICombatPresentationPiece
    {
        private readonly ICombatTailBossField _field;
        private readonly bool _clearsWarning;

        /// <summary>분쇄가 맞는 순간 경고를 끕니다.</summary>
        internal static CombatTailBossMarkPiece ClearWarning(ICombatTailBossField field) => new(field, clearsWarning: true);

        /// <summary>휩쓸기가 맞는 순간 사건 범위 보이기를 끝냅니다(예약·호버로 보이는 범위는 그 조건대로 남음).</summary>
        internal static CombatTailBossMarkPiece EndSweep(ICombatTailBossField field) => new(field, clearsWarning: false);

        private CombatTailBossMarkPiece(ICombatTailBossField field, bool clearsWarning)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _clearsWarning = clearsWarning;
        }

        public bool IsEnded { get; private set; }

        public void Begin(CombatPieceContext context)
        {
            if (_clearsWarning)
                _field.ClearWarning();
            else
                _field.EndSweep();
            IsEnded = true;
        }

        public void Tick(float deltaTime)
        {
        }

        public void Cancel()
        {
        }
    }
}
