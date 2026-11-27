using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>턴 경계에서 공개한 모래지옥 추첨·교환·착지 순서를 같은 시점의 배치와 대조합니다.</summary>
    public static class QuicksandPublication
    {
        public static void Validate(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> published)
        {
            bool hasEvidence = transition.Events.Any(e => e is CombatQuicksandEvent or QuicksandArrival ||
                e is CombatCharacterEvent { MovementCause: { QuicksandEntry: { } } });
            if (!hasEvidence && (!transition.Events.Any(TurnEndTerrainOccupancy.IsTurnEnd) ||
                !transition.Input.State.Environment.Tiles.Any(t => t is StaticTerrainFact { Kind: StaticTerrainKind.Quicksand })))
                return;
            new Validation(transition).Run(published);
        }

        private sealed class Validation
        {
            private readonly CombatCommandTransition _transition;
            private readonly GimmickEvidenceWorld _world;
            private readonly EnvironmentRandomTrace _random;
            private readonly HashSet<EntityId> _transported = new();
            private CombatCommandState _state;
            private Dictionary<EntityId, StaticTerrainFact> _entries;
            private EntityId _lastInitiator;
            private bool _ended;
            private int _cursor;

            internal Validation(CombatCommandTransition transition)
            {
                _transition = transition;
                _world = new GimmickEvidenceWorld(transition.Input);
                _random = new EnvironmentRandomTrace(transition.Input.State.EnvironmentProgress.RandomState);
                _state = transition.Input.State;
            }

            internal void Run(IReadOnlyList<CharacterCombatFacts> published)
            {
                while (_cursor < _transition.Events.Count)
                {
                    var occurrence = _transition.Events[_cursor++];
                    if (TurnEndTerrainOccupancy.IsTurnEnd(occurrence))
                    {
                        Require(!_ended && TurnEndTerrainOccupancy.MatchesEndCommand(_transition, (CombatTurnEvent)occurrence),
                            "실제 명령과 일치하는 한 번의 턴 종료");
                        _ended = true;
                    }
                    if (occurrence is CombatFumaroleEvent or CombatQuicksandEvent)
                    {
                        _entries ??= _world.Characters.Values.Where(TurnEndTerrainOccupancy.IsEligible)
                            .ToDictionary(c => c.EntityId, c => TurnEndTerrainOccupancy.Find(
                                _world.Environment, _world.Bindings, c.OccupiedCells).Quicksand);
                    }
                    if (occurrence is CombatQuicksandEvent pit)
                    {
                        ValidateActivation(pit);
                        continue;
                    }
                    Require(occurrence is not CombatCharacterEvent { MovementCause: { QuicksandEntry: { } } },
                        "발동 밖의 모래지옥 이동");
                    Require(occurrence is not QuicksandArrival, "발동 밖의 모래지옥 착지");
                    Require(occurrence is not CombatFumaroleEvent || _transported.Count == 0, "분기공 이후 모래지옥 순서");
                    Observe(occurrence);
                }
                Require(_random.Matches(_transition.FinalState.EnvironmentProgress.RandomState), "최종 환경 난수");
                // 선언과 이동 사건이 함께 빠진 경우에도 지형 위 캐릭터가 근거 없이 재배치될 수 없다.
                var pits = _world.Environment.Tiles.OfType<StaticTerrainFact>().Where(t =>
                    EnvironmentTerrainRules.IsTerrain(t, _world.Bindings, StaticTerrainKind.Quicksand))
                    .Select(t => t.Cell).ToHashSet();
                foreach (var final in published)
                {
                    var id = final.EntityId;
                    if (!_world.Characters.TryGetValue(id, out var observed)) continue;
                    if (_transported.Contains(id) || final.OccupiedCells.Any(pits.Contains) || observed.OccupiedCells.Any(pits.Contains))
                        Require(SamePlacement(observed, final), "참가자의 최종 게시 배치");
                }
                Require(_transported.All(id => published.Any(c => c.EntityId == id)), "게시할 참가자 누락");
            }

            private void ValidateActivation(CombatQuicksandEvent pit)
            {
                var id = pit.InitiatorMove.Expected.EntityId;
                Require(_transition.Accepted && _ended && !Terminal() && _lastInitiator.CompareTo(id) < 0 &&
                    !_transported.Contains(id), "수락된 턴 종료의 참가자 순서");
                Require(_world.Characters.TryGetValue(id, out var initiator) && TurnEndTerrainOccupancy.IsEligible(initiator) &&
                    _entries.TryGetValue(id, out var entry) && pit.Entry.SameValues(entry) &&
                    initiator.OccupiedCells.Contains(pit.Entry.Cell), "포착한 입구와 현재 점유자");
                var input = _world.CreateInput(_state);
                foreach (var skipped in _entries.Where(e => e.Value != null && e.Key.CompareTo(_lastInitiator) > 0 &&
                    e.Key.CompareTo(id) < 0 && !_transported.Contains(e.Key)))
                    Require(QuicksandSettlement.LegalExits(input, _world.Characters[skipped.Key], skipped.Value, _transported).Count == 0,
                        "먼저 실행할 점유자 누락");
                var exits = QuicksandSettlement.LegalExits(input, initiator, pit.Entry, _transported);
                Require(exits.Select(c => c.Exit.Id).SequenceEqual(pit.LegalExitSourceIds) &&
                    pit.ChoiceIndex >= 0 && pit.ChoiceIndex < exits.Count, "현재 배치의 합법 출구와 선택 번호");
                var choice = exits[pit.ChoiceIndex];
                Require(pit.Exit.SameValues(choice.Exit) && pit.PartnerMove?.Expected.EntityId == choice.Partner?.EntityId,
                    "선택된 출구 원본과 교환 상대");
                if (exits.Count > 1)
                {
                    uint before = pit.ExpectedRandomState.GetValueOrDefault();
                    Require(pit.ExpectedRandomState.HasValue && _random.Matches(before) &&
                        EnvironmentRandomSequence.NextIndex(ref before, exits.Count) == pit.ChoiceIndex &&
                        pit.FinalRandomState == before, "선택 번호와 난수 진행");
                }
                else Require(!pit.ExpectedRandomState.HasValue && !pit.FinalRandomState.HasValue, "단일 출구의 무추첨");
                Observe(pit);

                var delta = pit.Exit.Cell - pit.Entry.Cell;
                ConsumeMove(pit.InitiatorMove, initiator, pit.Entry, delta);
                if (choice.Partner != null) ConsumeMove(pit.PartnerMove, choice.Partner, pit.Entry, CellCoord.Zero - delta);
                _lastInitiator = id;
                ValidateArrivals(pit);
            }

            private void ConsumeMove(CombatCharacterEvent move, CharacterCombatFacts original, StaticTerrainFact entry, CellCoord delta)
            {
                Require(move.Kind == CombatEventKind.Moved && move.MovementCause?.QuicksandEntry?.SameValues(entry) == true &&
                    move.Expected.SameIdentity(original) && SamePlacement(original, move.Expected) &&
                    original.Health.Equals(move.Expected.Health) && original.ActionUse == move.Expected.ActionUse &&
                    original.StatusEffects.SameValues(move.Expected.StatusEffects) &&
                    QuicksandSettlement.Translate(move.Expected, delta).SameValues(move.Final), "참가자의 출발 및 전체 점유 이동");
                Require(_transported.Add(original.EntityId), "참가자 중복 이동");
                Consume(move);
            }

            private void ValidateArrivals(CombatQuicksandEvent pit)
            {
                var moves = pit.PartnerMove == null ? new[] { pit.InitiatorMove } : new[] { pit.InitiatorMove, pit.PartnerMove };
                var displaced = new HashSet<EntityId>();
                int frame = 0;
                foreach (var move in moves.OrderBy(m => m.Final.EntityId))
                {
                    var id = move.Final.EntityId;
                    var at = _world.Characters[id];
                    if (Terminal() || !TurnEndTerrainOccupancy.IsEligible(at) || !SamePlacement(at, move.Final)) continue;
                    // 먼저 착지한 개체의 효과로 상대가 이동해 원래 칸에 다시 도착했다면 별도 착지가 생략될 수 있다.
                    if (displaced.Contains(id) && (frame == pit.Arrivals.Count || pit.Arrivals[frame].ParticipantId != id)) continue;
                    Require(frame < pit.Arrivals.Count && pit.Arrivals[frame].ParticipantId == id, "참가자 순서의 착지");
                    var arrived = new HashSet<EntityId> { id };
                    var arrival = pit.Arrivals[frame++];
                    foreach (var occurrence in arrival.Events)
                    {
                        if (occurrence is CombatCharacterEvent movement && movement.Kind is CombatEventKind.Moved or CombatEventKind.Relocated)
                        {
                            Require(movement.MovementCause?.QuicksandEntry == null, "착지 중 모래지옥 재이동");
                            arrived.Add(movement.Final.EntityId);
                            displaced.Add(movement.Final.EntityId);
                        }
                        if (occurrence is CombatObjectActivationEvent activation)
                            Require(arrived.Contains(activation.ActivatorId) && _world.Characters.TryGetValue(activation.ActivatorId, out var actor) &&
                                actor.Anchor == activation.Source.Cell, "착지한 개체의 오브젝트 발동");
                        Require(occurrence is not (CombatQuicksandEvent or CombatFumaroleEvent or QuicksandArrival) &&
                            !TurnEndTerrainOccupancy.IsTurnEnd(occurrence),
                            "착지 중 턴 종료 지형 재발동");
                        Consume(occurrence);
                    }
                    Consume(arrival);
                }
                Require(frame == pit.Arrivals.Count, "실제 참가자의 착지 수");
            }

            private bool Terminal() => BattleOutcomeCalculator.Resolve(_world.Characters.Values.ToArray(),
                _world.Structures.Values.ToArray(), _transition.Input.State.Objective).IsStageEnded;

            private void Consume(CombatEvent occurrence)
            {
                Require(_cursor < _transition.Events.Count && ReferenceEquals(occurrence, _transition.Events[_cursor++]),
                    "이동·착지 사건 누락 또는 순서 변경");
                Observe(occurrence);
            }

            private void Observe(CombatEvent occurrence)
            {
                if (occurrence is CombatTailBossPatternStateEvent tail) _state = _state.With(tailBossPattern: tail.Final);
                _world.Apply(occurrence);
                _random.Observe(occurrence);
            }
        }

        private static bool SamePlacement(CharacterCombatFacts a, CharacterCombatFacts b) =>
            a.Area == b.Area && a.ReserveSlotIndex == b.ReserveSlotIndex && a.Anchor == b.Anchor &&
            a.Rotation == b.Rotation && a.OccupiedCells.SequenceEqual(b.OccupiedCells);

        private static void Require(bool valid, string reason)
        {
            if (!valid) throw new InvalidOperationException("모래지옥 정산 근거가 다릅니다. " + reason);
        }
    }
}
