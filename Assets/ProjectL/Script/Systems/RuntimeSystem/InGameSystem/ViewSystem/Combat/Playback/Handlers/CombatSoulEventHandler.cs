using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>게시된 영혼 사건의 순서로 수집자 사실과 필드 불꽃을 표시한다.</summary>
    internal sealed class CombatSoulEventHandler : CombatEventHandler
    {
        private readonly CombatShownFacts _facts;
        private readonly FieldSoulPresenter _souls;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatPieceRunPlayer _pieces;

        internal CombatSoulEventHandler(CombatShownFacts facts, FieldSoulPresenter souls, Func<FieldGridMapper> mapper, CombatPieceRunPlayer pieces)
        {
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _souls = souls ?? throw new ArgumentNullException(nameof(souls));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
        }

        internal override void ApplyFacts(CombatEvent e)
        {
            var soul = (CombatSoulEvent)e;
            if (soul.Characters != null)
                foreach (var change in soul.Characters.Characters) _facts.ApplyCharacter(change.Final);
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            // 공격의 접촉 처리 안에서는 불꽃만 곁들여 재생한다. 필드 몸의 정리는 두 경우 모두 결과 완료 전에 끝난다.
            bool overlap = _pieces.HasActionRun;
            var composition = _souls.Present((CombatSoulEvent)e, _mapper(), overlap);
            if (composition == null) return false;
            if (_pieces.TryBegin(composition, overlap ? null : completed, version)) return !overlap;
            foreach (var item in composition.Items) item.Piece.Cancel();
            return false;
        }
    }
}
