using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal enum TailBossPatternAction
    {
        None,
        Warn,
        TerrainShatter,
        Retract,
        Sweep
    }

    /// <summary>한 합성 계산의 임시 패턴 진행이다. 현재 Buffer나 피해 실행을 변경하지 않는다.</summary>
    internal sealed class TailBossPatternCalculator
    {
        private readonly CombatCommandInput _input;
        private readonly TailBossPatternSpec _spec;
        private readonly int _configuredMaximumHealth;
        private readonly HashSet<CombatHealthStep> _observed = new();
        private readonly List<CombatTailBossPatternStateEvent> _changes = new();
        private CombatCommandTransition _terrainShatterStart;

        internal TailBossPatternState State { get; private set; }

        internal static CombatCommandTransition AfterTurnStart(CombatCommandTransition settled, IReadOnlyList<IMovementTileRule> rules)
        {
            if (!settled.Accepted || settled.Input.CalculationObserver.HasValue ||
                settled.Input.State.TailBossPattern == null) return settled;

            var pattern = new TailBossPatternCalculator(settled.Input);
            if (!settled.Events.Any(fact => fact.Kind == CombatEventKind.ControllerTurnStarted))
                return pattern.WithPatternFacts(settled);
            bool blocked = false;
            if (pattern.State.Phase == TailBossPatternPhase.Warning && pattern.State.LockedCenter is CellCoord locked)
            {
                var board = CombatCommandComposition.Project(settled);
                blocked = !TerrainShatterGeometry.IsCenterEligible(board.State, board.Characters, board.EnvironmentBindings,
                    board.Battle.TailBossPatternSpec, locked);
            }
            var action = pattern.BeginTurn(settled, lockedCenterBlocked: blocked);
            if (action == TailBossPatternAction.Warn)
            {
                var center = pattern.State.LockedCenter;
                var turn = settled.Events.OfType<CombatTurnEvent>().Single(fact =>
                    fact.Kind == CombatEventKind.ControllerTurnStarted && fact.Final.SameTurnProgress(settled.FinalState.Turn));
                var warning = new CombatTerrainShatterWarningEvent(turn, center,
                    center is CellCoord cell ? TerrainShatterGeometry.FireCells(settled.FinalState, cell) : Array.Empty<CellCoord>());
                settled = CombatCommandComposition.WithEvents(settled, settled.Events.Append(warning).ToArray());
            }
            var started = pattern.WithPatternFacts(settled);
            return action switch
            {
                TailBossPatternAction.TerrainShatter => TerrainShatterCalculator.Execute(pattern, started, rules),
                TailBossPatternAction.Sweep => TailSweepCalculator.Execute(pattern, started, rules),
                _ => started
            };
        }

        internal static MovementProjection ProjectEffects(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules)
        {
            return MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId),
                new List<CombatEvent>(), rules: rules);
        }

        internal TailBossPatternCalculator(CombatCommandInput input)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _spec = input.Battle?.TailBossPatternSpec ?? throw new ArgumentException("꼬리 보스 설정이 필요합니다.", nameof(input));
            State = input.State.TailBossPattern ?? throw new ArgumentException("꼬리 보스 상태가 필요합니다.", nameof(input));
            if (!_spec.SupportsThresholdMask(State.ConsumedThresholdMask))
                throw new ArgumentException("꼬리 보스 임계값 기록이 설정 범위를 벗어났습니다.", nameof(input));
            var boss = input.Characters.Single(c => c.EntityId == State.BossId);
            _configuredMaximumHealth = input.RequiredProfile(boss).Definition.MaxHealth;
        }

        /// <summary>호출자는 정산을 실행 순서로 전달한다. 합성 뒤 같은 체력 단계를 다시 읽어도 예약은 복구되지 않는다.</summary>
        internal void ObserveSettlement(CombatCommandTransition settled)
        {
            if (!CanObserve(settled) || State.Phase == TailBossPatternPhase.Finished) return;

            CombatEvent terminalCause = null;
            if (IsTerminal(settled))
            {
                terminalCause = settled.Events.OfType<CombatOutcomeEvent>().SingleOrDefault();
                terminalCause ??= settled.Events.OfType<CombatCharacterEvent>().LastOrDefault(change =>
                    change.Final.EntityId == State.BossId && change.Final.Health.IsDead);
                if (terminalCause == null)
                    throw new InvalidOperationException("꼬리 보스 종료에 대응하는 정산 사건이 없습니다.");
            }

            var bossSteps = settled.HealthExecutions.SelectMany(execution => execution.Steps)
                .Where(step => step.RecipientId == State.BossId).ToLookup(step => step.EvidenceEvent);
            foreach (var occurrence in settled.Events)
            {
                foreach (var step in bossSteps[occurrence].OrderBy(step => step.EvidenceOrdinal))
                {
                    if (!_observed.Add(step)) continue;
                    uint mask = CrossedThresholds(_spec, _configuredMaximumHealth, State.ConsumedThresholdMask, step);
                    if (mask != State.ConsumedThresholdMask)
                        Record(new TailBossPatternState(State.BossId, State.Phase, State.LockedCenter,
                            mask, true, State.LastProcessedControllerTurnSequence, State.ExposureSequence), occurrence);
                }
            }

            if (terminalCause != null)
            {
                _terrainShatterStart = null;
                Record(State.Finish(), terminalCause);
            }
        }

        /// <summary>진영 시작 효과와 반응이 끝난 제안에서 실행할 패턴 동작을 정한다.</summary>
        internal TailBossPatternAction BeginTurn(CombatCommandTransition settled, CellCoord? warningCenter = null,
            bool lockedCenterBlocked = false)
        {
            if (!CanObserve(settled)) return TailBossPatternAction.None;
            ObserveSettlement(settled);
            if (State.Phase == TailBossPatternPhase.Finished) return TailBossPatternAction.None;

            long sequence = settled.FinalState.Turn.ControllerTurnSequence;
            if (sequence <= State.LastProcessedControllerTurnSequence) return TailBossPatternAction.None;
            var start = settled.Events.OfType<CombatTurnEvent>().SingleOrDefault(turn =>
                turn.Kind == CombatEventKind.ControllerTurnStarted && turn.Final.SameTurnProgress(settled.FinalState.Turn));
            if (start == null) return TailBossPatternAction.None;
            if (_terrainShatterStart != null)
                throw new InvalidOperationException("지형 분쇄의 정산 뒤에 다음 진영 시작을 처리해야 합니다.");

            switch (State.Phase, start.Controller)
            {
                case (TailBossPatternPhase.AwaitWarning, Owner.Player):
                    var warningBoard = CombatCommandComposition.Project(settled);
                    var center = warningCenter ?? TerrainShatterGeometry.SelectCenter(warningBoard.State,
                        warningBoard.Characters, warningBoard.EnvironmentBindings, _spec);
                    RecordTurn(start, TailBossPatternPhase.Warning, center, State.PendingSweep);
                    return TailBossPatternAction.Warn;
                case (TailBossPatternPhase.Warning, Owner.Enemy):
                    if (!State.LockedCenter.HasValue || lockedCenterBlocked)
                    {
                        RecordTurn(start, TailBossPatternPhase.Exposed, null, State.PendingSweep);
                        return TailBossPatternAction.None;
                    }
                    _terrainShatterStart = settled;
                    RecordTurn(start, State.Phase, State.LockedCenter, State.PendingSweep);
                    return TailBossPatternAction.TerrainShatter;
                case (TailBossPatternPhase.Exposed, Owner.Player):
                    RecordTurn(start, State.Phase, State.LockedCenter, State.PendingSweep);
                    return TailBossPatternAction.None;
                case (TailBossPatternPhase.Exposed, Owner.Enemy):
                    bool sweep = State.PendingSweep;
                    RecordTurn(start, TailBossPatternPhase.AwaitWarning, null, false);
                    return sweep ? TailBossPatternAction.Sweep : TailBossPatternAction.Retract;
                default:
                    return TailBossPatternAction.None;
            }
        }

        /// <summary>진영 시작 제안을 투영한 분쇄 단계의 정산만 받는다. 분쇄 근거와 고정 중심의 절벽으로 꼬리를 노출한다.</summary>
        internal void CompleteTerrainShatter(CombatCommandTransition settled, CombatEvent terrainChange)
        {
            if (!CanObserve(settled) || State.Phase == TailBossPatternPhase.Finished) return;
            var start = _terrainShatterStart;
            var before = settled.Input.State;
            if (start == null || State.LockedCenter is not CellCoord center ||
                before.TailBossPattern.Phase != TailBossPatternPhase.Warning ||
                before.TailBossPattern.LockedCenter != center ||
                before.TailBossPattern.LastProcessedControllerTurnSequence != State.LastProcessedControllerTurnSequence ||
                !before.SameGameplayValues(start.FinalState.With(tailBossPattern: before.TailBossPattern)) ||
                !settled.Input.EnvironmentBindings.SameValues(start.EnvironmentBindings?.Final ?? start.Input.EnvironmentBindings) ||
                settled.FinalState.Turn.ControllerTurnSequence != State.LastProcessedControllerTurnSequence)
                throw new InvalidOperationException("진영 시작을 투영한 지형 분쇄 정산이 필요합니다.");

            if (IsTerminal(settled))
            {
                ObserveSettlement(settled);
                return;
            }

            var bindings = settled.EnvironmentBindings?.Final ?? settled.Input.EnvironmentBindings;
            if (terrainChange == null || start.Events.Contains(terrainChange) || !settled.Events.Contains(terrainChange) ||
                BoardSurfaceRules.IsUnsupportedCliff(before.Environment, settled.Input.EnvironmentBindings, center) ||
                !BoardSurfaceRules.IsUnsupportedCliff(settled.FinalState.Environment, bindings, center))
                throw new InvalidOperationException("고정 중심의 새 절벽과 분쇄 단계의 근거가 필요합니다.");

            ObserveSettlement(settled);
            _terrainShatterStart = null;
            Record(new TailBossPatternState(State.BossId, TailBossPatternPhase.Exposed, State.LockedCenter,
                State.ConsumedThresholdMask, State.PendingSweep, State.LastProcessedControllerTurnSequence), terrainChange);
        }

        /// <summary>합성 제안에 아직 반영되지 않은 상태 근거만 붙인다. 기존 저장소 게시 검사도 이 제안을 따로 검증한다.</summary>
        internal CombatCommandTransition WithPatternFacts(CombatCommandTransition settled)
        {
            if (!CanObserve(settled)) return settled;
            if (!_input.State.TailBossPattern.SameValues(settled.Input.State.TailBossPattern))
                throw new InvalidOperationException("패턴 제안은 같은 최초 상태에서 합성해야 합니다.");
            var attached = settled.Events.OfType<CombatTailBossPatternStateEvent>().ToArray();
            if (!attached.SequenceEqual(_changes.Take(attached.Length)))
                throw new InvalidOperationException("합성 제안의 앞 패턴 근거가 현재 계산과 다릅니다.");
            if (_changes.Any(change => !settled.Events.Contains(change.Cause)))
                throw new InvalidOperationException("패턴 상태의 정산 근거가 합성 제안에 없습니다.");
            ObserveSettlement(settled);
            var added = _changes.Skip(attached.Length).ToArray();
            if (added.Length == 0 && State.SameValues(settled.FinalState.TailBossPattern)) return settled;

            return CombatCommandComposition.WithEvents(settled, settled.Events.Concat(added).ToArray())
                .WithFinalState(settled.FinalState.With(tailBossPattern: State));
        }

        private bool CanObserve(CombatCommandTransition settled)
        {
            if (settled == null) throw new ArgumentNullException(nameof(settled));
            if (!settled.Accepted || _input.CalculationObserver.HasValue || settled.Input.CalculationObserver.HasValue) return false;
            if (settled.Input.BattleInstanceId != _input.BattleInstanceId ||
                !ReferenceEquals(settled.Input.Battle?.TailBossPatternSpec, _spec) ||
                settled.Input.State.TailBossPattern?.BossId != State.BossId)
                throw new ArgumentException("다른 전투의 꼬리 보스 정산은 읽을 수 없습니다.", nameof(settled));
            return true;
        }

        private bool IsTerminal(CombatCommandTransition settled) =>
            settled.Outcome.IsStageEnded || settled.Characters.Characters.Any(change =>
                change.Final.EntityId == State.BossId && change.Final.Health.IsDead);

        internal static uint CrossedThresholds(TailBossPatternSpec spec, int maximum, uint mask, CombatHealthStep step)
        {
            int before = step.Before.CurrentHealth;
            int after = step.After.CurrentHealth;
            if (after >= before) return mask;
            for (int index = 0; index < spec.HealthThresholdPercents.Count; index++)
            {
                if (TailBossThresholds.IsCrossed(before, after, maximum, spec.HealthThresholdPercents[index]))
                    mask |= 1u << index;
            }
            return mask;
        }

        private void RecordTurn(CombatTurnEvent turn, TailBossPatternPhase phase, CellCoord? center, bool pendingSweep) =>
            Record(new TailBossPatternState(State.BossId, phase, center, State.ConsumedThresholdMask,
                pendingSweep, turn.ControllerTurnSequence, phase == TailBossPatternPhase.Exposed ? State.ExposureSequence : null), turn);

        private void Record(TailBossPatternState final, CombatEvent cause)
        {
            _changes.Add(new CombatTailBossPatternStateEvent(State, final, cause));
            State = final;
        }
    }
}
