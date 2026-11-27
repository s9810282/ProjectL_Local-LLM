using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    internal sealed class StageGimmickComposition
    {
        // 등록 목록과 실행 순서는 한 곳에서 관리하며, 이동 규칙의 연결 여부로 지원 기믹이 달라지지 않는다.
        internal static StageGimmickComposition Default { get; } = Create(null);
        private readonly IStageGimmickRule[] _rules;

        internal static StageGimmickComposition WithMovementRules(IReadOnlyList<IMovementTileRule> rules)
        {
            MovementEnvironmentCalculator.RequireRules(rules);
            return Create(rules);
        }

        private static StageGimmickComposition Create(IReadOnlyList<IMovementTileRule> rules) =>
            new StageGimmickComposition(new IStageGimmickRule[] {
                new TornadoGimmickRule(rules), new RailwayGimmickRule(rules), new HaboobGimmickRule(), new RockfallGimmickRule(rules),
                new MeteorGimmickRule(rules), new LavaEruptionGimmickRule(rules), new LavaChainGimmickRule(rules),
                new WhiteFlameGimmickRule() });

        internal StageGimmickComposition(IReadOnlyList<IStageGimmickRule> rules)
        {
            _rules = (rules ?? throw new ArgumentNullException(nameof(rules))).ToArray();
            if (_rules.Any(r => r == null || r.Key == StageGimmickKey.None || !Enum.IsDefined(typeof(StageGimmickKey), r.Key)) ||
                _rules.Select(r => r.Key).Distinct().Count() != _rules.Length)
                throw new InvalidOperationException("기믹 처리기 종류가 잘못되었거나 중복되었습니다.");
        }

        internal void ValidateDefinitions(IReadOnlyList<StageGimmickSpec> definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            if (definitions.Any(d => d == null) || definitions.Select(d => d.GimmickKey).Distinct().Count() != definitions.Count ||
                definitions.Any(d => !_rules.Any(r => r.Key == d.GimmickKey)))
                throw new InvalidOperationException("기믹 정의가 중복되었거나 등록된 처리기가 없습니다.");
        }

        // 스테이지 시드에서 처음부터 재현할 수 있는 초기 배치만 같은 입력으로 게시 검증한다.
        internal static bool ReplaysFromStageSeed(IReadOnlyList<StageGimmickSpec> definitions) =>
            definitions.Any(d => d is WhiteFlameGimmickSpec);

        internal static CombatCommandState Initialize(CombatCommandState state, IReadOnlyList<StageGimmickSpec> definitions,
            EnvironmentSemanticBindings bindings = null, CellCoord? tailCell = null, int? timelineSeed = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            Default.ValidateDefinitions(definitions);
            var entries = new List<StageGimmickState>();
            List<(IAssembledBoardGimmickRule Rule, StageGimmickSpec Definition, StageGimmickId Id)> deferred = null;
            uint random = timelineSeed.HasValue && ReplaysFromStageSeed(definitions)
                ? EnvironmentRandom.InitialState(timelineSeed.Value) : state.EnvironmentProgress.RandomState;
            for (int i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];
                var rule = Default._rules.Single(r => r.Key == definition.GimmickKey);
                var id = new StageGimmickId(i + 1);
                if (rule is IAssembledBoardGimmickRule boardRule)
                {
                    deferred ??= new List<(IAssembledBoardGimmickRule, StageGimmickSpec, StageGimmickId)>();
                    deferred.Add((boardRule, definition, id));
                    continue;
                }
                var entry = rule.Initialize(state, definition, id, ref random);
                if (entry != null) entries.Add(entry);
            }
            if (deferred != null)
            {
                var assembled = state.With(gimmicks: new StageGimmickStateSet(entries));
                foreach (var (rule, definition, id) in deferred)
                    entries.Add(rule.InitializeOnBoard(assembled, bindings ?? EnvironmentSemanticBindings.Empty,
                        tailCell, definition, id, ref random));
            }
            var gimmicks = new StageGimmickStateSet(entries);
            gimmicks.ValidateDefinitions(definitions, state.BoardWidth, state.BoardHeight);
            var progress = state.EnvironmentProgress;
            return state.With(gimmicks: gimmicks,
                environmentProgress: new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, random));
        }

        /// <summary>
        /// 도착 반응이 있는 기믹(<see cref="IStageGimmickEntryRule"/>)을 등록 순서대로 적용한다.
        /// 이동 계산의 도착 지점은 이 함수 하나만 부르며, 새 도착 반응 기믹은 규칙에 인터페이스만 구현한다.
        /// </summary>
        internal static void ApplyEntry(MovementProjection projection, EntityId arriver)
        {
            if (projection == null) throw new ArgumentNullException(nameof(projection));
            foreach (var (entry, definition, id) in EntryRules(projection.Input.Battle))
                entry.ApplyEntry(projection, definition, id, arriver);
        }

        internal static bool HasEntryRules(CombatBattleFacts battle) => EntryRules(battle).Any();

        /// <summary>
        /// 게시 근거 검증을 선언한 기믹(<see cref="IStageGimmickPublicationRule"/>)을 등록 순서대로 부른다.
        /// 검증기는 전이에 자기 기믹 사건·상태가 없으면 아무것도 하지 않는다.
        /// </summary>
        internal static void ValidatePublication(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> preparedCharacters)
        {
            if (transition == null) throw new ArgumentNullException(nameof(transition));
            foreach (var rule in Default._rules)
                if (rule is IStageGimmickPublicationRule publication)
                    publication.ValidatePublication(transition, preparedCharacters);
        }

        /// <summary>
        /// 현재 기믹 상태 중 증원 회피 범위를 선언한 기믹(<see cref="IStageGimmickReinforcementRule"/>)의 칸을 더한다.
        /// 증원 계산은 이 함수 하나만 부르고 개별 기믹을 알지 않는다.
        /// </summary>
        internal static void AddReinforcementAvoidCells(CombatCommandInput input, ISet<CellCoord> cells)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            foreach (var state in input.State.Gimmicks.Entries)
                if (Default._rules.SingleOrDefault(r => r.Key == state.Key) is IStageGimmickReinforcementRule rule)
                    rule.AddReinforcementAvoidCells(input, state, cells);
        }

        private static IEnumerable<(IStageGimmickEntryRule Rule, StageGimmickSpec Definition, StageGimmickId Id)> EntryRules(
            CombatBattleFacts battle)
        {
            var definitions = battle?.GimmickDefinitions;
            if (definitions == null || definitions.Count == 0) yield break;
            foreach (var rule in Default._rules)
            {
                if (rule is not IStageGimmickEntryRule entry) continue;
                for (int i = 0; i < definitions.Count; i++)
                    if (definitions[i].GimmickKey == rule.Key)
                        yield return (entry, definitions[i], new StageGimmickId(i + 1));
            }
        }

        internal IEnumerable<HazardCellFact?> ForecastSteps(CombatCommandInput input, long lastBoundaryCount)
        {
            var definitions = input.Battle?.GimmickDefinitions;
            if (definitions == null) yield break;
            ValidateDefinitions(definitions);
            foreach (var rule in _rules)
            {
                for (int i = 0; i < definitions.Count; i++)
                {
                    yield return null;
                    if (definitions[i].GimmickKey != rule.Key) continue;
                    using var child = rule.EnumerateForecast(input, definitions[i], new StageGimmickId(i + 1), lastBoundaryCount);
                    while (child.MoveNext()) yield return child.Current;
                }
            }
        }

        internal (StageGimmickKey Key, object Reads)[] CaptureForecastReads(CombatCommandInput input)
        {
            var definitions = input.Battle?.GimmickDefinitions;
            if (definitions == null) return Array.Empty<(StageGimmickKey Key, object Reads)>();

            var reads = new List<(StageGimmickKey Key, object Reads)>(definitions.Count);
            foreach (var rule in _rules)
            {
                for (int i = 0; i < definitions.Count; i++)
                {
                    var definition = definitions[i];
                    if (definition.GimmickKey != rule.Key) continue;
                    reads.Add((rule.Key, rule.CaptureForecastReads(input, definition, new StageGimmickId(i + 1))));
                }
            }
            return reads.ToArray();
        }

        internal CombatCommandTransition TryAdvance(CombatCommandInput input, StageGimmickBoundary? boundary)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (boundary.HasValue && (boundary.Value.EndedSide != Owner.Player && boundary.Value.EndedSide != Owner.Enemy ||
                boundary.Value.CompletedControllerTurnCount < 1 || boundary.Value.CompletedControllerTurnCount != input.State.Turn.CompletedControllerTurnCount))
                throw new InvalidOperationException("기믹 종료 경계가 입력의 완료 누계와 일치해야 합니다.");
            if (input.State.Phase == CombatFlowPhase.Finished || input.Battle == null || input.Battle.GimmickDefinitions.Count == 0) return null;
            var definitions = input.Battle.GimmickDefinitions;
            ValidateDefinitions(definitions);
            if (!boundary.HasValue && definitions.Any(d => d.GimmickKey != StageGimmickKey.Railway))
                throw new InvalidOperationException("예약 기믹에는 완료 진영 경계가 필요합니다.");
            var steps = new List<CombatCommandTransition>();
            var projected = input;
            var phase = boundary?.Phase ?? StageGimmickBoundaryPhase.Scheduled;
            foreach (var rule in _rules)
            {
                if (!rule.RunsAt(phase)) continue;
                for (int i = 0; i < definitions.Count; i++)
                {
                    if (definitions[i].GimmickKey != rule.Key) continue;
                    var step = rule.TryAdvance(projected, definitions[i], new StageGimmickId(i + 1), boundary);
                    if (step == null) continue;
                    if (!step.Accepted || !ReferenceEquals(step.Input, projected) ||
                        !step.FinalState.Turn.SameValues(projected.State.Turn))
                        throw new InvalidOperationException("기믹은 원본 턴 사실을 보존한 수락 전이만 반환해야 합니다.");
                    steps.Add(step);
                    if (step.Outcome.IsStageEnded) return CombatCommandComposition.Merge(input, steps);
                    projected = CombatCommandComposition.Project(step);
                }
            }
            return steps.Count == 0 ? null : CombatCommandComposition.Merge(input, steps);
        }
    }
}
