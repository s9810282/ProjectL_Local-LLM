using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results
{
    /// <summary>한 번의 자발 이동에 속하는 반환 사건과 행동 정산입니다.</summary>
    public sealed class MovementUndoMove
    {
        public EntityId ActorId => Participants[0].EntityId;
        public int MoveCommandNumber { get; }
        public CellCoord From => Participants[0].From;
        public CellCoord To => Participants[0].To;
        public Rotation4 Rotation => Participants[0].Rotation;
        public int DistanceReverted => Participants[0].DistanceReverted;
        public IReadOnlyList<MovementParticipantRestoration> Participants { get; }
        public IReadOnlyList<MovementEffectReceipt> RemovedEffects { get; }

        public int FirstReturnEventIndex { get; }
        public UnitActionUseSettlementSnapshot ActionUseSettlement { get; }

        public MovementUndoMove(EntityId actorId, int moveCommandNumber,
            IReadOnlyList<MovementParticipantRestoration> participants, IReadOnlyList<MovementEffectReceipt> removedEffects,
            int firstReturnEventIndex)
        {
            var people = (participants ?? throw new ArgumentNullException(nameof(participants))).ToArray();
            var effects = (removedEffects ?? throw new ArgumentNullException(nameof(removedEffects))).ToArray();
            if (actorId.IsEmpty || moveCommandNumber < 1 || firstReturnEventIndex < 0 || people.Length < 1 || people.Length > 2 || people.Any(p => p == null) ||
                people.Select(p => p.EntityId).Distinct().Count() != people.Length || people.Count(p => p.EntityId == actorId) != 1 ||
                people.Any(p => p.RestoresActionUse != (p.EntityId == actorId)) ||
                people.Select(p => p.To).Distinct().Count() != people.Length || people.Select(p => p.From).Distinct().Count() != people.Length ||
                effects.Any(e => e == null || e.Movement.ActorId != actorId || e.Movement.MoveCommandNumber != moveCommandNumber) ||
                effects.Where((e, i) => effects.Take(i).Any(e.SameContribution)).Any())
                throw new ArgumentException("취소 결과의 참여자·이동 출처·복원 권한이 일치해야 합니다.");
            MoveCommandNumber = moveCommandNumber;
            Participants = Array.AsReadOnly(people.OrderBy(p => p.EntityId == actorId ? 0 : 1).ToArray());
            RemovedEffects = Array.AsReadOnly(effects);
            FirstReturnEventIndex = firstReturnEventIndex;
            ActionUseSettlement = new UnitActionUseSettlementSnapshot(actorId, UnitActionUse.Moved, UnitActionUse.Available);
        }

        internal bool SameValues(MovementUndoMove other) => other != null && ActorId == other.ActorId &&
            MoveCommandNumber == other.MoveCommandNumber && FirstReturnEventIndex == other.FirstReturnEventIndex &&
            Participants.Count == other.Participants.Count && Participants.Zip(other.Participants, (a, b) => a.SameValues(b)).All(same => same) &&
            RemovedEffects.Count == other.RemovedEffects.Count && RemovedEffects.Zip(other.RemovedEffects, (a, b) => a.SameValues(b)).All(same => same);
    }

    public sealed class MovementUndoResult
    {
        public IReadOnlyList<MovementUndoMove> Moves { get; }
        private MovementUndoMove Selected => Moves[Moves.Count - 1];
        public EntityId ActorId => Selected.ActorId;
        public int MoveCommandNumber => Selected.MoveCommandNumber;
        public CellCoord From => Selected.From;
        public CellCoord To => Selected.To;
        public Rotation4 Rotation => Selected.Rotation;
        public int DistanceReverted => Selected.DistanceReverted;
        public IReadOnlyList<MovementParticipantRestoration> Participants => Selected.Participants;
        public IReadOnlyList<MovementEffectReceipt> RemovedEffects => Selected.RemovedEffects;

        public MovementUndoResult(EntityId actorId, int moveCommandNumber, CellCoord from, CellCoord to,
            Rotation4 rotation, int distanceReverted)
            : this(actorId, moveCommandNumber, new[] {
                new MovementParticipantRestoration(actorId, from, to, rotation, true, distanceReverted) },
                Array.Empty<MovementEffectReceipt>()) { }

        public MovementUndoResult(EntityId actorId, int moveCommandNumber,
            IReadOnlyList<MovementParticipantRestoration> participants, IReadOnlyList<MovementEffectReceipt> removedEffects)
            : this(actorId, moveCommandNumber, participants, removedEffects, 0) { }

        public MovementUndoResult(EntityId actorId, int moveCommandNumber,
            IReadOnlyList<MovementParticipantRestoration> participants, IReadOnlyList<MovementEffectReceipt> removedEffects,
            int firstReturnEventIndex)
            : this(new[] { new MovementUndoMove(actorId, moveCommandNumber, participants, removedEffects, firstReturnEventIndex) }) { }

        public MovementUndoResult(IReadOnlyList<MovementUndoMove> moves)
        {
            var copy = (moves ?? throw new ArgumentNullException(nameof(moves))).ToArray();
            if (copy.Length == 0 || copy.Any(m => m == null) || copy.Select(m => m.ActorId).Distinct().Count() != copy.Length)
                throw new ArgumentException("취소 묶음에는 중복되지 않는 이동 행위자가 필요합니다.", nameof(moves));
            for (int i = 1; i < copy.Length; i++)
            {
                var previous = copy[i - 1];
                if (previous.MoveCommandNumber <= copy[i].MoveCommandNumber ||
                    (long)previous.FirstReturnEventIndex + previous.Participants.Count > copy[i].FirstReturnEventIndex)
                    throw new ArgumentException("취소할 이동은 최신 순서이며 반환 사건 범위가 겹치지 않아야 합니다.", nameof(moves));
            }
            Moves = Array.AsReadOnly(copy);
        }

        /// <summary>취소 결과·정산·반환 사건의 같은 의미를 검사합니다. 토큰과 효과 역산 권한은 게시 경계에서 검사합니다.</summary>
        internal static void Validate(bool accepted, CombatCommandKind kind, EntityId actor,
            MovementUndoResult undo, UnitActionUseSettlementSnapshot settlement, IReadOnlyList<CombatEvent> events,
            MovementDestination? movement, MovementPathResult path, AttackResult? attack)
        {
            if (undo == null)
            {
                if (accepted && kind == CombatCommandKind.UndoMove) throw new ArgumentException("수락한 이동 취소에는 취소 결과가 필요합니다.");
                return;
            }
            if (!accepted || kind != CombatCommandKind.UndoMove || undo.ActorId != actor ||
                movement.HasValue || path != null || attack.HasValue || settlement == null || settlement.ActorId != actor ||
                settlement.BeforeActionUse != UnitActionUse.Moved || settlement.FinalActionUse != UnitActionUse.Available ||
                events.Count(IsReturned) != undo.Moves.Sum(m => m.Participants.Count) ||
                undo.Moves.All(m => m.RemovedEffects.Count == 0) && events.Any(e => !IsReturned(e) && !IsRecomputedEligibility(e, undo)))
                throw new ArgumentException("취소 결과는 참여자의 반환 사건 및 행동 복원 정산과 일치해야 합니다.");
            foreach (var move in undo.Moves)
                ValidateReturns(move, events);
        }

        private static void ValidateReturns(MovementUndoMove move, IReadOnlyList<CombatEvent> events)
        {
            if (move.FirstReturnEventIndex > events.Count - move.Participants.Count)
                throw new ArgumentException("반환 사건 범위가 게시된 사건을 벗어났습니다.");
            for (int i = 0; i < move.Participants.Count; i++)
            {
                var participant = move.Participants[i];
                if (events[move.FirstReturnEventIndex + i] is not CombatCharacterEvent returned || returned.Kind != CombatEventKind.Returned ||
                    returned.Expected.EntityId != participant.EntityId || returned.Final.EntityId != participant.EntityId ||
                    returned.Expected.Anchor != participant.From || returned.Final.Anchor != participant.To ||
                    returned.Expected.Area != CharacterRuntimeArea.Field || returned.Final.Area != CharacterRuntimeArea.Field ||
                    returned.Expected.OccupiedCells.Count != 1 || returned.Final.OccupiedCells.Count != 1 ||
                    returned.Final.OccupiedCells[0] != participant.To || returned.Final.Rotation != participant.Rotation ||
                    participant.RestoresActionUse && returned.Expected.ActionUse != UnitActionUse.Moved ||
                    !participant.RestoresActionUse && returned.Expected.Rotation != participant.Rotation ||
                    returned.Expected.StageRecord.DistanceMoved < participant.DistanceReverted)
                    throw new ArgumentException("참여자의 반환 사건이 복원 계약과 다릅니다.");
                var expectedFinal = returned.Expected.WithPlacement(returned.Expected.Area, returned.Expected.ReserveSlotIndex,
                    participant.To, participant.Rotation, new[] { participant.To });
                if (participant.RestoresActionUse)
                    expectedFinal = expectedFinal.With(actionUse: UnitActionUse.Available,
                        stageRecord: returned.Expected.StageRecord.UndoMovement(participant.DistanceReverted));
                if (move.RemovedEffects.Count == 0 && !IsPlacementEffectChange(expectedFinal, returned.Final) ||
                    returned.Final.ActionUse != expectedFinal.ActionUse || !returned.Final.StageRecord.SameValues(expectedFinal.StageRecord))
                    throw new ArgumentException("이동 취소는 배치와 행위자의 행동·해당 이동 거리만 복원할 수 있습니다.");
            }
        }

        /// <summary>
        /// 수명이 <see cref="StatusEffectLifetimeKind.CurrentEligibility"/>인 상태 항목만 빼고 두 유닛 사실이 같은지 봅니다.
        /// 그 상태는 이전 값 없이 되돌린 자리에서 다시 계산되므로(<c>TraitPresenceReconciler.NormalizeMovementUndo</c>) 영수증이 없습니다.
        /// 복원이 실제로 맞는지는 체크포인트를 만들 때의 완전 일치 비교(<c>MovementEffectUndo.ForwardCharactersMatch</c>)와
        /// 게시 경계의 다시 계산 대조가 지키고, 이 함수는 사건·값 모양만 봅니다.
        /// </summary>
        internal static bool SameExceptCurrentEligibility(CharacterCombatFacts left, CharacterCombatFacts right) =>
            WithoutCurrentEligibility(left).SameValues(WithoutCurrentEligibility(right));

        private static CharacterCombatFacts WithoutCurrentEligibility(CharacterCombatFacts character)
        {
            var rest = character.StatusEffects.Entries.Where(s => s.Lifetime != StatusEffectLifetimeKind.CurrentEligibility).ToArray();
            return rest.Length == character.StatusEffects.Entries.Count ? character : character.WithStatusEffects(new StatusEffectSet(rest));
        }

        // 복귀로 바뀌는 위치 효과만 허용한다. 이미 지급된 보호막의 잔량과 초기화 이력은 보존한다.
        internal static bool IsPlacementEffectChange(CharacterCombatFacts before, CharacterCombatFacts after,
            MovementUndoResult appliedUndo = null)
        {
            if (before.SameValues(after)) return true;
            var previous = before.StatusEffects.Entries.OfType<ShieldStatus>().Where(IsPositionalShield).ToDictionary(s => s.Origin.Value);
            foreach (var shield in after.StatusEffects.Entries.OfType<ShieldStatus>().Where(IsPositionalShield))
            {
                if (previous.TryGetValue(shield.Origin.Value, out var old))
                {
                    if (!old.SameBudgetHistory(shield)) return false;
                    previous.Remove(shield.Origin.Value);
                }
                else if (!shield.Eligible || shield.ExpiresAtSideTurnStart.HasValue) return false;
            }
            // 이번 이동으로 처음 지급한 보호막을 그대로 회수한 경우만 다른 유닛의 이동 기록을 보존한다.
            if (previous.Count != 0 && appliedUndo != null)
            {
                foreach (var effect in appliedUndo.Moves.SelectMany(m => m.RemovedEffects))
                {
                    if (effect is MovementShieldReceipt shield && shield.RecipientId == before.EntityId &&
                        shield.PreviousStatus == null && previous.TryGetValue(shield.Origin, out var removed) &&
                        shield.MatchesShield(removed))
                        previous.Remove(shield.Origin);
                }
            }
            return previous.Count == 0 && WithoutPlacementEffects(before).SameValues(WithoutPlacementEffects(after));
        }

        private static bool IsPositionalShield(ShieldStatus shield) => TraitShieldGrant.IsPresenceManagedShield(shield.Origin.Value);

        private static CharacterCombatFacts WithoutPlacementEffects(CharacterCombatFacts facts)
        {
            var stable = facts.StatusEffects.Entries.Where(s => s.Lifetime != StatusEffectLifetimeKind.CurrentEligibility &&
                !(s is ShieldStatus shield && IsPositionalShield(shield))).ToArray();
            var statuses = new StatusEffectSet(stable);
            return facts.WithStatusEffects(statuses).With(traitEffects: CharacterStatusCompatibility.ProjectTraitEffects(statuses, 0));
        }

        private static bool IsReturned(CombatEvent e) => e is CombatCharacterEvent returned && returned.Kind == CombatEventKind.Returned;

        /// <summary>
        /// 영수증 없는 되돌림에 반환 사건 말고 붙을 수 있는 사건입니다: 묶음의 어느 이동에도 참여하지 않은 유닛의, 다시 계산되는 상태만 바뀐 상태 사건.
        /// 예를 들어 도발 보유자가 원래 자리로 돌아가면 범위에 들어오거나 나간 적의 도발당함이 다시 계산됩니다.
        /// </summary>
        private static bool IsRecomputedEligibility(CombatEvent e, MovementUndoResult undo) =>
            e is CombatTraitStateEvent state && undo.Moves.SelectMany(move => move.Participants).All(p => p.EntityId != state.Final.EntityId) &&
            IsPlacementEffectChange(state.Expected, state.Final);
    }
}
