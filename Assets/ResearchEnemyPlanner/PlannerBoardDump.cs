using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 연구용 측정(LLMTest/docs/2026-12-03-planner-out-of-process-check-design.md C-0b): 실행 인자 <c>-researchDumpBoards 폴더</c>가
    /// 있을 때만, 게임이 계획 하나를 세울 때마다 그 계획이 받은 것(판·타일 규칙·성향 값)을 <see cref="PlannerBoardCodec"/>으로
    /// 바이트로 바꿔 <c>board_NN.bin</c>에 적고, 그 실행기가 세운 계획과 시간을 <c>board_NN.txt</c>에 적는다.
    /// 다른 실행기(.NET 측정 도구)가 같은 판으로 계획을 세워 견줄 수 있게 하려는 것이다. 인자가 없으면 아무 일도 하지 않는다.
    /// 계획을 도는 일 스레드에서 부른다(메인 스레드가 아니다). 어떤 예외도 밖으로 내보내지 않는다.
    /// </summary>
    internal static class PlannerBoardDump
    {
        internal const string Argument = "-researchDumpBoards";

        private static readonly string Folder = ReadFolder();
        private static int _count;

        internal static bool Enabled => Folder != null;

        /// <summary>계획 하나를 견줄 수 있는 줄들로: 수치 한 줄, 행동 줄들, 행동 전 판 서명들. 두 실행기가 같은 함수를 쓴다.</summary>
        internal static List<string> PlanLines(EnemyTurnPlan plan)
        {
            var stats = plan.Stats;
            var lines = new List<string>
            {
                $"sims={stats.Simulations} reply={stats.ReplySimulations} evals={stats.Evaluations} beam={stats.BeamSteps} fail={stats.Failures} " +
                $"reranked={stats.Reranked} flipped={stats.Flipped} lookaheadReplies={stats.LookaheadReplies}"
            };
            lines.AddRange(plan.Decisions.Select(decision => "decision " + DecisionText(decision)));
            lines.AddRange(plan.Signatures.Select(signature => "signature " + signature));
            return lines;
        }

        internal static string DecisionText(EnemyDecision decision)
        {
            if (decision.Kind == EnemyDecisionKind.EndEnemyPhase) return "End";
            string text = decision.Kind + "#" + decision.ActorId.Value;
            if (decision.Path != null) text += " path " + string.Join(">", decision.Path.Cells.Select(cell => cell.X + "," + cell.Y));
            if (decision.Kind == EnemyDecisionKind.Attack)
                text += " aim " + decision.Aim.Kind +
                        (decision.Aim.Cell.HasValue ? "@" + decision.Aim.Cell.Value.X + "," + decision.Aim.Cell.Value.Y : "") + "/" + decision.Aim.Direction;
            if (!decision.TauntSourceId.IsEmpty) text += " taunt " + decision.TauntSourceId.Value;
            return text;
        }

        /// <summary>
        /// 계획 하나의 입력과 결과를 적는다. 기록 파일에서 <c># </c>로 시작하는 줄은 잰 값이고, 나머지는 <see cref="PlanLines"/>다.
        /// 바이트로 바꾸는 시간은 처음 한 번과, 다섯 번 더 바꾼 값의 중간값을 적는다. 이 실행기 안에서 되살려 다시 바꾼 바이트가
        /// 처음과 같은지도 적는다(이 실행기에서도 왕복이 되는지).
        /// </summary>
        internal static void Record(CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style,
            EnemyTurnPlan plan)
        {
            if (Folder == null || plan == null) return;
            string name = Path.Combine(Folder, "board_" + Interlocked.Increment(ref _count).ToString("D2", CultureInfo.InvariantCulture));
            try
            {
                var culture = CultureInfo.InvariantCulture;
                var root = new object[] { input, rules, style ?? EnemyTurnPlannerStyle.Default };
                var census = new PlannerBoardCodec.Census();
                var watch = Stopwatch.StartNew();
                byte[] bytes = PlannerBoardCodec.Write(root, census);
                double first = watch.Elapsed.TotalMilliseconds;
                var lines = new List<string>
                {
                    "# runtime " + RuntimeInformation.FrameworkDescription,
                    "# bytes " + bytes.Length.ToString(culture),
                    "# objects " + census.Objects.ToString(culture) + " strings " + census.Strings.ToString(culture) +
                    " singletons " + census.Singletons.ToString(culture) + " types " + census.ByType.Count.ToString(culture),
                    "# unsupported " + (census.Unsupported.Count == 0
                        ? "none"
                        : string.Join("; ", census.Unsupported.Select(pair => pair.Key + " x" + pair.Value.ToString(culture)))),
                    "# systemStructs " + (census.SystemStructs.Count == 0 ? "none" : string.Join("; ", census.SystemStructs.Keys)),
                    "# planMs " + plan.Stats.ElapsedMilliseconds.ToString("F1", culture) + " workers " + plan.Stats.Workers.ToString(culture)
                };
                if (census.Unsupported.Count == 0)
                {
                    var times = new double[5];
                    for (int round = 0; round < times.Length; round++)
                    {
                        watch.Restart();
                        PlannerBoardCodec.Write(root);
                        times[round] = watch.Elapsed.TotalMilliseconds;
                    }
                    Array.Sort(times);
                    lines.Add("# writeMs first " + first.ToString("F2", culture) + " median " + times[times.Length / 2].ToString("F2", culture) +
                              " min " + times[0].ToString("F2", culture));
                    watch.Restart();
                    object copy = PlannerBoardCodec.Read(bytes);
                    double read = watch.Elapsed.TotalMilliseconds;
                    bool same = bytes.SequenceEqual(PlannerBoardCodec.Write(copy));
                    lines.Add("# readMs first " + read.ToString("F2", culture) + " rewrite " + (same ? "same" : "DIFF"));
                    File.WriteAllBytes(name + ".bin", bytes);
                }
                lines.Add("# types " + string.Join("; ", census.ByType.Select(pair => pair.Key + " x" + pair.Value.ToString(culture))));
                lines.AddRange(PlanLines(plan));
                File.WriteAllText(name + ".txt", string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                try
                {
                    File.WriteAllText(name + ".error.txt", exception.ToString(), new UTF8Encoding(false));
                }
                catch (Exception)
                {
                    // 적지 못해도 게임은 계속 돈다.
                }
            }
        }

        private static string ReadFolder()
        {
            try
            {
                var arguments = Environment.GetCommandLineArgs();
                for (int index = 0; index + 1 < arguments.Length; index++)
                {
                    if (!string.Equals(arguments[index], Argument, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(arguments[index + 1]);
                    return arguments[index + 1];
                }
            }
            catch (Exception)
            {
                // 인자를 읽을 수 없거나 폴더를 만들 수 없으면 내보내지 않는다.
            }
            return null;
        }
    }
}
