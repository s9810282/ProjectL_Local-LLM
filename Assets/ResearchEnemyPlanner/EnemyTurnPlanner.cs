using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 턴 계획 AI의 입구(연구용, 설계 LLMTest/docs/2026-11-18-core-turn-planner-port-design.md).
    /// 결정 세션(<see cref="EnemyDecisionSession"/>)이 조정 에셋의 <c>DecisionModel = TurnPlanner</c>일 때 지금 AI 대신 이 단계를 돈다.
    /// 턴 전체를 한 번 계획해 옆 캐시에 두고, 세션(행동 하나)마다 지금 판에 맞는 행동을 꺼낸다.
    /// </summary>
    internal static class EnemyTurnPlanner
    {
        /// <summary>
        /// 세션 단계. <paramref name="select"/>로 결정을 넣고 멈춘다. 세션이 그 결정을 거절하고 다시 부르면(설계 TP-6) 다시 계획하고,
        /// 다시 계획해도 같은 결정이거나 또 거절되면 그 행동 하나만 지금 AI(<paramref name="utility"/>)로 고른다(Q-CP4 A).
        /// 계획 중 예외가 나면 그 행동은 지금 AI로 고르고 진단 <see cref="EnemyDecisionDiagnostics.CapHits"/>를 센다(게임이 멈추지 않게).
        /// 계획 계산은 일 스레드에서 돈다(LLMTest/docs/2026-11-18-planner-background-parallel-design.md BP1). 기다리는 동안
        /// <paramref name="waiting"/>(true)를 알리고, 단계는 계산이 끝났는지만 보고 바로 돌아간다.
        /// <paramref name="style"/>은 조정 에셋의 성향 프리셋 값이다(결정 설정 <see cref="EnemyDecisionSettings.PlannerStyle"/>).
        /// </summary>
        internal static IEnumerable<int> Steps(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules,
            EnemyTurnPlannerStyle style, EnemyDecisionSideCache sideCache, EnemyDecisionDiagnostics diagnostics,
            Action<EnemyDecision> select, Func<IEnumerable<int>> utility, Action<bool> waiting = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (style == null) throw new ArgumentNullException(nameof(style));
            if (diagnostics == null) throw new ArgumentNullException(nameof(diagnostics));
            sideCache?.EnterScope(input);
            string signature = PlannerBoard.Signature(input);

            EnemyDecision first = null;
            bool fromCache = false;
            var stored = sideCache?.TurnPlan;
            if (stored != null && stored.TryNext(signature, out var cached))
            {
                first = cached;
                fromCache = true;
                diagnostics.CacheHits++;
            }
            else
            {
                EnemyTurnPlan made = null;
                bool failed = false;
                foreach (var _ in Background(input, rules, style, diagnostics, value => made = value, () => failed = true, waiting))
                    yield return 0;
                if (failed || made == null || !made.TryNext(signature, out first))
                {
                    diagnostics.CapHits++;
                    if (sideCache != null) sideCache.TurnPlan = null;
                    foreach (var step in utility()) yield return step;
                    yield break;
                }
                if (sideCache != null) sideCache.TurnPlan = made;
            }

            select(first);
            yield return 0;

            // 여기로 다시 오면 거절됐다(TP-6). 보관 계획에서 꺼낸 것이면 지금 판으로 다시 계획해 본다.
            if (sideCache != null) sideCache.TurnPlan = null;
            if (fromCache)
            {
                EnemyTurnPlan made = null;
                bool failed = false;
                foreach (var _ in Background(input, rules, style, diagnostics, value => made = value, () => failed = true, waiting))
                    yield return 0;
                if (!failed && made != null && made.TryNext(signature, out var second) && !second.Equals(first))
                {
                    if (sideCache != null) sideCache.TurnPlan = made;
                    select(second);
                    yield return 0;
                    if (sideCache != null) sideCache.TurnPlan = null;
                }
            }
            // 같은 판에서 다시 계획해도 같은 결정이 나오므로(계산이 결정적이다) 바로 지금 AI로 고른다.
            foreach (var step in utility()) yield return step;
        }

        /// <summary>
        /// 계획 하나를 일 스레드에서 돌리고 끝날 때까지 기다린다(설계 BP1·BP2). 결과·진단은 이 반복기를 도는 쪽(메인 스레드)에서 넣는다.
        /// 일 스레드는 공유 객체(옆 캐시·진단)에 쓰지 않는다. 계산이 예외로 끝나면 <paramref name="failed"/>를 부른다.
        /// 세션이 기다리는 도중 버려지면(반복기 Dispose) finally에서 취소 신호를 보내, 일 스레드가 다음 멈춤 자리에서 멈춘다.
        /// </summary>
        private static IEnumerable<int> Background(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules,
            EnemyTurnPlannerStyle style, EnemyDecisionDiagnostics diagnostics, Action<EnemyTurnPlan> completed, Action failed,
            Action<bool> waiting)
        {
            var cancel = new CancellationTokenSource();
            // 일꾼 수는 부르는 쪽(메인 스레드)에서 한 번 읽어 넘긴다(여러 코어 설계 MC5).
            int workers = EnemyTurnPlannerConfig.Workers;
            var task = Task.Run(() => Run(input, rules, style, workers, cancel.Token), cancel.Token);
            // 버려진 계산의 예외도 관찰해 둔다(관찰하지 않은 작업 예외 경고를 막는다). 취소 신호는 계산이 끝난 뒤 버린다.
            task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            task.ContinueWith(_ => cancel.Dispose());
            try
            {
                waiting?.Invoke(true);
                while (!task.IsCompleted) yield return 0;
            }
            finally
            {
                waiting?.Invoke(false);
                if (!task.IsCompleted) cancel.Cancel();
            }
            if (task.Status != TaskStatus.RanToCompletion || task.Result == null)
            {
                failed();
                yield break;
            }
            var plan = task.Result;
            if (diagnostics != null)
            {
                diagnostics.ExpandedNodes += plan.Stats.Evaluations;
                diagnostics.PreviewCalls += plan.Stats.Simulations + plan.Stats.ReplySimulations;
            }
            completed(plan);
        }

        /// <summary>
        /// 일 스레드에서 도는 계획 하나. 계획의 멈춤 자리(행동 정산 한 번 단위)마다 취소를 확인한다.
        /// 계산 동안만 스레드 우선순위를 <see cref="EnemyTurnPlannerConfig.WorkerPriority"/>로 바꾸고 끝나면 되돌린다(우선순위 실험).
        /// 스레드 풀 스레드라 되돌리지 않으면 다른 작업이 낮은 우선순위를 물려받는다.
        /// 일꾼이 둘 이상이면 이 스레드가 일을 나눠 주고 자신도 일꾼 하나로 돈다. 나눠 도는 동안의 취소는 일꾼들이 같은 신호로 확인한다.
        /// 바깥 계획이 켜져 있으면(<see cref="PlannerRemote"/>) 먼저 그쪽에 맡기고, 그 계획을 기다리는 동안에는 우선순위를 바꾸지 않는다.
        /// </summary>
        private static EnemyTurnPlan Run(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style,
            int workers, CancellationToken cancel)
        {
            EnemyTurnPlan made = null;
            // 연구용(LLMTest/docs/2026-12-03-planner-out-of-process-design.md): 실행 인자 -researchPlannerHost가 있을 때만 계획을 게임 밖
            // 계획 프로그램에 먼저 맡긴다. 안 되면(없음·오류·시간 넘김) null이 와서 아래에서 지금처럼 계산한다. 인자가 없으면 아무 일도 없다.
            // 연구용(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §13): 실행 인자 -researchPlannerNative가 있을 때만 계획을 네이티브 DLL에
            // 먼저 맡긴다(프로세스를 띄우지 않는 길). 안 되면 null이 와서 아래 길로 간다. 인자가 없으면 아무 일도 없다.
            if (PlannerNative.Enabled) made = PlannerNative.TryPlan(input, rules, style, cancel);
            if (made == null && PlannerRemote.Enabled) made = PlannerRemote.TryPlan(input, rules, style, cancel);
            if (made == null)
            {
                bool changed = PlannerWorkers.LowerPriority(out var previous);
                try
                {
                    foreach (var _ in Plan(input, rules, null, value => made = value, style, workers, cancel))
                        cancel.ThrowIfCancellationRequested();
                }
                finally
                {
                    if (changed) Thread.CurrentThread.Priority = previous;
                }
            }
            // 연구용 측정: 실행 인자 -researchDumpBoards가 있을 때만 이 계획이 받은 판과 세운 계획을 파일에 적는다(평소에는 아무 일도 없다).
            if (PlannerBoardDump.Enabled) PlannerBoardDump.Record(input, rules, style, made);
            return made;
        }

        /// <summary>
        /// 측정 전용(기믹 경고 읽기 계획 TP-12): 다시 매김 후보마다 (끝 판, 계획 값 = 빠른 V − 행동 규칙 벌점, 깊은 V − 벌점)을 알린다.
        /// 계획을 시작한 스레드에서, 후보 순서대로 부른다(일꾼이 여럿이어도 같다 — 깊은 V를 다 구한 뒤 순서대로 알린다).
        /// 평소에는 null이라 아무 일도 하지 않는다(<see cref="PlannerSimulator.Observe"/>와 같은 꼴).
        /// </summary>
        internal static Action<PlannerState, double, double> ObserveRerank;

        /// <summary>
        /// 턴 계획 하나: 공정 입력(설계 TP-3) → 빔 탐색 → 다시 매김(빠른 V 상위 <see cref="EnemyTurnPlannerStyle.Rerank"/>개를 깊은 V로).
        /// 행동 규칙(<see cref="EnemyTurnPlannerStyle.MustAct"/>)을 켜면 다시 매김 후보를 고를 때와 깊은 V를 견줄 때도
        /// 같은 벌점(<see cref="PlannerBeam.IdleCost"/>)을 뺀다(시뮬레이터 <c>_rerank</c>와 같다). 끄면 벌점이 0이라 값이 그대로다.
        /// 결과는 행동마다 "행동 전 판 서명"을 붙인 계획이다. 시험·측정 도구는 이 함수를 예외 거름 없이 직접 부른다.
        /// style은 성향·계산 크기 값이다(null이면 <see cref="EnemyTurnPlannerStyle.Default"/>). 게임은 조정 에셋의 프리셋 값을 넘긴다.
        /// </summary>
        /// <param name="workers">
        /// 일꾼 수(LLMTest/docs/2026-12-02-planner-multicore-design.md MC5). 빔 단계의 일과 다시 매김 후보를 이 수만큼 나눠 돈다.
        /// 고르는 계획은 일꾼 수와 상관없이 같다. 1이면 나누지 않고 이 반복기를 도는 스레드에서만 돈다. 둘 이상이면 나눠 도는 동안
        /// 이 반복기의 한 걸음이 길어진다(빔 한 단계, 다시 매김 전체). 0 이하면 측정 전용 값
        /// (<see cref="EnemyTurnPlannerConfig.WorkersOverride"/>)이 있을 때 그 수, 없으면 1이다. 게임은
        /// <see cref="EnemyTurnPlannerConfig.Workers"/>를 넘긴다.
        /// </param>
        /// <param name="cancel">나눠 도는 일꾼들이 멈춤 자리마다 확인하는 취소 신호. 일꾼이 하나일 때는 반복기를 도는 쪽이 확인한다.</param>
        internal static IEnumerable<int> Plan(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules,
            EnemyDecisionDiagnostics diagnostics, Action<EnemyTurnPlan> completed, EnemyTurnPlannerStyle style = null,
            int workers = 0, CancellationToken cancel = default)
        {
            var watch = Stopwatch.StartNew();
            style ??= EnemyTurnPlannerStyle.Default;
            if (workers <= 0) workers = Math.Max(1, EnemyTurnPlannerConfig.WorkersOverride);
            var fair = PlannerBoard.Fair(input);
            var root = new PlannerState(fair, StageOutcome.InProgress);
            // 일꾼 묶음(설계 MC1): 평가기·시뮬레이터·기믹 예보를 일꾼마다 한 벌씩 둔다. 첫 묶음은 여기서 만들고 나머지는 처음 쓸 때 만든다.
            // 기믹 경고 읽기(설계 GF2): 예보는 계획이 보는 공정 입력에서 만든다. 무게 0이나 빈 예보면 null이다.
            var pool = new PlannerWorkers(fair, rules, style, workers, cancel);
            var beam = new PlannerBeam(root, pool);
            foreach (var _ in beam.Run()) yield return 0;
            var chosen = beam.Best;
            int beamSimulations = pool.Simulations;
            bool reranked = false;
            int lookaheadReplies = 0;
            if (style.Rerank > 0)
            {
                var top = beam.Pool.OrderByDescending(n => beam.PlanValue(n)).Take(style.Rerank).ToList();
                if (top.Count >= 2)
                {
                    uint seed = PlannerBoard.Seed(input);
                    // 후보마다의 깊은 V는 서로 독립이라 일꾼들이 나눠 구한다(설계 MC4). 고르기는 아래에서 원래 순서로 한다.
                    var deep = new double[top.Count];
                    var replies = new int[top.Count];
                    foreach (var _ in pool.Run(top.Count, (worker, index) => PlannerReply.DeepSteps(top[index].State, worker.Evaluator,
                                 worker.Simulator, seed, (value, count) => { deep[index] = value; replies[index] = count; })))
                        yield return 0;
                    PlannerBeam.Node pick = null;
                    double pickValue = double.NegativeInfinity;
                    for (int index = 0; index < top.Count; index++)
                    {
                        var node = top[index];
                        lookaheadReplies += replies[index];
                        double total = deep[index] - beam.IdleCost(node);
                        ObserveRerank?.Invoke(node.State, beam.PlanValue(node), total);
                        if (pick == null || total > pickValue)
                        {
                            pick = node;
                            pickValue = total;
                        }
                    }
                    chosen = pick;
                    reranked = true;
                }
            }
            // 셈 칸(설계 MC7): 정산 수·판 매김 수는 묶음마다 센 것의 합이다. 일마다 하는 정산·판 매김이 정해져 있어 일꾼 수와 상관없이 같다.
            int simulations = pool.Simulations, evaluations = pool.Evaluations;
            if (diagnostics != null)
            {
                diagnostics.ExpandedNodes += evaluations;
                diagnostics.PreviewCalls += simulations;
            }
            var steps = new List<(EnemyDecision, string)>(chosen.Steps.Count);
            string before = PlannerBoard.Signature(input);
            foreach (var (decision, after) in chosen.Steps)
            {
                steps.Add((decision, before));
                before = after;
            }
            completed(new EnemyTurnPlan(steps, before,
                new EnemyTurnPlanStats(beamSimulations, simulations - beamSimulations, evaluations, beam.BeamSteps,
                    pool.Failures, pool.LastFailure, reranked, !ReferenceEquals(chosen, beam.Best), watch.Elapsed.TotalMilliseconds,
                    lookaheadReplies, pool.Count, pool.Bundles)));
        }
    }
}
