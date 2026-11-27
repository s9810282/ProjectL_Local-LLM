using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>머리가 접촉한 순간 다음 일반 사건을 열고, 정산에서는 남은 전진과 회수만 기다립니다.</summary>
    internal sealed class CombatLavaChainEventHandler : CombatEventHandler
    {
        private readonly ICombatLavaChainField _field;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatLavaChainPaths _paths = new();
        private readonly CombatBodyLookup _lookupBody;

        internal CombatLavaChainEventHandler(ICombatLavaChainField field, CombatPieceRunPlayer pieces, Func<FieldGridMapper> mapper,
            CombatBodyLookup lookupBody)
        {
            _field = field;
            _pieces = pieces;
            _mapper = mapper;
            _lookupBody = lookupBody;
        }

        internal void Begin(CombatResult result) => _paths.Begin(result);

        internal void Clear()
        {
            _paths.Clear();
            // 접촉 조각이 끝나고 유닛 반응을 기다리는 동안에도 몸통은 필드에 남아 있습니다.
            _field.EndMotion();
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            FieldGridMapper mapper = _mapper();
            if (e is CombatLavaChainEvent { Step: LavaChainGimmickStep.Warning } warning)
            {
                _field.ShowState(warning.Final, mapper);
                completed?.Invoke();
                return true;
            }
            var contact = e as CombatLavaChainContactEvent;
            CombatLavaChainEvent chain = contact == null ? (CombatLavaChainEvent)e : _paths.For(contact);
            CombatBody? recipient = contact != null && _lookupBody(contact.RecipientId, out var body, out _) ? body : null;
            var piece = _field.CreateMove(chain, mapper, contact, recipient);
            if (piece == null)
            {
                completed?.Invoke();
                return true;
            }
            var composition = CombatComposition.ForAction(CombatPieceCompletion.General);
            composition.Add(piece, CombatPieceStart.AtStart(), waits: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = e;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }
    }
}
