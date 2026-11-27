using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    /// <summary>분출의 경고·원래 수신자·착지·체력·상태 근거를 공용 사건 투영과 대조한다.</summary>
    public static class LavaEruptionGimmickEvidenceValidator
    {
        public static void Validate(CombatCommandTransition transition)
        {
            if (transition == null) throw new ArgumentNullException(nameof(transition));
            var state = transition.Input.State.Gimmicks.Entries.OfType<LavaEruptionGimmickState>().SingleOrDefault();
            bool hasEvents = transition.Events.Any(e => e is CombatLavaEruptionEvent or CombatLavaEruptionActivationEvent or CombatLavaEruptionLaunchEvent);
            if (state == null && !hasEvents) return;
            var definitions = transition.Input.Battle?.GimmickDefinitions;
            Require(state != null && definitions != null && state.Id.Value <= definitions.Count &&
                definitions[state.Id.Value - 1] is LavaEruptionGimmickSpec, "등록된 상태와 정의");
            new Validation(transition, state, (LavaEruptionGimmickSpec)definitions[state.Id.Value - 1]).Run();
        }

        private sealed class Validation
        {
            private readonly CombatCommandTransition _transition;
            private readonly LavaEruptionGimmickSpec _spec;
            private readonly GimmickEvidenceWorld _world;
            private readonly EnvironmentRandomTrace _random;
            private readonly CombatTurnEvent _end;
            private readonly HashSet<CellCoord> _reserved = new();
            private readonly HashSet<EntityId> _statusRecipients = new();
            private readonly HashSet<CombatLavaEruptionLaunchEvent> _launches = new();
            private readonly ILookup<CombatEvent, CombatHealthStep> _health;
            private LavaEruptionGimmickState _state;
            private CombatLavaEruptionActivationEvent _activation;
            private CombatLavaEruptionLaunchEvent _pending;
            private CombatEvent _lastRandom;
            private CharacterCombatFacts _original;
            private int _targetIndex;
            private bool _moved;
            private bool _granted;
            private bool _resolved;
            private bool _warned;

            internal Validation(CombatCommandTransition transition, LavaEruptionGimmickState state, LavaEruptionGimmickSpec spec)
            {
                _transition = transition;
                _state = state;
                _spec = spec;
                _world = new GimmickEvidenceWorld(transition.Input);
                _random = new EnvironmentRandomTrace(transition.Input.State.EnvironmentProgress.RandomState);
                _health = transition.HealthExecutions.SelectMany(e => e.Steps).Where(s => s.Source.ContextEvent != null).ToLookup(s => s.Source.ContextEvent);
                _end = transition.Events.OfType<CombatTurnEvent>().SingleOrDefault(e => e.Kind is CombatEventKind.PlayerTurnEnded or CombatEventKind.EnemyPhaseEnded);
            }

            internal void Run()
            {
                foreach (var occurrence in _transition.Events)
                {
                    switch (occurrence)
                    {
                        case CombatLavaEruptionActivationEvent activation:
                            Activate(activation);
                            break;
                        case CombatLavaEruptionLaunchEvent launch:
                            FinishTarget();
                            Launch(launch);
                            break;
                        case CombatLavaEruptionEvent change:
                            FinishTarget();
                            Advance(change);
                            break;
                        case CombatCharacterEvent character:
                            ObserveCharacter(character);
                            break;
                        case CombatTraitStateEvent status:
                            ObserveStatus(status);
                            break;
                    }
                    _world.Apply(occurrence);
                    _random.Observe(occurrence);
                }
                FinishTarget();
                Require(_activation == null && (_lastRandom == null || _random.EndsWith(_lastRandom, _transition.FinalState.EnvironmentProgress.RandomState)),
                    "발동 종료와 최종 난수");
                if (_end != null && !_transition.Outcome.IsStageEnded)
                    Require(_state.NextBoundaryCount > _transition.FinalState.Turn.CompletedControllerTurnCount, "예정된 경고·분출의 완료");
                foreach (var step in _transition.HealthExecutions.SelectMany(e => e.Steps))
                    if (step.Source.ContextEvent is CombatLavaEruptionLaunchEvent launch)
                        Require(_launches.Contains(launch) && step.RecipientId == launch.RecipientId &&
                            step.Source.Kind == CombatHealthOperationKind.Environment && step.Source.DamageOrigins.Count == 0 &&
                            step.Source.DamageKind == null && step.NormalizationLoss == 0, "직접 생명력 손실의 출처");
                foreach (var id in _statusRecipients)
                {
                    var published = _transition.Characters.Characters.FirstOrDefault(c => c.Final.EntityId == id)?.Final ??
                        _transition.Input.Characters.Single(c => c.EntityId == id);
                    Require(SameStatus(Status(_world.Characters[id]), Status(published)), "상태 사건과 게시 결과");
                }
            }

            private void Boundary(StageGimmickBoundary boundary)
            {
                Require(_end != null && boundary.CompletedControllerTurnCount == _end.Final.CompletedControllerTurnCount &&
                    boundary.CompletedControllerTurnCount == _transition.FinalState.Turn.CompletedControllerTurnCount &&
                    boundary.EndedSide == (_end.Kind == CombatEventKind.PlayerTurnEnded ? Owner.Player : Owner.Enemy), "실제 진영 종료 경계");
            }

            private void Activate(CombatLavaEruptionActivationEvent activation)
            {
                Boundary(activation.Boundary);
                Require(_activation == null && !_resolved && !_warned && activation.GimmickId == _state.Id &&
                    _state.NextBoundaryCount == activation.Boundary.CompletedControllerTurnCount && _state.WarnedCenters.Count > 0, "발동의 경고 원본");
                var input = _world.CreateInput(_transition.FinalState);
                var blocked = LavaEruptionGimmickRule.BlockedCells(input);
                var cancelled = _state.WarnedCenters.Where(c => LavaEruptionGimmickState.Cross(c).Any(blocked.Contains)).ToArray();
                var targets = LavaEruptionGimmickRule.CaptureTargets(input, _state, cancelled);
                Require(cancelled.SequenceEqual(activation.CancelledCenters) && targets.Length == activation.Targets.Count &&
                    targets.Zip(activation.Targets, (a, b) => a.RecipientId == b.RecipientId && a.SourceCenter == b.SourceCenter).All(v => v),
                    "경고 지점의 재검증과 이동 전 전체 수신자");
                _activation = activation;
                _targetIndex = 0;
            }

            private void Launch(CombatLavaEruptionLaunchEvent launch)
            {
                Require(_activation != null && launch.GimmickId == _state.Id, "발동에 속한 발사");
                SkipDeadTargets();
                Require(_targetIndex < _activation.Targets.Count, "중복 또는 추가 수신자 금지");
                var target = _activation.Targets[_targetIndex++];
                _original = _world.Characters[target.RecipientId];
                Require(launch.RecipientId == target.RecipientId && launch.SourceCenter == target.SourceCenter && launch.From == _original.Anchor, "원래 수신자 순서와 출발");
                var input = _world.CreateInput(_transition.FinalState);
                var candidates = LavaEruptionGimmickRule.LandingCandidates(input, _original, target.SourceCenter, _spec.LandingRadius, _reserved);
                Require(launch.LandingChoiceCount == candidates.Count, "전체 점유와 예약을 반영한 착지 후보");
                if (candidates.Count == 0)
                    Require(!launch.LandingCell.HasValue && launch.LandingChoiceIndex == -1, "빈 착지 후보의 제자리 정산");
                else
                {
                    int index = 0;
                    if (candidates.Count > 1)
                    {
                        Require(launch.ExpectedRandomState.HasValue && _random.Matches(launch.ExpectedRandomState.Value), "착지의 시작 난수");
                        uint random = launch.ExpectedRandomState.Value;
                        index = EnvironmentRandom.Choose(ref random, candidates.Count);
                        Require(random == launch.FinalRandomState, "착지의 최종 난수");
                        _lastRandom = launch;
                    }
                    Require(launch.LandingChoiceIndex == index && launch.LandingCell == candidates[index], "균등 선택된 착지");
                    var delta = candidates[index] - _original.Anchor.Value;
                    _reserved.UnionWith(_original.OccupiedCells.Select(c => c + delta));
                }
                _pending = launch;
                _launches.Add(launch);
                _moved = !launch.LandingCell.HasValue;
                _granted = false;
            }

            private void ObserveCharacter(CombatCharacterEvent change)
            {
                if (_pending == null || change.Final.EntityId != _pending.RecipientId) return;
                if (change.Kind == CombatEventKind.Moved) Require(_pending.LandingCell.HasValue, "제자리 분출 중 이동");
                if (!_moved && change.Kind == CombatEventKind.Moved)
                {
                    var delta = _pending.LandingCell.Value - _original.Anchor.Value;
                    Require(change.Expected.Anchor == _original.Anchor && change.Final.Anchor == _pending.LandingCell &&
                        change.Final.OccupiedCells.SequenceEqual(_original.OccupiedCells.Select(c => c + delta)), "실제 발사와 전체 점유 이동");
                    _moved = true;
                }
                if (_health[_pending].Any(s => ReferenceEquals(s.EvidenceEvent, change)))
                    Require(_moved && change.Expected.Health.Equals(_pending.BeforeLoss), "착지 뒤 직접 손실의 직전 체력");
            }

            private void ObserveStatus(CombatTraitStateEvent change)
            {
                var before = Status(change.Expected);
                var after = Status(change.Final);
                if (before != null || after != null) _statusRecipients.Add(change.Final.EntityId);
                if (after == null || after.IsActive) return;
                // 다른 대상의 착지가 결속·도발 등을 다시 계산해도 같은 분출 상태를 새 부여로 보지 않는다.
                // 이번 수신자의 값 변화 없는 명시적 갱신 사건은 아래에서 한 번만 인정한다.
                if (SameStatus(before, after) && (_pending == null || change.Final.EntityId != _pending.RecipientId ||
                    !change.Expected.SameValues(change.Final))) return;
                Require(_pending != null && change.Final.EntityId == _pending.RecipientId && !_granted &&
                    after.SameValues(new LavaEruptionAttackStatus(LavaEruptionGimmickRule.AttackOrigin(_state.Id),
                        _spec.AttackMultiplierPercent, _spec.AttackWindowOwnTurns)), "생존 수신자의 유일한 새 공격 창");
                Require(_moved && change.Expected.Health.Equals(_pending.FinalHealth), "도착·손실 뒤 상태 부여");
                if (!_health[_pending].Any()) Require(change.Expected.Health.Equals(_pending.BeforeLoss), "손실 0의 직전 체력");
                _granted = true;
            }

            private void FinishTarget()
            {
                if (_pending == null) return;
                var current = _world.Characters[_pending.RecipientId];
                var steps = _health[_pending].ToArray();
                int expectedLoss = _pending.BeforeLoss.IsDead ? 0 :
                    Math.Min(_pending.BeforeLoss.CurrentHealth, LavaEruptionGimmickRule.HealthLoss(_pending.BeforeLoss.MaxHealth, _spec));
                Require(_moved && current.Health.Equals(_pending.FinalHealth) &&
                    (current.Health.IsDead ? _pending.FinalCell == null : current.Anchor == _pending.FinalCell), "수신자의 실제 최종 위치·체력");
                Require(_pending.HealthLoss == expectedLoss && steps.Sum(s => s.ActualLoss) == expectedLoss &&
                    steps.All(s => s.RecipientId == current.EntityId && s.NormalizationLoss == 0), "최대 체력 비율의 직접 손실");
                if (steps.Length > 0)
                    Require(steps[0].Before.Equals(_pending.BeforeLoss) && steps[steps.Length - 1].After.Equals(_pending.FinalHealth), "직접 손실 실행의 양 끝");
                bool survives = !current.Health.IsDead && current.Area == CharacterRuntimeArea.Field;
                Require(_granted == survives && SameStatus(Status(current), _pending.AttackStatus), "생존자 공격 창의 부여와 결과");
                _pending = null;
            }

            private void Advance(CombatLavaEruptionEvent change)
            {
                Boundary(change.Boundary);
                Require(_state.SameValues(change.Expected) && _state.NextBoundaryCount == change.Boundary.CompletedControllerTurnCount, "현재 상태와 일정");
                long count = change.Boundary.CompletedControllerTurnCount;
                if (change.Step == LavaEruptionGimmickStep.Resolved)
                {
                    SkipDeadTargets();
                    Require(_activation != null && !_resolved && _targetIndex == _activation.Targets.Count &&
                        change.CancelledCenters.SequenceEqual(_activation.CancelledCenters) && change.Final.WarnedCenters.Count == 0 &&
                        change.Final.NextBoundaryCount == checked(count + _spec.CycleControllerTurns - _spec.WarningLeadControllerTurns), "전체 수신자 정산과 다음 경고");
                    _activation = null;
                    _reserved.Clear();
                    _resolved = true;
                }
                else
                {
                    Require(_activation == null && !_resolved && !_warned && _state.WarnedCenters.Count == 0, "경고의 단계와 유일성");
                    bool skipped = change.Step == LavaEruptionGimmickStep.CycleSkipped;
                    Require(change.Final.NextBoundaryCount == checked(count + (skipped ? _spec.CycleControllerTurns : _spec.WarningLeadControllerTurns)) &&
                        (change.Final.WarnedCenters.Count == 0) == skipped, "경고 일정");
                    uint random = change.ExpectedRandomState.Value;
                    Require(_random.Matches(random), "경고 시작 난수");
                    var input = _world.CreateInput(_transition.FinalState);
                    var centers = LavaEruptionGimmickRule.Plan(input.State.BoardWidth, input.State.BoardHeight,
                        LavaEruptionGimmickRule.BlockedCells(input), _spec, ref random);
                    Require(centers.SequenceEqual(change.Final.WarnedCenters) && random == change.FinalRandomState, "경고 후보와 난수");
                    _lastRandom = change;
                    _warned = true;
                }
                _state = change.Final;
            }

            private void SkipDeadTargets()
            {
                while (_activation != null && _targetIndex < _activation.Targets.Count)
                {
                    var target = _world.Characters[_activation.Targets[_targetIndex].RecipientId];
                    if (!target.Health.IsDead && target.Area == CharacterRuntimeArea.Field) break;
                    _targetIndex++;
                }
            }
        }

        private static LavaEruptionAttackStatus Status(CharacterCombatFacts character) => character.StatusEffects.Entries.OfType<LavaEruptionAttackStatus>().SingleOrDefault();
        private static bool SameStatus(LavaEruptionAttackStatus a, LavaEruptionAttackStatus b) => a == null ? b == null : a.SameValues(b);
        private static void Require(bool valid, string fact)
        {
            if (!valid) throw new InvalidOperationException("용암 분출 게시 근거가 잘못되었습니다. " + fact);
        }
    }
}
