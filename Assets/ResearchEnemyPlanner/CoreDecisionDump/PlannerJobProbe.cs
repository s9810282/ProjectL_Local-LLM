using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Research.Measurement
{
    /// <summary>
    /// 연구 저장소 전용 측정(LLMTest/docs/2026-12-02-planner-multicore-design.md MC-0): 턴 계획 하나를 일 단위로 쪼개 시간을 잰다.
    /// 일 = 빔 한 단계의 (남긴 판, 남은 유닛) 짝 하나(<c>PlannerBeam.CandidateSteps</c> 한 번), 그리고 다시 매김 후보 하나.
    /// 빔의 바깥 반복(<c>PlannerBeam.Run</c>)을 여기서 같은 순서로 다시 돌리고, 일 하나는 빔의 일 함수
    /// (<see cref="PlannerBeam.CandidateSteps"/>)를 그대로 부른다. 그래서 <c>PlannerBeam.Run</c>이 바뀌면 이 파일도 맞춰야 한다 —
    /// 고른 계획이 실제 계획과 같은지(<see cref="Result.Decisions"/>)를 부르는 쪽이 늘 견준다.
    /// 일꾼 하나로 차례대로 돈다(일 하나의 크기를 재는 것이라 나누지 않는다).
    /// 측정 도구(LLMTest/core_port/harness)와 Core 내보내기 시험이 함께 쓴다. 게임 어셈블리에는 들어가지 않는다.
    /// </summary>
    internal static class PlannerJobProbe
    {
        internal sealed class Job
        {
            internal int Step, Node, Unit, Sims, Kept;
            internal double Ms;
            /// <summary>일 안에서 멈춤 자리 사이의 시간(이동 정산 하나, 후보 하나의 정산 + 판 값). 후보 단위로 나눌 때의 일 크기다.</summary>
            internal double[] Items;
        }

        internal sealed class Result
        {
            internal readonly List<Job> Jobs = new List<Job>();
            internal readonly List<double> Rerank = new List<double>();
            internal double TotalMs;
            internal int Units, Steps;
            internal IReadOnlyList<EnemyDecision> Decisions;

            internal double JobMs => Jobs.Sum(j => j.Ms);
            internal double RerankMs => Rerank.Sum();
            /// <summary>일로 나뉘지 않는 몫: 시작 판 값, 단계마다 합치기·고르기.</summary>
            internal double OtherMs => Math.Max(0.0, TotalMs - JobMs - RerankMs);

            /// <summary>유닛 단위로 나눌 때의 계획 시간(일꾼 workers명, 일을 번호 순서로 먼저 빈 일꾼에게).</summary>
            internal double UnitLevel(int workers) =>
                OtherMs + Jobs.GroupBy(j => j.Step).Sum(g => Makespan(g.Select(j => j.Ms).ToArray(), workers)) + Makespan(Rerank, workers);

            /// <summary>후보 단위로 나눌 때의 계획 시간(낙관적: 한 일 안의 이동 정산 → 후보 순서 제약은 보지 않는다).</summary>
            internal double ItemLevel(int workers) =>
                OtherMs + Jobs.GroupBy(j => j.Step).Sum(g => Makespan(g.SelectMany(j => j.Items).ToArray(), workers)) + Makespan(Rerank, workers);

            /// <summary>빔의 일이 얼마든지 잘게 나뉜다고 볼 때(위쪽 한계). 다시 매김은 후보 단위 그대로다.</summary>
            internal double Perfect(int workers) => OtherMs + JobMs / workers + Makespan(Rerank, workers);
        }

        /// <summary>일을 번호 순서로, 가장 먼저 비는 일꾼에게 준다고 볼 때 그 묶음이 끝나는 시간.</summary>
        internal static double Makespan(IReadOnlyList<double> durations, int workers)
        {
            if (durations.Count == 0) return 0.0;
            var free = new double[Math.Max(1, workers)];
            foreach (double duration in durations)
            {
                int pick = 0;
                for (int w = 1; w < free.Length; w++)
                    if (free[w] < free[pick]) pick = w;
                free[pick] += duration;
            }
            return free.Max();
        }

        internal static Result Measure(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style)
        {
            style ??= EnemyTurnPlannerStyle.Default;
            var result = new Result();
            var total = Stopwatch.StartNew();
            var fair = PlannerBoard.Fair(input);
            var root = new PlannerState(fair, StageOutcome.InProgress);
            var evaluator = new PlannerEvaluator(fair, style, PlannerHazards.Create(fair, style.HazardWeight));
            var simulator = new PlannerSimulator(rules);
            var beam = new PlannerBeam(root, evaluator, simulator);

            // ---- PlannerBeam.Run과 같은 순서
            var movable = PlannerEvaluator.Living(root.Input, Owner.Enemy)
                .Where(u => u.ActionUse == UnitActionUse.Available || u.ActionUse == UnitActionUse.Moved)
                .Select(u => u.EntityId.Value).ToArray();
            result.Units = movable.Length;
            var start = new PlannerBeam.Node(root, movable, Array.Empty<(EnemyDecision, string)>(), evaluator.Value(root));
            var best = start;
            var pool = new List<PlannerBeam.Node> { start };
            var seen = new HashSet<string> { PlannerBoard.Signature(root.Input) };
            var frontier = new List<PlannerBeam.Node> { start };
            while (frontier.Count > 0)
            {
                var children = new Dictionary<string, PlannerBeam.Node>();
                var order = new List<string>();
                for (int nodeIndex = 0; nodeIndex < frontier.Count; nodeIndex++)
                {
                    var node = frontier[nodeIndex];
                    if (node.State.IsEnded) continue;
                    foreach (int id in node.Remaining.OrderBy(id => id))
                    {
                        var unit = node.State.Input.Characters.SingleOrDefault(c => c.EntityId.Value == id);
                        if (unit == null || !PlannerEvaluator.OnField(unit)) continue;
                        var scored = new List<(PlannerOption option, PlannerState after, double value, string moved)>();
                        result.Jobs.Add(Run(evaluator, simulator, node.State, unit, scored, result.Steps, nodeIndex, id));
                        var remaining = node.Remaining.Where(r => r != id).ToArray();
                        foreach (var (option, after, value, moved) in scored)
                        {
                            var steps = new List<(EnemyDecision, string)>(node.Steps);
                            string afterSignature = PlannerBoard.Signature(after.Input);
                            if (option.Path != null && option.HasAttack) steps.Add((option.MoveDecision, moved));
                            steps.Add((option.HasAttack ? option.AttackDecision : option.MoveDecision, afterSignature));
                            string key = afterSignature + (after.IsEnded ? "#" + after.Outcome : "");
                            if (!children.TryGetValue(key, out var existing))
                            {
                                order.Add(key);
                                children[key] = new PlannerBeam.Node(after, remaining, steps, value);
                            }
                            else if (existing.Value < value) children[key] = new PlannerBeam.Node(after, remaining, steps, value);
                        }
                    }
                }
                frontier = order.Select(k => children[k]).OrderByDescending(n => n.Value).Take(style.Beam).ToList();
                if (frontier.Count > 0) result.Steps++;
                foreach (var node in frontier)
                    if (seen.Add(PlannerBoard.Signature(node.State.Input) + (node.State.IsEnded ? "#" + node.State.Outcome : "")))
                        pool.Add(node);
                if (frontier.Count > 0 && beam.PlanValue(frontier[0]) > beam.PlanValue(best)) best = frontier[0];
                if (frontier.Count > 0 && frontier[0].State.IsEnded) break;
            }

            // ---- EnemyTurnPlanner.Plan의 다시 매김과 같은 순서
            var chosen = best;
            if (style.Rerank > 0)
            {
                var top = pool.OrderByDescending(n => beam.PlanValue(n)).Take(style.Rerank).ToList();
                if (top.Count >= 2)
                {
                    uint seed = PlannerBoard.Seed(input);
                    PlannerBeam.Node pick = null;
                    double pickValue = double.NegativeInfinity;
                    foreach (var node in top)
                    {
                        var watch = Stopwatch.StartNew();
                        double deep = 0.0;
                        foreach (var _ in PlannerReply.DeepSteps(node.State, evaluator, simulator, seed, (answer, replies) => deep = answer)) { }
                        result.Rerank.Add(watch.Elapsed.TotalMilliseconds);
                        double planValue = deep - beam.IdleCost(node);
                        if (pick == null || planValue > pickValue)
                        {
                            pick = node;
                            pickValue = planValue;
                        }
                    }
                    chosen = pick;
                }
            }
            result.Decisions = chosen.Steps.Select(s => s.decision).ToArray();
            result.TotalMs = total.Elapsed.TotalMilliseconds;
            return result;
        }

        private static Job Run(PlannerEvaluator evaluator, PlannerSimulator simulator, PlannerState board, CharacterCombatFacts unit,
            List<(PlannerOption option, PlannerState after, double value, string moved)> scored, int step, int node, int id)
        {
            int before = simulator.Simulations;
            var items = new List<double>();
            var watch = Stopwatch.StartNew();
            long last = 0;
            var steps = PlannerBeam.CandidateSteps(evaluator, simulator, board, unit, scored);
            using (var enumerator = steps.GetEnumerator())
                while (true)
                {
                    bool more = enumerator.MoveNext();
                    long now = watch.ElapsedTicks;
                    items.Add((now - last) * 1000.0 / Stopwatch.Frequency);
                    last = now;
                    if (!more) break;
                }
            return new Job
            {
                Step = step, Node = node, Unit = id, Sims = simulator.Simulations - before, Kept = scored.Count,
                Ms = watch.Elapsed.TotalMilliseconds, Items = items.ToArray()
            };
        }

        /// <summary>사람이 읽는 요약 줄들.</summary>
        internal static string Summary(string label, Result result, bool samePlan, int[] workerCounts)
        {
            var text = new StringBuilder();
            text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0}: units={1} steps={2} jobs={3} | total={4:F0}ms beam={5:F0} rerank={6:F0} other={7:F0} | samePlan={8}",
                label, result.Units, result.Steps, result.Jobs.Count, result.TotalMs, result.JobMs, result.RerankMs, result.OtherMs, samePlan));
            foreach (var group in result.Jobs.GroupBy(j => j.Step))
            {
                double sum = group.Sum(j => j.Ms), max = group.Max(j => j.Ms);
                text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  step {0}: jobs={1} sum={2:F0}ms max={3:F0}ms({4:P0}) items={5} maxItem={6:F1}ms sims={7}",
                    group.Key + 1, group.Count(), sum, max, sum > 0 ? max / sum : 0.0, group.Sum(j => j.Items.Length),
                    group.Max(j => j.Items.Max()), group.Sum(j => j.Sims)));
            }
            if (result.Rerank.Count > 0)
                text.AppendLine("  rerank: " + string.Join(" ", result.Rerank.Select(ms => ms.ToString("F0", CultureInfo.InvariantCulture))) + " ms");
            text.AppendLine("  workers:    " + string.Join("  ", workerCounts.Select(w => w.ToString().PadLeft(5))));
            text.AppendLine("  unit-level: " + Row(result, workerCounts, result.UnitLevel));
            text.AppendLine("  item-level: " + Row(result, workerCounts, result.ItemLevel));
            text.AppendLine("  perfect:    " + Row(result, workerCounts, result.Perfect));
            return text.ToString();
        }

        private static string Row(Result result, int[] workerCounts, Func<int, double> estimate) =>
            string.Join("  ", workerCounts.Select(w => (result.TotalMs / estimate(w)).ToString("F2", CultureInfo.InvariantCulture).PadLeft(5)));

        /// <summary>내보내기용 JSON 한 덩어리(시간은 0.01ms까지).</summary>
        internal static string Json(Result result, bool samePlan)
        {
            string Num(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
            var text = new StringBuilder();
            text.Append("{\"totalMs\":").Append(Num(result.TotalMs)).Append(",\"units\":").Append(result.Units)
                .Append(",\"steps\":").Append(result.Steps).Append(",\"samePlan\":").Append(samePlan ? "true" : "false")
                .Append(",\"rerank\":[").Append(string.Join(",", result.Rerank.Select(Num))).Append("],\"jobs\":[");
            for (int i = 0; i < result.Jobs.Count; i++)
            {
                var job = result.Jobs[i];
                if (i > 0) text.Append(',');
                text.Append("{\"step\":").Append(job.Step).Append(",\"node\":").Append(job.Node).Append(",\"unit\":").Append(job.Unit)
                    .Append(",\"sims\":").Append(job.Sims).Append(",\"kept\":").Append(job.Kept).Append(",\"ms\":").Append(Num(job.Ms))
                    .Append(",\"items\":[").Append(string.Join(",", job.Items.Select(Num))).Append("]}");
            }
            return text.Append("]}").ToString();
        }
    }
}
