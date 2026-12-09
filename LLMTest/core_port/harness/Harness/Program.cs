using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Tests.Core;

public static class HarnessProgram
{
    public static int Main(string[] args)
    {
        // --no-memo: 예상 피해 기억을 끈다(기억 설계 DM-a의 기준 결정 기록 만들기). 어느 모드에나 붙일 수 있다.
        if (args.Contains("--no-memo"))
        {
            PlannerDamageMemo.Disabled = true;
            args = args.Where(a => a != "--no-memo").ToArray();
        }
        // -researchPlannerHost 경로, -researchPlannerHostLog 파일, -researchPlannerHostTimeout 밀리초: 계획 AI(PlannerRemote)가 실행 인자에서
        // 바로 읽는다(다른 프로세스 설계 C-1b). 여기서는 모드 인자에 섞이지 않게 걸러 내기만 한다.
        // -researchPlannerNative DLL경로, -researchPlannerNativeLog 파일, -researchPlannerNativeWorkers N: 네이티브 DLL 연결(PlannerNative)이
        // 같은 식으로 읽는다(IL2CPP·배포 설계 §13).
        foreach (string research in new[] { "-researchPlannerHost", "-researchPlannerHostLog", "-researchPlannerHostTimeout",
                     "-researchPlannerPrestart", "-researchPlannerWarm",
                     "-researchPlannerNative", "-researchPlannerNativeLog", "-researchPlannerNativeWorkers" })
        {
            int at = Array.FindIndex(args, a => string.Equals(a, research, StringComparison.OrdinalIgnoreCase));
            if (at >= 0 && at + 1 < args.Length) args = args.Where((a, i) => i != at && i != at + 1).ToArray();
        }
        // --workers N|auto: 계획 하나를 나눠 도는 일꾼 수(여러 코어 설계 MC5). 어느 모드에나 붙일 수 있다.
        // 붙이지 않으면 1(나누지 않음)이라 측정이 전과 같다. auto는 이 PC의 논리 코어 수로 식이 고른 값이다.
        EnemyTurnPlannerConfig.WorkersOverride = 1;
        int workersAt = Array.IndexOf(args, "--workers");
        bool workersGiven = workersAt >= 0 && workersAt + 1 < args.Length;
        if (workersGiven)
        {
            EnemyTurnPlannerConfig.WorkersOverride = args[workersAt + 1] == "auto"
                ? EnemyTurnPlannerConfig.AutoWorkers(Environment.ProcessorCount)
                : int.Parse(args[workersAt + 1]);
            args = args.Where((a, i) => i != workersAt && i != workersAt + 1).ToArray();
        }
        if (args.Length > 0 && args[0] == "scale")
            return Scale(args.Length > 1 ? args[1].Split(',') : new[] { "N5", "N8", "T8", "G16" },
                args.Length > 2 ? int.Parse(args[2]) : 3,
                args.Length > 3 ? args[3].Split(',').Select(int.Parse).ToArray() : new[] { 1, 2, 3, 6 });
        if (args.Length > 1 && args[0] == "remotecheck")
            return RemoteCheck(args[1].Split(','), args.Length > 2 ? args[2] : "normal");
        // 네이티브 DLL 확인(IL2CPP·배포 설계 §13 PN5). DLL 경로는 실행 인자 -researchPlannerNative로 준다.
        if (args.Length > 1 && args[0] == "nativecheck")
            return NativeCheck(args[1].Split(','), args.Length > 2 ? int.Parse(args[2]) : 3);
        // 게임이 시작할 때 도는 자체 점검과 같은 함수를 이 도구에서 부른다(IL2CPP·배포 설계 §19 DP2). DLL은 -researchPlannerNative로 준다.
        // 인자: 판 폴더(바로 아래 폴더들의 board_NN.bin을 읽는다), 결과 파일. 결과의 첫 줄이 status=ok가 아니면 종료 값 1이다.
        if (args.Length > 2 && args[0] == "selfcheck")
        {
            PlannerNative.SelfCheck(args[1], args[2]);
            string[] result = System.IO.File.Exists(args[2]) ? System.IO.File.ReadAllLines(args[2]) : new[] { "(no result file)" };
            foreach (string line in result) Console.WriteLine(line);
            return result[0].StartsWith("status=ok ", StringComparison.Ordinal) ? 0 : 1;
        }
        // 데우는 판 만들기와 데우기 확인(다른 프로세스 설계 §14 C-2a).
        if (args.Length > 1 && args[0] == "warmboards")
            return WarmBoards(args[1], args.Length > 2 ? args[2].Split(',') : WarmFixtureIds, args.Length > 3 ? int.Parse(args[3]) : 1);
        if (args.Length > 3 && args[0] == "warmcheck")
            return WarmCheck(args[1], args[2], args[3].Split(','), args.Length > 4 ? int.Parse(args[4]) : 3000,
                args.Length > 5 ? int.Parse(args[5]) : 500, workersGiven ? "--workers " + EnemyTurnPlannerConfig.WorkersOverride : "");
        if (args.Length > 2 && args[0] == "hostcheck")
            return HostCheck(args[1], args[2].Split(','), args.Length > 3 ? int.Parse(args[3]) : 2,
                workersGiven ? "--workers " + EnemyTurnPlannerConfig.WorkersOverride : "");
        if (args.Length > 1 && args[0] == "boardplan")
            return BoardPlan(args[1], args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1, 2, 6 },
                args.Length > 3 ? int.Parse(args[3]) : 3);
        if (args.Length > 0 && args[0] == "boardcodec")
            return BoardCodec(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids,
                args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1, 7 });
        if (args.Length > 0 && args[0] == "memocheck")
            return MemoCheck(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids,
                args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1, 7 });
        if (args.Length > 0 && args[0] == "tests")
            return new NUnitLite.AutoRun(typeof(HarnessProgram).Assembly).Execute(args.Skip(1).ToArray());
        if (args.Length > 0 && args[0] == "turns") return Turns(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "breakdown") return Breakdown(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "jobs") return Jobs(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "profile") return Profile(args.Length > 1 ? args[1] : "N8");
        if (args.Length > 0 && args[0] == "cancel") return Cancel(args.Length > 1 ? args[1] : "G16");
        if (args.Length > 0 && args[0] == "air") return Air(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "allocparts") return AllocParts(args.Length > 1 ? args[1] : "N8");
        if (args.Length > 0 && args[0] == "alloc") return Alloc(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "alloccount") return AllocCount(args.Length > 1 ? args[1].Split(',') : new[] { "N5", "N8", "T8", "G16" });
        if (args.Length > 0 && args[0] == "allocbytype") return AllocByType(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "settlerepeat") return SettleRepeat(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "allocbysite") return AllocBySite(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "bench") return Bench(args.Length > 1 ? args[1].Split(',') : new[] { "N5", "N8", "T8", "G16" },
            args.Length > 2 ? int.Parse(args[2]) : 3);
        if (args.Length > 0 && args[0] == "settle") return Settle(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids);
        if (args.Length > 0 && args[0] == "style") return Style(args.Length > 1 ? args[1] : "N8");
        if (args.Length > 0 && args[0] == "valuefix")
            return ValueFix(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids,
                args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1, 7 },
                args.Length > 3 && args[3] == "show");
        if (args.Length > 0 && args[0] == "seq")
            return Sequential(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids, args.Length > 2 && args[2] == "weak");
        if (args.Length > 0 && args[0] == "lookahead")
            return Lookahead(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids,
                args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1 });
        if (args.Length > 1 && args[0] == "dump")
            return Dump(args[1], args.Length > 2 ? args[2].Split(',') : EnemyAiBenchmarkFixtures.Ids,
                args.Length > 3 ? args[3].Split(',').Select(int.Parse).ToArray() : new[] { 1, 7 },
                args.Length > 4 ? args[4] != "l0" : EnemyTurnPlannerStyle.Default.Lookahead);
        // 새 룰 tac 연기 시험(LLMTest/docs/2026-12-08-tac-core-port-design.md §11.1): 벤치마크 판에서 새 룰 세 종류로 적 턴 전체를 게임처럼 돈다.
        // 인자: 판 ID들(MIX = 병종 넷 · 벽 · 본진이 있는 판, TER = MIX에 지형과 속박 · 무장 해제를 더한 판, STL = 적의 체력이 낮은 판),
        // 씨앗들, 결정 기록을 적을 파일("-"면 적지 않음), 적 턴 수(기본 1. 2 이상이면 플레이어가 아무것도 하지 않고 턴을 넘긴다).
        // 기존 모드의 동작은 바꾸지 않는다.
        if (args.Length > 0 && args[0] == "tac")
            return Tac(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids.Concat(new[] { "MIX", "TER", "STL" }).ToArray(),
                args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1 },
                args.Length > 3 && args[3] != "-" ? args[3] : null, args.Length > 4 ? int.Parse(args[4]) : 1);
        // 새 룰 위의 LLM 고르는 층 확인(LLMTest/docs/2026-12-09-tac-llm-unity-design.md §5의 하네스 몫). LLM은 쓰지 않고 가짜 묻는 길로 돈다.
        // 인자는 tac 모드와 같다: 판 ID들, 씨앗들, 결정 기록을 적을 파일("-"면 적지 않음), 적 턴 수(기본 2).
        if (args.Length > 0 && args[0] == "tacllm")
            return TacLlm(args.Length > 1 ? args[1].Split(',') : EnemyAiBenchmarkFixtures.Ids.Concat(new[] { "MIX", "TER", "STL" }).ToArray(),
                args.Length > 2 ? args[2].Split(',').Select(int.Parse).ToArray() : new[] { 1 },
                args.Length > 3 && args[3] != "-" ? args[3] : null, args.Length > 4 ? int.Parse(args[4]) : 2);
        var ids = args.Length > 0 ? args[0].Split(',') : EnemyAiBenchmarkFixtures.Ids;
        var seeds = args.Length > 1 ? args[1].Split(',').Select(int.Parse).ToArray() : new[] { 1 };
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var planner = new EnemyDecisionSettings(decisionModel: EnemyDecisionModel.TurnPlanner);
        int failures = 0;
        Console.WriteLine("fixture seed | utility ms | plan ms  sims  replySims evals beamSteps actions maxStepMs steps fail flip | turn: actions rejects fallbacks cacheHits ms | decisions");
        foreach (var id in ids)
            foreach (var seed in seeds)
            {
                var input = EnemyAiBenchmarkFixtures.Build(id, seed);
                var mainFacts = input.Characters.Single(c => c.OwnershipRole == ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster.CharacterOwnershipRole.Main);
                input = input.WithWorld(input.State, input.Characters, input.Main.With(currentHealth: mainFacts.Health.CurrentHealth,
                    persistentMaxHealth: mainFacts.Health.MaxHealth, persistentAttack: mainFacts.Stats.AttackPower),
                    input.SoulCounts, input.Souls, input.EnvironmentBindings);
                try
                {
                    // ① 지금 AI 결정 하나
                    var watch = Stopwatch.StartNew();
                    using (var session = new EnemyDecisionSession(input, rules, EnemyDecisionSettings.Default))
                        while (!session.IsReady) { session.Step(); if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
                    double utilityMs = watch.Elapsed.TotalMilliseconds;

                    // ② 계획 하나(예외 거름 없이)
                    EnemyTurnPlan plan = null;
                    var diagnostics = new EnemyDecisionDiagnostics();
                    watch.Restart();
                    double maxStep = 0; int steps = 0; long last = watch.ElapsedTicks;
                    foreach (var _ in EnemyTurnPlanner.Plan(input, rules, diagnostics, value => plan = value))
                    {
                        steps++;
                        long now = watch.ElapsedTicks;
                        maxStep = Math.Max(maxStep, (now - last) * 1000.0 / Stopwatch.Frequency);
                        last = now;
                    }
                    double planMs = watch.Elapsed.TotalMilliseconds;
                    var stats = plan.Stats;

                    // ③ 적 턴 전체를 게임처럼: 행동마다 새 세션, 같은 옆 캐시
                    var cache = new EnemyDecisionSideCache();
                    var board = input;
                    int actions = 0, rejects = 0, fallbacks = 0, hits = 0;
                    var done = new List<string>();
                    watch.Restart();
                    for (int guard = 0; guard < 64; guard++)
                    {
                        var turnDiag = new EnemyDecisionDiagnostics();
                        using var session = new EnemyDecisionSession(board, rules, planner, turnDiag, cache);
                        CombatCommandTransition transition = null;
                        while (true)
                        {
                            while (!session.IsReady) { session.Step(); if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
                            transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
                            if (transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                            rejects++;
                            session.RejectSelected();
                        }
                        fallbacks += turnDiag.CapHits;
                        hits += turnDiag.CacheHits;
                        var decision = session.Decision;
                        done.Add(decision.Kind == EnemyDecisionKind.EndEnemyPhase ? "End"
                            : decision.Kind + "#" + decision.ActorId.Value);
                        if (!transition.Accepted) { done.Add("REJECTED-END"); break; }
                        if (decision.Kind == EnemyDecisionKind.EndEnemyPhase || transition.Outcome.IsStageEnded) break;
                        actions++;
                        board = CombatCommandComposition.Project(transition);
                    }
                    double turnMs = watch.Elapsed.TotalMilliseconds;
                    if (stats.Failures > 0) Console.WriteLine("   last failure: " + stats.LastFailure);
                    Console.WriteLine($"{id,-4} {seed,3} | {utilityMs,8:F1} | {planMs,8:F1} {stats.Simulations,5} {stats.ReplySimulations,8} {stats.Evaluations,5} {stats.BeamSteps,4} {plan.Count,6} {maxStep,8:F2} {steps,6} {stats.Failures,4} {(stats.Flipped ? "Y" : "-")} | {actions,3} {rejects,3} {fallbacks,3} {hits,3} {turnMs,8:F1} | {string.Join(" ", done)}");
                }
                catch (Exception e)
                {
                    failures++;
                    Console.WriteLine($"{id,-4} {seed,3} | ERROR {e.GetType().Name}: {e.Message}");
                    Console.WriteLine(e.StackTrace?.Split('\n').Take(40).Aggregate((a, b) => a + "\n" + b));
                }
            }
        return failures;
    }

    static int Profile(string id)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var input = EnemyAiBenchmarkFixtures.Build(id, 1);
        var root = new PlannerState(PlannerBoard.Fair(input), ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.StageOutcome.InProgress);
        var evaluator = new PlannerEvaluator(root.Input);
        var simulator = new PlannerSimulator(rules);
        var enemies = PlannerEvaluator.Living(root.Input, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy).ToArray();
        evaluator.Value(root); // 데우기
        foreach (var u0 in enemies) foreach (var p0 in PlannerCandidates.Paths(root.Input, u0).Take(2)) { var b0 = simulator.ApplyEnemy(root, EnemyDecision.Move(u0.EntityId, p0, default)); if (b0 != null) { evaluator.Value(b0); evaluator.QuickMoveScore(root.Input, u0, p0.Endpoint); } }
        var w = Stopwatch.StartNew();
        int n = 0;
        for (int r = 0; r < 20; r++) foreach (var u in enemies) { PlannerCandidates.Aims(root.Input, u, null).ToArray(); n++; }
        Console.WriteLine($"GetAttackRange per unit: {w.Elapsed.TotalMilliseconds / n:F3} ms");
        var paths = enemies.SelectMany(u => PlannerCandidates.Paths(root.Input, u).Take(5).Select(p => (u, p))).ToArray();
        w.Restart();
        foreach (var (u, p) in paths) simulator.ApplyEnemy(root, EnemyDecision.Move(u.EntityId, p, default));
        Console.WriteLine($"ApplyEnemy move: {w.Elapsed.TotalMilliseconds / paths.Length:F3} ms ({paths.Length})");
        var boards = paths.Select(x => simulator.ApplyEnemy(root, EnemyDecision.Move(x.u.EntityId, x.p, default))).Where(b => b != null).ToArray();
        w.Restart();
        foreach (var b in boards) evaluator.Value(b);
        Console.WriteLine($"Value (warm reach): {w.Elapsed.TotalMilliseconds / boards.Length:F3} ms");
        w.Restart();
        foreach (var b in boards) evaluator.Risk(b.Input, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy);
        Console.WriteLine($"  Risk: {w.Elapsed.TotalMilliseconds / boards.Length:F3} ms");
        w.Restart();
        foreach (var b in boards) evaluator.Opportunity(b.Input, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy);
        Console.WriteLine($"  Opportunity: {w.Elapsed.TotalMilliseconds / boards.Length:F3} ms");
        w.Restart();
        foreach (var b in boards) evaluator.GoalTerm(b.Input);
        Console.WriteLine($"  G1: {w.Elapsed.TotalMilliseconds / boards.Length:F3} ms");
        var fresh = new PlannerEvaluator(root.Input);
        w.Restart();
        foreach (var u in enemies) fresh.Reach(u, u.Anchor.Value);
        Console.WriteLine($"Reach (cold) per unit: {w.Elapsed.TotalMilliseconds / enemies.Length:F3} ms");
        w.Restart();
        int q = 0;
        foreach (var (u, p) in paths) { evaluator.QuickMoveScore(root.Input, u, p.Endpoint); q++; }
        Console.WriteLine($"QuickMoveScore: {w.Elapsed.TotalMilliseconds / q:F3} ms");
        return 0;
    }

    /// <summary>지금 AI와 계획 AI로 적 턴 전체를 돌려 행동마다 계산 시간과 세션 단계 수를 잰다(대기 시간 추정용).</summary>
    static int Turns(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        Console.WriteLine("fixture model | units actions | total ms  max-action ms  first-action ms | total steps  first-action steps");
        foreach (var id in ids)
            foreach (var model in new[] { EnemyDecisionModel.Utility, EnemyDecisionModel.TurnPlanner })
            {
                var input = EnemyAiBenchmarkFixtures.Build(id, 1);
                var main = input.Characters.Single(c => c.OwnershipRole == ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster.CharacterOwnershipRole.Main);
                input = input.WithWorld(input.State, input.Characters, input.Main.With(currentHealth: main.Health.CurrentHealth,
                    persistentMaxHealth: main.Health.MaxHealth, persistentAttack: main.Stats.AttackPower), input.SoulCounts, input.Souls, input.EnvironmentBindings);
                int units = input.Characters.Count(c => c.Owner == ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy && PlannerEvaluator.OnField(c));
                var settings = new EnemyDecisionSettings(decisionModel: model);
                var cache = new EnemyDecisionSideCache();
                var board = input;
                var times = new List<double>(); var steps = new List<int>();
                for (int guard = 0; guard < 80; guard++)
                {
                    var diag = new EnemyDecisionDiagnostics();
                    var watch = Stopwatch.StartNew();
                    int count = 0;
                    using var session = new EnemyDecisionSession(board, rules, settings, diag, cache);
                    CombatCommandTransition transition;
                    while (true)
                    {
                        while (!session.IsReady) { session.Step(); count++; if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
                        transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
                        if (transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                        session.RejectSelected();
                    }
                    times.Add(watch.Elapsed.TotalMilliseconds); steps.Add(count);
                    if (session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase || !transition.Accepted || transition.Outcome.IsStageEnded) break;
                    board = CombatCommandComposition.Project(transition);
                }
                Console.WriteLine($"{id,-4} {model,-11} | {units,3} {times.Count - 1,4} | {times.Sum(),9:F1} {times.Max(),10:F1} {times[0],10:F1} | {steps.Sum(),8} {steps[0],8}");
            }
        return 0;
    }

    /// <summary>
    /// 결정 목록을 파일에 남긴다(별도 스레드·병렬 설계 §7). 판·씨앗마다 (1) 계획 하나(<see cref="EnemyTurnPlanner.Plan"/>)의 수치와 행동,
    /// (2) 게임처럼 행동마다 새 세션으로 돈 적 턴 전체의 행동. 시간은 넣지 않는다(두 실행의 파일을 그대로 비교하려고).
    /// lookahead는 (1)의 깊은 V 종류다. 게임 길(2)은 조정 에셋의 값을 쓰는데 여기서는 기본값(<see cref="EnemyTurnPlannerStyle.Default"/>)이므로, 그것과 다르면 (2)를 적지 않는다.
    /// </summary>
    static int Dump(string path, string[] ids, int[] seeds, bool lookahead)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var planner = new EnemyDecisionSettings(decisionModel: EnemyDecisionModel.TurnPlanner);
        var lines = new List<string>();
        foreach (var id in ids)
            foreach (var seed in seeds)
            {
                var input = Consistent(id, seed);
                EnemyTurnPlan plan = null;
                foreach (var _ in EnemyTurnPlanner.Plan(input, rules, new EnemyDecisionDiagnostics(), value => plan = value,
                    EnemyTurnPlannerStyle.Default.WithLookahead(lookahead))) { }
                var s = plan.Stats;
                lines.Add($"plan {id} {seed} sims={s.Simulations} reply={s.ReplySimulations} evals={s.Evaluations} beam={s.BeamSteps} " +
                    $"fail={s.Failures} reranked={s.Reranked} flipped={s.Flipped}" + (lookahead ? $" lookaheadReplies={s.LookaheadReplies}" : ""));
                lines.AddRange(plan.Decisions.Select(d => "  " + Text(d)));
                if (lookahead != EnemyTurnPlannerStyle.Default.Lookahead)
                {
                    Console.WriteLine($"{id} {seed} done (plan only)");
                    continue;
                }

                var cache = new EnemyDecisionSideCache();
                var board = input;
                int rejects = 0, fallbacks = 0, hits = 0;
                var done = new List<string>();
                for (int guard = 0; guard < 64; guard++)
                {
                    var diagnostics = new EnemyDecisionDiagnostics();
                    using var session = new EnemyDecisionSession(board, rules, planner, diagnostics, cache);
                    CombatCommandTransition transition;
                    while (true)
                    {
                        while (!session.IsReady) { session.Step(); if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
                        transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
                        if (transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                        rejects++;
                        session.RejectSelected();
                    }
                    fallbacks += diagnostics.CapHits;
                    hits += diagnostics.CacheHits;
                    done.Add(Text(session.Decision));
                    if (!transition.Accepted) { done.Add("REJECTED-END"); break; }
                    if (session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase || transition.Outcome.IsStageEnded) break;
                    board = CombatCommandComposition.Project(transition);
                }
                lines.Add($"turn {id} {seed} rejects={rejects} fallbacks={fallbacks} cacheHits={hits}");
                lines.AddRange(done.Select(d => "  " + d));
                Console.WriteLine($"{id} {seed} done");
            }
        System.IO.File.WriteAllLines(path, lines);
        Console.WriteLine($"wrote {lines.Count} lines -> {path}");
        return 0;
    }

    /// <summary>
    /// 예상 피해 기억 확인(기억 설계 DM4). 기억한 답이 있어도 늘 다시 계산해 비교한다(다시 계산한 값을 쓰므로 결정은 기억 없을 때와 같다).
    /// 판·씨앗·깊은 V 종류(l0·l1)마다 물은 수·적중·막힘·어긋남을 적는다. 어긋남이 하나라도 있으면 실패(0이 아닌 종료 값)다.
    /// </summary>
    static int MemoCheck(string[] ids, int[] seeds)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        PlannerDamageMemo.Check = true;
        long mismatches = 0, calls = 0, hits = 0, blocked = 0;
        Console.WriteLine("fixture seed look | calls  hits  hit%  blocked mismatches | plan ms");
        foreach (var lookahead in new[] { false, true })
            foreach (var id in ids)
                foreach (var seed in seeds)
                {
                    var input = Consistent(id, seed);
                    EnemyTurnPlan plan = null;
                    var watch = Stopwatch.StartNew();
                    foreach (var _ in EnemyTurnPlanner.Plan(input, rules, new EnemyDecisionDiagnostics(), value => plan = value,
                        EnemyTurnPlannerStyle.Default.WithLookahead(lookahead))) { }
                    var s = plan.Stats;
                    calls += s.DamageCalls; hits += s.DamageHits; blocked += s.DamageBlocked; mismatches += s.DamageMismatches;
                    double rate = s.DamageCalls == 0 ? 0 : 100.0 * s.DamageHits / s.DamageCalls;
                    Console.WriteLine($"{id,-4} {seed,4} {(lookahead ? "l1" : "l0"),4} | {s.DamageCalls,8} {s.DamageHits,8} {rate,5:F1} " +
                        $"{s.DamageBlocked,7} {s.DamageMismatches,10} | {watch.Elapsed.TotalMilliseconds,8:F0}");
                    if (s.DamageMismatches > 0) Console.WriteLine("   last mismatch: " + s.LastDamageMismatch);
                }
        PlannerDamageMemo.Check = false;
        Console.WriteLine($"total calls={calls} hits={hits} ({(calls == 0 ? 0 : 100.0 * hits / calls):F1}%) blocked={blocked} mismatches={mismatches}");
        return mismatches == 0 ? 0 : 1;
    }

    /// <summary>
    /// 계획 도중 세션을 버리면 일 스레드가 멈추나(별도 스레드·병렬 설계 BP2). 계산을 시작해 0.3초 뒤 버리고,
    /// 그 뒤 2초 동안 이 프로세스가 쓴 CPU 시간을 잰다(계산이 계속 돌면 약 2초, 멈췄으면 거의 0).
    /// </summary>
    static int Cancel(string id)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var planner = new EnemyDecisionSettings(decisionModel: EnemyDecisionModel.TurnPlanner);
        var session = new EnemyDecisionSession(Consistent(id, 1), rules, planner, new EnemyDecisionDiagnostics(), new EnemyDecisionSideCache());
        session.Step();
        Console.WriteLine($"after first step: ready={session.IsReady} waiting={session.IsWaiting}");
        System.Threading.Thread.Sleep(300);
        var process = Process.GetCurrentProcess();
        process.Refresh();
        var busy = process.TotalProcessorTime;
        System.Threading.Thread.Sleep(1000);
        process.Refresh();
        Console.WriteLine($"cpu while running (1 s): {(process.TotalProcessorTime - busy).TotalMilliseconds:F0} ms");
        session.Dispose();
        process.Refresh();
        var before = process.TotalProcessorTime;
        Console.WriteLine($"after dispose: waiting={session.IsWaiting}");
        var slices = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            System.Threading.Thread.Sleep(100);
            process.Refresh();
            slices.Add($"{(process.TotalProcessorTime - before).TotalMilliseconds:F0}");
            before = process.TotalProcessorTime;
        }
        Console.WriteLine("cpu ms per 100 ms after dispose: " + string.Join(" ", slices));
        return 0;
    }

    /// <summary>
    /// 계획 AI가 고른 공격 중 아무것도 다치지 않은 공격(헛공격)을 찾고, 그 공격 전후 판의 빠른 V 항목을 비교한다.
    /// 판의 항목: 적 자산, 플레이어 자산, 위험, 기회, 걸음 벌점, G1. 공격자의 방향·행동 단계도 적는다.
    /// </summary>
    static int Air(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var planner = new EnemyDecisionSettings(decisionModel: EnemyDecisionModel.TurnPlanner);
        var Enemy = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy;
        var Player = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Player;
        int attacks = 0, air = 0, splashOnly = 0;
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            var evaluator = new PlannerEvaluator(PlannerBoard.Fair(input));
            var cache = new EnemyDecisionSideCache();
            var board = input;
            for (int guard = 0; guard < 64; guard++)
            {
                using var session = new EnemyDecisionSession(board, rules, planner, new EnemyDecisionDiagnostics(), cache);
                while (!session.IsReady) { session.Step(); if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
                var decision = session.Decision;
                var transition = CombatCommandCalculator.AdvancePrepared(board, decision, rules);
                if (!transition.Accepted || decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                var after = CombatCommandComposition.Project(transition);
                if (decision.Kind == EnemyDecisionKind.Attack)
                {
                    attacks++;
                    bool hurt = board.Characters.Any(c => after.Characters.FirstOrDefault(a => a.EntityId == c.EntityId)?.Health.CurrentHealth != c.Health.CurrentHealth)
                        || board.State.Structures.Any(s => after.State.Structures.FirstOrDefault(a => a.EntityId == s.EntityId)?.Health.CurrentHealth != s.Health.CurrentHealth);
                    var aimCell = decision.Aim.Cell;
                    bool emptyAim = aimCell.HasValue &&
                        !board.Characters.Any(c => PlannerEvaluator.OnField(c) && c.OccupiedCells.Contains(aimCell.Value)) &&
                        !board.State.Structures.Any(s => !s.IsDestroyed && s.OccupiedCells.Contains(aimCell.Value));
                    if (emptyAim && hurt)
                    {
                        splashOnly++;
                        var shooter = board.Characters.Single(c => c.EntityId == decision.ActorId);
                        var hits = board.Characters.Where(c => after.Characters.FirstOrDefault(a => a.EntityId == c.EntityId)?.Health.CurrentHealth != c.Health.CurrentHealth)
                            .Select(c => $"{c.CharacterKey}@{c.Anchor}");
                        Console.WriteLine($"{id} EMPTY-AIM {shooter.CharacterKey} at {shooter.Anchor} aim {aimCell} hits {string.Join(" ", hits)}");
                    }
                    if (!hurt)
                    {
                        air++;
                        var actor = board.Characters.Single(c => c.EntityId == decision.ActorId);
                        var actorAfter = after.Characters.Single(c => c.EntityId == decision.ActorId);
                        string Terms(CombatCommandInput b)
                        {
                            var (gain, penalty) = evaluator.Opportunity(b, Enemy);
                            return $"assetsE={evaluator.Assets(b, Enemy):F0} assetsP={evaluator.Assets(b, Player):F0} risk={evaluator.Risk(b, Enemy):F0} " +
                                $"gain={gain:F0} penalty={penalty:F0} g1={evaluator.GoalTerm(b):F0} V={evaluator.Value(new PlannerState(b, transition.Outcome.Outcome)):F0}";
                        }
                        Console.WriteLine($"{id} AIR {actor.CharacterKey} #{actor.EntityId.Value} at {actor.Anchor} aim {Text(decision)} " +
                            $"rot {actor.Rotation}->{actorAfter.Rotation} use {actor.ActionUse}->{actorAfter.ActionUse}");
                        Console.WriteLine("    before: " + Terms(board));
                        Console.WriteLine("    after : " + Terms(after));
                        Console.WriteLine("    events: " + string.Join(", ", transition.Events.Select(e => e.GetType().Name).GroupBy(n => n).Select(g => g.Key + "x" + g.Count())));
                    }
                }
                if (transition.Outcome.IsStageEnded) break;
                board = after;
            }
        }
        Console.WriteLine($"attacks={attacks} air={air} emptyAimButHit={splashOnly}");
        return 0;
    }

    /// <summary>
    /// 깊은 V 두 종류(옛 = l0, 한 턴 더 보기 = l1)를 같은 실행에서 비교한다(한 턴 더 보기 설계 §10 LA-c).
    /// 판마다 데우기 한 번 뒤 l0·l1·l0·l1 차례로 계획하고, 종류마다 짧은 쪽 시간과 할당(이 스레드), 2단 평가의 엔진 수,
    /// 둬 본 플레이어 응수 수, 다시 매김이 빠른 V 1등을 뒤집었나, 두 계획의 행동이 같은지를 적는다.
    /// </summary>
    static int Lookahead(string[] ids, int[] seeds)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        Console.WriteLine("fixture seed | l0 ms   MB   reply flip | l1 ms   MB   reply replies flip | same plan | l1 decisions");
        double sum0 = 0, sum1 = 0, mb0 = 0, mb1 = 0;
        int same = 0, total = 0;
        foreach (var id in ids)
            foreach (var seed in seeds)
            {
                var input = Consistent(id, seed);
                (EnemyTurnPlan plan, double ms, double mb) Run(bool lookahead)
                {
                    EnemyTurnPlan made = null;
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    var watch = Stopwatch.StartNew();
                    foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => made = value,
                        EnemyTurnPlannerStyle.Default.WithLookahead(lookahead))) { }
                    return (made, watch.Elapsed.TotalMilliseconds, (GC.GetAllocatedBytesForCurrentThread() - before) / 1048576.0);
                }
                Run(false);
                var a0 = Run(false);
                var a1 = Run(true);
                var b0 = Run(false);
                var b1 = Run(true);
                var r0 = a0.ms <= b0.ms ? a0 : b0;
                var r1 = a1.ms <= b1.ms ? a1 : b1;
                bool samePlan = r0.plan.Decisions.Select(Text).SequenceEqual(r1.plan.Decisions.Select(Text));
                total++;
                if (samePlan) same++;
                sum0 += r0.ms; sum1 += r1.ms; mb0 += r0.mb; mb1 += r1.mb;
                var s0 = r0.plan.Stats;
                var s1 = r1.plan.Stats;
                Console.WriteLine($"{id,-4} {seed,3} | {r0.ms,6:F0} {r0.mb,6:F0} {s0.ReplySimulations,6} {(s0.Flipped ? "Y" : "-")} | " +
                    $"{r1.ms,6:F0} {r1.mb,6:F0} {s1.ReplySimulations,6} {s1.LookaheadReplies,6} {(s1.Flipped ? "Y" : "-")} | " +
                    $"{(samePlan ? "same" : "DIFF"),4} | {string.Join(" ", r1.plan.Decisions.Select(Text))}");
            }
        Console.WriteLine($"sum ms l0={sum0:F0} l1={sum1:F0} (l1/l0={sum1 / sum0:F2}), MB l0={mb0:F0} l1={mb1:F0} (l1/l0={mb1 / mb0:F2}), same plan {same}/{total}");
        return 0;
    }

    /// <summary>
    /// 성향 값 연결 확인(Core 이식 설계 §11). 기본값이 아닌 값(겁 2, 기회 0, 메인 배수 1, G1 0, 빔 2)으로 (가) 계획을 직접 부르고,
    /// (나) 그 값을 결정 설정에 실어 게임 길(세션)로 첫 결정을 받아, 둘의 첫 행동이 같은지와 기본값 계획과 수치가 다른지를 본다.
    /// </summary>
    static int Style(string id)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var input = Consistent(id, 1);
        var custom = new EnemyTurnPlannerStyle(fear: 2.0, opportunity: 0.0, mainWeight: 1.0, goalStepPercent: 0.0, beam: 2);
        EnemyTurnPlan basePlan = null, direct = null;
        foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => basePlan = value)) { }
        foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => direct = value, custom)) { }
        var settings = new EnemyDecisionSettings(decisionModel: EnemyDecisionModel.TurnPlanner, plannerStyle: custom);
        EnemyDecision viaSession;
        using (var session = new EnemyDecisionSession(input, rules, settings, new EnemyDecisionDiagnostics(), new EnemyDecisionSideCache()))
        {
            while (!session.IsReady) { session.Step(); if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
            viaSession = session.Decision;
        }
        Console.WriteLine($"default plan: sims={basePlan.Stats.Simulations} evals={basePlan.Stats.Evaluations} beam={basePlan.Stats.BeamSteps} first={Text(basePlan.Decisions[0])}");
        Console.WriteLine($"custom  plan: sims={direct.Stats.Simulations} evals={direct.Stats.Evaluations} beam={direct.Stats.BeamSteps} first={Text(direct.Decisions[0])}");
        Console.WriteLine($"session first (custom settings): {Text(viaSession)}");
        Console.WriteLine($"custom differs from default: {direct.Stats.Simulations != basePlan.Stats.Simulations || direct.Stats.Evaluations != basePlan.Stats.Evaluations}");
        Console.WriteLine($"session = direct custom: {Text(viaSession) == Text(direct.Decisions[0])}");
        return 0;
    }

    /// <summary>
    /// 판 값 고치기·행동 규칙 확인(포트 설계 LLMTest/docs/2026-11-19-research-planner-value-fix-port-design.md §4 확인 2·3).
    /// 값 넷: off(끔), i(행동 규칙 0.25만), vb(걸음 벌점 대상 고정 + 기회 모으기), ivb(셋 다 = 기본 프리셋에 넣을 값).
    /// (1) 벤치마크 판·씨앗마다 값마다 계획을 세우고 적 턴 전체를 게임처럼 진행해, 끈 값과 같은지·행동 수·
    ///     이동도 공격도 안 한 적 유닛 수(제자리)·적 턴 뒤 플레이어 메인 HP·거절·대체·후보 예외·
    ///     턴 시작 계획 하나가 엔진으로 돌린 행동 수와 걸린 시간(ms, 한 번 잰 값)을 적는다.
    ///     거절·대체·후보 예외가 하나라도 있거나, 어떤 값이 모든 판에서 끈 값과 같으면(값이 계획기에 닿지 않음) 실패.
    /// (2) 막판 판(<see cref="EndgameBoard"/>)에서 값마다 HP 1인 플레이어 유닛을 잡는지 적는다.
    ///     끈 값이 잡거나 대상 고정을 켠 값이 못 잡으면 실패.
    /// show면 끈 값과 다른 행동 목록을 모두 적는다(눈으로 볼 때).
    /// </summary>
    static int ValueFix(string[] ids, int[] seeds, bool show)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var styles = new (string name, EnemyTurnPlannerStyle style)[]
        {
            ("off", EnemyTurnPlannerStyle.Default),
            ("i", new EnemyTurnPlannerStyle(mustAct: 0.25)),
            ("vb", new EnemyTurnPlannerStyle(stepAnchor: true, pooledChance: true)),
            ("ivb", new EnemyTurnPlannerStyle(mustAct: 0.25, stepAnchor: true, pooledChance: true)),
        };
        int problems = 0, boards = 0;
        var differ = styles.ToDictionary(s => s.name, _ => 0);
        Console.WriteLine("fixture seed value | actions idle mainHP ended | rejects fallbacks fail | plan: sims ms | vs off");
        foreach (var id in ids)
            foreach (var seed in seeds)
            {
                var input = Consistent(id, seed);
                boards++;
                string[] offDone = null;
                foreach (var (name, style) in styles)
                {
                    var (plan, _) = PlanOnce(input, rules, style);
                    var (done, rejects, fallbacks, board, ended) = PlayTurn(input, rules, style);
                    int idle = ended ? 0 : PlannerEvaluator.Living(board, Owner.Enemy).Count(u => u.ActionUse == UnitActionUse.Available);
                    var main = board.Characters.Single(c => c.OwnershipRole == CharacterOwnershipRole.Main);
                    int mainHp = PlannerEvaluator.OnField(main) ? main.Health.CurrentHealth : 0;
                    var text = done.ToArray();
                    offDone ??= text;
                    bool same = text.SequenceEqual(offDone);
                    if (!same) differ[name]++;
                    if (rejects > 0 || fallbacks > 0 || plan.Stats.Failures > 0 || done.Contains("REJECTED-END")) problems++;
                    Console.WriteLine($"{id,-4} {seed,3} {name,-3} | {done.Count - 1,2} {idle,2} {mainHp,3} {(ended ? "ended" : "-")} | {rejects} {fallbacks} {plan.Stats.Failures} | {plan.Stats.Simulations + plan.Stats.ReplySimulations,6} {plan.Stats.ElapsedMilliseconds,7:F0} | {(name == "off" ? "" : same ? "same" : "DIFF")}");
                    if (show && !same) Console.WriteLine("         " + string.Join("  ", text));
                    if (show && name == "off") Console.WriteLine("         " + string.Join("  ", text));
                }
            }
        Console.WriteLine($"boards {boards}; turns that differ from off: " + string.Join(", ", styles.Skip(1).Select(s => $"{s.name} {differ[s.name]}")) +
            $"; problems (rejects/fallbacks/failures) {problems}");
        if (boards >= 11)
            foreach (var (name, _) in styles.Skip(1))
                if (differ[name] == 0) { Console.WriteLine($"{name} changed no turn: it may not reach the planner"); problems++; }

        Console.WriteLine();
        Console.WriteLine("endgame board: player main #1 far away (0,0), player unit #2 HP 1 at (13,13), enemies #11 (13,15) #12 (15,14)");
        var endgame = EndgameBoard();
        var endStyles = styles.Concat(new (string, EnemyTurnPlannerStyle)[]
        {
            ("v", new EnemyTurnPlannerStyle(stepAnchor: true)),
            ("b", new EnemyTurnPlannerStyle(pooledChance: true)),
        });
        foreach (var (name, style) in endStyles)
        {
            var (plan, _) = PlanOnce(endgame, rules, style);
            var (done, rejects, fallbacks, board, _) = PlayTurn(endgame, rules, style);
            var weak = board.Characters.SingleOrDefault(c => c.EntityId.Value == 2);
            bool killed = weak == null || !PlannerEvaluator.OnField(weak);
            Console.WriteLine($"{name,-4} | killed #2: {(killed ? "yes" : "no ")} | rejects {rejects} fallbacks {fallbacks} fail {plan.Stats.Failures} | {string.Join("  ", done)}");
            if (rejects > 0 || fallbacks > 0 || plan.Stats.Failures > 0) problems++;
            if (name == "off" && killed) { Console.WriteLine("  off already kills: this board does not show the fault"); problems++; }
            if (style.StepAnchor && !killed) { Console.WriteLine("  step anchor on still declines the kill"); problems++; }
        }
        return problems;
    }

    /// <summary>
    /// 판 옮기기 시제품 확인(다른 프로세스 확인 단계 C-0a, LLMTest/docs/2026-12-03-planner-out-of-process-check-design.md).
    /// 기준 판마다 (판, 규칙, 성향)을 바이트로 바꾸고 되살려서 적는다: 옮길 수 없는 형식 수(판정 선 K1), 되살린 판의 계획이
    /// 원래 판의 계획과 같은지(K2: 정산 수·판 매김 수·행동 줄·행동 전 판 서명), 되살린 것을 다시 바꾼 바이트가 처음과 같은지(K3),
    /// 바이트 수·객체 수·바꾸는 시간·되살리는 시간(세 번 데운 뒤 아홉 번의 중간값). 끝에 판에 들어 있던 형식별 객체 수를 적는다.
    /// 선을 못 지킨 판 수가 종료 값이다.
    /// </summary>
    static int BoardCodec(string[] ids, int[] seeds)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var style = EnemyTurnPlannerStyle.Default;
        var total = new PlannerBoardCodec.Census();
        int problems = 0, boards = 0;
        long bytesSum = 0;
        Console.WriteLine("fixture seed |    bytes objects strings singletons | write ms  read ms | unsupported | rewrite | plan | plan summary");
        foreach (var id in ids)
            foreach (var seed in seeds)
            {
                boards++;
                var input = Consistent(id, seed);
                var root = new object[] { input, rules, style };
                var census = new PlannerBoardCodec.Census();
                byte[] bytes = PlannerBoardCodec.Write(root, census);
                total.Add(census);
                bytesSum += bytes.Length;
                string head = $"{id,-7} {seed,4} | {bytes.Length,8} {census.Objects,7} {census.Strings,7} {census.Singletons,10} |";
                if (census.Unsupported.Count > 0)
                {
                    problems++;
                    Console.WriteLine($"{head}        -        - | {census.Unsupported.Values.Sum(),11} |       - |    - |");
                    continue;
                }
                var copy = (object[])PlannerBoardCodec.Read(bytes);
                bool rewrite = bytes.AsSpan().SequenceEqual(PlannerBoardCodec.Write(copy));
                double writeMs = MedianMs(() => PlannerBoardCodec.Write(root));
                double readMs = MedianMs(() => PlannerBoardCodec.Read(bytes));
                var left = PlanLines(PlanOnce(input, rules, style).plan);
                var right = PlanLines(PlanOnce((CombatCommandInput)copy[0], (IReadOnlyList<IMovementTileRule>)copy[1],
                    (EnemyTurnPlannerStyle)copy[2]).plan);
                bool same = left.SequenceEqual(right);
                if (!rewrite || !same) problems++;
                Console.WriteLine($"{head} {writeMs,8:F2} {readMs,8:F2} | {0,11} | {(rewrite ? "same" : "DIFF"),7} | {(same ? "same" : "DIFF"),4} | {left[0]}, lines {left.Count}");
                if (same) continue;
                for (int index = 0; index < Math.Max(left.Count, right.Count); index++)
                {
                    string a = index < left.Count ? left[index] : "(없음)", b = index < right.Count ? right[index] : "(없음)";
                    if (a == b) continue;
                    Console.WriteLine($"    first difference at line {index}: original [{a}] copy [{b}]");
                    break;
                }
            }
        Console.WriteLine();
        Console.WriteLine($"boards {boards}, problems {problems}, bytes mean {bytesSum / Math.Max(1, boards)}, objects mean {total.Objects / Math.Max(1, boards)}, " +
            $"object types {total.ByType.Count}, unsupported types {total.Unsupported.Count}");
        Console.WriteLine("unsupported (type: times met):" + (total.Unsupported.Count == 0 ? " none" : ""));
        foreach (var pair in total.Unsupported.OrderByDescending(p => p.Value)) Console.WriteLine($"  {pair.Value,7}  {pair.Key}");
        Console.WriteLine("system structs moved field by field (type: boards first seen in):" + (total.SystemStructs.Count == 0 ? " none" : ""));
        foreach (var pair in total.SystemStructs.OrderByDescending(p => p.Value)) Console.WriteLine($"  {pair.Value,7}  {pair.Key}");
        Console.WriteLine("objects by type (all boards):");
        foreach (var pair in total.ByType.OrderByDescending(p => p.Value)) Console.WriteLine($"  {pair.Value,7}  {pair.Key}");
        return problems;
    }

    /// <summary>계획 하나를 견줄 수 있는 줄들로: 수치 한 줄, 행동 줄들, 행동 전 판 서명들. 게임 쪽 내보내기와 같은 함수를 쓴다.</summary>
    static List<string> PlanLines(EnemyTurnPlan plan) => PlannerBoardDump.PlanLines(plan);

    /// <summary>
    /// 내보낸 판으로 계획 세우기(다른 프로세스 확인 단계 C-0b, LLMTest/docs/2026-12-03-planner-out-of-process-check-design.md).
    /// 폴더의 <c>board_NN.bin</c>(Unity 빌드가 실행 인자 -researchDumpBoards로 적은 판)마다 되살려 계획을 세우고, 같은 이름의
    /// <c>.txt</c>에 적힌 "그 빌드가 세운 계획"과 견준다(판정 선 K4: 행동 줄·행동 전 판 서명. 정산 수·판 매김 수는 따로 적는다).
    /// 시간: 되살리기는 처음 한 번과 데운 뒤의 중간값, 계획은 판마다 한 번 데운 뒤 일꾼 수마다 rounds번의 중간값.
    /// 프로세스의 첫 되살리기·첫 계획(번역이 안 된 상태)은 따로 적는다. 끝에 합과 비(K5), 옮기는 시간(K6)을 적는다.
    /// 계획이 다른 판 수가 종료 값이다.
    /// </summary>
    static int BoardPlan(string folder, int[] workerCounts, int rounds)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var files = System.IO.Directory.GetFiles(folder, "board_*.bin").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        Console.WriteLine($"folder {folder}");
        Console.WriteLine($"boards {files.Length}, runtime {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, " +
            $"server GC {System.Runtime.GCSettings.IsServerGC}, logical cores {Environment.ProcessorCount}, rounds {rounds}");
        Console.WriteLine("board    |   bytes objects | unity: workers   planMs  writeMs first/median rewrite | net readMs first/median | " +
            string.Join(" | ", workerCounts.Select(w => $"net w{w} ms (unity/net)")) + " | transfer ms (share of last) | decisions | counts");
        int problems = 0, countProblems = 0;
        double unityPlanSum = 0, unityWriteSum = 0, readSum = 0, coldPlan = -1, coldRead = -1, worstTransfer = 0, worstShare = 0;
        var planSums = new double[workerCounts.Length];
        foreach (var file in files)
        {
            string label = System.IO.Path.GetFileNameWithoutExtension(file);
            var record = System.IO.File.ReadAllLines(System.IO.Path.ChangeExtension(file, ".txt"));
            string Meta(string key) =>
                record.FirstOrDefault(l => l.StartsWith("# " + key + " ", StringComparison.Ordinal))?.Substring(key.Length + 3) ?? "";
            var expected = record.Where(l => l.Length > 0 && !l.StartsWith("# ", StringComparison.Ordinal)).ToList();
            string[] planMeta = Meta("planMs").Split(' ');
            double unityPlan = double.Parse(planMeta[0], culture);
            string unityWorkers = planMeta.Length > 2 ? planMeta[2] : "?";
            string[] writeMeta = Meta("writeMs").Split(' ');
            double unityWriteFirst = double.Parse(writeMeta[1], culture), unityWrite = double.Parse(writeMeta[3], culture);
            string rewrite = Meta("readMs").Split(' ').Last();
            string objects = Meta("objects").Split(' ')[0];

            byte[] bytes = System.IO.File.ReadAllBytes(file);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var root = (object[])PlannerBoardCodec.Read(bytes);
            double readFirst = watch.Elapsed.TotalMilliseconds;
            if (coldRead < 0) coldRead = readFirst;
            double read = MedianMs(() => PlannerBoardCodec.Read(bytes));
            var input = (CombatCommandInput)root[0];
            var rules = (IReadOnlyList<IMovementTileRule>)root[1];
            var style = (EnemyTurnPlannerStyle)root[2];

            // 판마다 한 번 데운다. 프로세스의 첫 계획은 번역이 안 된 상태라 그 시간을 따로 적는다.
            EnemyTurnPlannerConfig.WorkersOverride = workerCounts[0];
            watch.Restart();
            PlanOnce(input, rules, style);
            if (coldPlan < 0) coldPlan = watch.Elapsed.TotalMilliseconds;

            var cells = new List<string>();
            bool decisionsSame = true, countsSame = true;
            List<string> lastLines = null;
            double lastMedian = 0;
            for (int w = 0; w < workerCounts.Length; w++)
            {
                EnemyTurnPlannerConfig.WorkersOverride = workerCounts[w];
                var times = new double[rounds];
                for (int round = 0; round < rounds; round++)
                {
                    watch.Restart();
                    var plan = PlanOnce(input, rules, style).plan;
                    times[round] = watch.Elapsed.TotalMilliseconds;
                    lastLines = PlannerBoardDump.PlanLines(plan);
                    if (!lastLines.Skip(1).SequenceEqual(expected.Skip(1))) decisionsSame = false;
                    if (expected.Count == 0 || lastLines[0] != expected[0]) countsSame = false;
                }
                Array.Sort(times);
                lastMedian = times[times.Length / 2];
                planSums[w] += lastMedian;
                cells.Add($"{lastMedian,9:F0} ({unityPlan / lastMedian,5:F1}x)");
            }
            unityPlanSum += unityPlan;
            unityWriteSum += unityWrite;
            readSum += read;
            double transfer = unityWrite + read, share = 100.0 * transfer / lastMedian;
            worstTransfer = Math.Max(worstTransfer, transfer);
            worstShare = Math.Max(worstShare, share);
            if (!decisionsSame) problems++;
            if (!countsSame) countProblems++;
            Console.WriteLine($"{label,-8} | {bytes.Length,7} {objects,7} | {unityWorkers,14} {unityPlan,8:F0} {unityWriteFirst,8:F1}/{unityWrite,-6:F1} {rewrite,7} | " +
                $"{readFirst,10:F1}/{read,-6:F2} | {string.Join(" | ", cells)} | {transfer,8:F1} ({share,4:F1}%) | {(decisionsSame ? "same" : "DIFF"),9} | {(countsSame ? "same" : "DIFF")}");
            if (decisionsSame && countsSame) continue;
            for (int index = 0; index < Math.Max(lastLines.Count, expected.Count); index++)
            {
                string a = index < lastLines.Count ? lastLines[index] : "(없음)", b = index < expected.Count ? expected[index] : "(없음)";
                if (a == b) continue;
                Console.WriteLine($"    first difference at line {index}: net [{a}] unity [{b}]");
                break;
            }
        }
        EnemyTurnPlannerConfig.WorkersOverride = 1;
        Console.WriteLine();
        Console.WriteLine($"plans that differ from the build (decisions or signatures): {problems} of {files.Length}; with different counts: {countProblems}");
        Console.WriteLine($"unity plan ms sum {unityPlanSum:F0}; unity write ms sum (median per board) {unityWriteSum:F1}; net read ms sum {readSum:F2}");
        for (int w = 0; w < workerCounts.Length; w++)
            Console.WriteLine($"net w{workerCounts[w]}: plan ms sum {planSums[w]:F0}, plus read {planSums[w] + readSum:F0} => unity/net {unityPlanSum / (planSums[w] + readSum):F2}x");
        Console.WriteLine($"transfer (unity write median + net read median): worst board {worstTransfer:F1} ms, worst share of the last worker count's plan {worstShare:F1}%");
        Console.WriteLine($"first read in this process {coldRead:F1} ms, first plan in this process {coldPlan:F0} ms (not translated yet; workers {workerCounts[0]})");
        return problems;
    }

    /// <summary>
    /// 계획 프로그램과 통로 확인(다른 프로세스 설계 C-1a, 판정 선 L0, LLMTest/docs/2026-12-03-planner-out-of-process-design.md).
    /// 계획 프로그램을 자식 프로세스로 띄워 표준 입출력으로 틀을 주고받는다. 폴더들의 <c>board_NN.bin</c>(Unity 빌드가 내보낸 판)을
    /// passes번씩 보내, 받은 계획이 같은 이름의 <c>.txt</c>(그 빌드가 세운 계획)와 같은지 보고 요청 하나의 왕복 시간을 적는다.
    /// 이어서 틀린 본문(오류 답 뒤에도 살아 있는지), 취소(다음 요청이 바로 도는지), 죽임(통로가 끊긴 것을 알아채는지),
    /// 들어가는 줄 닫기(프로그램이 스스로 끝나는지)를 시험한다. 선을 못 지킨 수가 종료 값이다.
    /// 이 도구에 <c>--workers N</c>을 주면 그 수를 계획 프로그램에 넘긴다(없으면 프로그램이 자기 PC의 논리 코어 수로 정한다).
    /// </summary>
    static int HostCheck(string hostExe, string[] folders, int passes, string hostArguments)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        int problems = 0, nextId = 0;
        var boards = new List<(string label, byte[] bytes, List<string> expected, double unityPlanMs)>();
        foreach (var folder in folders)
            foreach (var file in System.IO.Directory.GetFiles(folder, "board_*.bin").OrderBy(f => f, StringComparer.Ordinal))
            {
                var record = System.IO.File.ReadAllLines(System.IO.Path.ChangeExtension(file, ".txt"));
                string planMeta = record.First(l => l.StartsWith("# planMs ", StringComparison.Ordinal)).Substring(9);
                boards.Add((System.IO.Path.GetFileName(folder.TrimEnd('/', '\\')) + "/" + System.IO.Path.GetFileNameWithoutExtension(file),
                    System.IO.File.ReadAllBytes(file),
                    record.Where(l => l.Length > 0 && !l.StartsWith("# ", StringComparison.Ordinal)).ToList(),
                    double.Parse(planMeta.Split(' ')[0], culture)));
            }

        System.Diagnostics.Process Start(out System.IO.Stream toHost, out System.IO.Stream fromHost, List<string> errors)
        {
            var info = new System.Diagnostics.ProcessStartInfo(hostExe, hostArguments)
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
            };
            var started = System.Diagnostics.Process.Start(info);
            started.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errors) errors.Add(e.Data); };
            started.BeginErrorReadLine();
            toHost = started.StandardInput.BaseStream;
            fromHost = started.StandardOutput.BaseStream;
            return started;
        }

        // 번호가 id인 답을 기다린다. 다른 번호의 답은 세고 버린다. 줄이 닫히면 그 사실을 문구로 돌려준다.
        (string error, EnemyTurnPlan plan, double hostRead, double hostPlan, double hostWrite, int strays) Wait(System.IO.Stream fromHost, int id)
        {
            int strays = 0;
            try
            {
                while (true)
                {
                    if (!PlannerRemoteProtocol.Read(fromHost, out var kind, out int got, out byte[] body)) return ("pipe closed", null, 0, 0, 0, strays);
                    if (got != id || (kind != PlannerRemoteKind.PlanReply && kind != PlannerRemoteKind.Error))
                    {
                        strays++;
                        continue;
                    }
                    if (kind == PlannerRemoteKind.Error) return ("host error: " + PlannerRemoteProtocol.ParseError(body), null, 0, 0, 0, strays);
                    PlannerRemoteProtocol.ParseReply(body, out double readMs, out double planMs, out double writeMs, out byte[] planBytes);
                    return (null, (EnemyTurnPlan)PlannerBoardCodec.Read(planBytes), readMs, planMs, writeMs, strays);
                }
            }
            catch (System.IO.IOException exception)
            {
                return ("pipe closed: " + exception.Message, null, 0, 0, 0, strays);
            }
        }

        bool Same(EnemyTurnPlan plan, List<string> expected, out bool counts)
        {
            var lines = PlannerBoardDump.PlanLines(plan);
            counts = lines[0] == expected[0];
            return lines.Skip(1).SequenceEqual(expected.Skip(1));
        }

        var errors = new List<string>();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var process = Start(out var toHost, out var fromHost, errors);
        if (!PlannerRemoteProtocol.Read(fromHost, out var helloKind, out _, out byte[] helloBody) || helloKind != PlannerRemoteKind.Hello)
        {
            Console.WriteLine("no hello from the host");
            return 1;
        }
        double helloMs = watch.Elapsed.TotalMilliseconds;
        PlannerRemoteProtocol.ParseHello(helloBody, out string fingerprint, out int hostWorkers, out string hostRuntime);
        bool fingerprintSame = fingerprint == PlannerRemoteProtocol.Fingerprint();
        if (!fingerprintSame) problems++;
        Console.WriteLine($"host {hostExe} {hostArguments}");
        Console.WriteLine($"hello after {helloMs:F0} ms: runtime {hostRuntime}, workers {hostWorkers}, fingerprint {fingerprint} ({(fingerprintSame ? "same as this side" : "DIFFERENT from this side: " + PlannerRemoteProtocol.Fingerprint())})");
        Console.WriteLine($"boards {boards.Count}, passes {passes}");
        Console.WriteLine("pass board          |   bytes | unity planMs | round trip ms | host read/plan/write ms | outside the plan ms | unity/round trip | decisions | counts");

        var roundTrips = new double[boards.Count];
        var passSums = new double[passes];
        double unitySum = boards.Sum(b => b.unityPlanMs), worstOutside = 0;
        for (int pass = 0; pass < passes; pass++)
            for (int index = 0; index < boards.Count; index++)
            {
                var board = boards[index];
                int id = ++nextId;
                watch.Restart();
                PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, id, board.bytes);
                var answer = Wait(fromHost, id);
                double ms = watch.Elapsed.TotalMilliseconds;
                roundTrips[index] = ms;
                passSums[pass] += ms;
                if (answer.error != null)
                {
                    problems++;
                    Console.WriteLine($"{pass + 1,4} {board.label,-14} | {board.bytes.Length,7} | {board.unityPlanMs,12:F0} | {ms,13:F0} | {answer.error}");
                    continue;
                }
                bool same = Same(answer.plan, board.expected, out bool counts);
                if (!same) problems++;
                double outside = ms - answer.hostPlan;
                if (pass > 0) worstOutside = Math.Max(worstOutside, outside);
                Console.WriteLine($"{pass + 1,4} {board.label,-14} | {board.bytes.Length,7} | {board.unityPlanMs,12:F0} | {ms,13:F0} | " +
                    $"{answer.hostRead,6:F1}/{answer.hostPlan,6:F0}/{answer.hostWrite,5:F1} | {outside,19:F1} | {board.unityPlanMs / ms,15:F1}x | " +
                    $"{(same ? "same" : "DIFF"),9} | {(counts ? "same" : "DIFF")}");
            }
        for (int pass = 0; pass < passes; pass++)
            Console.WriteLine($"pass {pass + 1}: round trip sum {passSums[pass]:F0} ms; unity plan sum {unitySum:F0} ms => {unitySum / passSums[pass]:F1}x");
        Console.WriteLine($"outside the plan (pipe + reading the board + writing and reading the plan), worst after the first pass: {worstOutside:F1} ms");
        process.Refresh();
        Console.WriteLine($"host memory: peak working set {process.PeakWorkingSet64 / (1024.0 * 1024.0):F0} MB");

        int slow = Array.IndexOf(roundTrips, roundTrips.Max()), fast = Array.IndexOf(roundTrips, roundTrips.Min());

        // 틀린 본문: 오류 답이 오고, 그 뒤의 요청은 정상으로 돈다.
        int badId = ++nextId;
        PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, badId, new byte[16]);
        var bad = Wait(fromHost, badId);
        int afterId = ++nextId;
        PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, afterId, boards[fast].bytes);
        var after = Wait(fromHost, afterId);
        bool errorOk = bad.error != null && bad.error.StartsWith("host error", StringComparison.Ordinal) && after.error == null &&
                       Same(after.plan, boards[fast].expected, out _);
        if (!errorOk) problems++;
        Console.WriteLine($"bad body: {(errorOk ? "ok" : "PROBLEM")} — answer [{bad.error}], next request {(after.error == null ? "planned" : after.error)}");

        // 취소: 가장 오래 걸리는 판을 보내고 150ms 뒤에 취소한 다음, 가장 빠른 판을 보낸다. 취소된 계획의 답 없이 다음 답이 바로 와야 한다.
        int cancelId = ++nextId;
        PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, cancelId, boards[slow].bytes);
        System.Threading.Thread.Sleep(150);
        PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Cancel, cancelId, null);
        int nextRequest = ++nextId;
        watch.Restart();
        PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, nextRequest, boards[fast].bytes);
        var next = Wait(fromHost, nextRequest);
        double nextMs = watch.Elapsed.TotalMilliseconds;
        bool cancelOk = next.error == null && next.strays == 0 && Same(next.plan, boards[fast].expected, out _) && nextMs < roundTrips[slow];
        if (!cancelOk) problems++;
        Console.WriteLine($"cancel: {(cancelOk ? "ok" : "PROBLEM")} — cancelled {boards[slow].label} (takes {roundTrips[slow]:F0} ms) after 150 ms, " +
            $"then {boards[fast].label} answered in {nextMs:F0} ms (alone {roundTrips[fast]:F0} ms), stray answers {next.strays}{(next.error == null ? "" : ", " + next.error)}");

        // 죽임: 계획 도중에 프로그램을 죽이면 통로가 끊긴 것을 바로 알아채야 한다.
        int killId = ++nextId;
        PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, killId, boards[slow].bytes);
        System.Threading.Thread.Sleep(100);
        watch.Restart();
        process.Kill();
        var killed = Wait(fromHost, killId);
        double killMs = watch.Elapsed.TotalMilliseconds;
        bool killOk = killed.error != null && killed.error.StartsWith("pipe closed", StringComparison.Ordinal) && killMs < 2000;
        if (!killOk) problems++;
        process.WaitForExit(2000);
        Console.WriteLine($"kill: {(killOk ? "ok" : "PROBLEM")} — noticed in {killMs:F0} ms [{killed.error}]");

        // 들어가는 줄 닫기: 게임이 끝난 것과 같다. 프로그램이 스스로 끝나야 한다.
        var second = Start(out var toSecond, out var fromSecond, errors);
        bool hello = PlannerRemoteProtocol.Read(fromSecond, out _, out _, out _);
        watch.Restart();
        second.StandardInput.Close();
        bool exited = second.WaitForExit(5000);
        double exitMs = watch.Elapsed.TotalMilliseconds;
        if (!hello || !exited) problems++;
        if (!exited) second.Kill();
        Console.WriteLine($"input closed: {(hello && exited ? "ok" : "PROBLEM")} — host exited {(exited ? "in " + exitMs.ToString("F0", culture) + " ms" : "NOT within 5 s")}");

        Console.WriteLine($"problems {problems}");
        lock (errors)
        {
            Console.WriteLine($"host diagnostics (standard error), {errors.Count} lines, last 6:");
            foreach (var line in errors.Skip(Math.Max(0, errors.Count - 6))) Console.WriteLine("  " + (line.Length > 160 ? line.Substring(0, 160) : line));
        }
        return problems;
    }

    /// <summary>
    /// 데우는 판으로 쓰는 시험용 판의 순서(다른 프로세스 설계 §14 Q-W2 A). 데우기가 도중에 끊겨도 흔한 꼴이 먼저 돌게
    /// 일반 교전·조준 방식·철도와 낙석을 앞에 둔다.
    /// </summary>
    static readonly string[] WarmFixtureIds = { "N8", "A8", "R8", "X8", "T8", "H8", "G16", "W8", "U8", "N5", "N6" };

    /// <summary>
    /// 데우는 판 만들기(다른 프로세스 설계 §14 C-2a, Q-W2 A). 시험용 판(<see cref="EnemyAiBenchmarkFixtures"/>)을 계획 프로그램이 읽는
    /// 판 바이트로 바꿔 폴더에 <c>warm_NN_이름.bin</c>으로 적는다. 폴더에 있던 <c>warm_*.bin</c>은 먼저 지운다(낡은 판이 남지 않게).
    /// 이 도구와 계획 프로그램이 같은 소스·같은 컴파일 조건으로 빌드돼 있어야 프로그램이 이 판을 읽는다.
    /// 이동 규칙은 시험용 규칙(<see cref="EnemyAiBenchmarkFixtures.Rules"/>)이 아니라 게임이 쓰는 셋(<c>CombatSystemFactory</c>의 목록:
    /// 보안관 배지·지뢰·깃발)을 적는다. 시험용 규칙에는 이 도구에만 있는 형식이 있어서 계획 프로그램이 그 판을 읽지 못한다
    /// (2026-12-04 첫 확인에서 그렇게 데우기가 통째로 빠졌다). 판에 이 도구에만 있는 형식이 섞였는지도 본다.
    /// 적은 바이트를 되살려 계획이 같은지도 본다. 계획이 다르거나 시험 전용 형식이 섞인 판 수가 종료 값이다.
    /// </summary>
    static int WarmBoards(string folder, string[] ids, int seed)
    {
        IReadOnlyList<IMovementTileRule> rules = new IMovementTileRule[]
            { new SheriffBadgeMovementTileRule(), new MineMovementTileRule(), new FlagMovementTileRule() };
        var style = EnemyTurnPlannerStyle.Default;
        System.IO.Directory.CreateDirectory(folder);
        foreach (var old in System.IO.Directory.GetFiles(folder, "warm_*.bin")) System.IO.File.Delete(old);
        Console.WriteLine($"folder {folder}");
        Console.WriteLine($"fixtures {string.Join(",", ids)}, seed {seed}, fingerprint {PlannerRemoteProtocol.Fingerprint()}");
        Console.WriteLine("file               |   bytes | reads back | plan summary");
        int problems = 0;
        for (int index = 0; index < ids.Length; index++)
        {
            var input = Consistent(ids[index], seed);
            var census = new PlannerBoardCodec.Census();
            byte[] bytes = PlannerBoardCodec.Write(new object[] { input, rules, style }, census);
            string name = $"warm_{index + 1:00}_{ids[index]}.bin";
            var foreign = census.ByType.Keys.Where(k => k.Contains("Tests", StringComparison.Ordinal)).Concat(census.Unsupported.Keys).ToList();
            if (foreign.Count > 0)
            {
                problems++;
                Console.WriteLine($"{name,-18} | {bytes.Length,7} | NOT WRITTEN: types the planner host does not have or cannot read: {string.Join(", ", foreign)}");
                continue;
            }
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name), bytes);
            var copy = (object[])PlannerBoardCodec.Read(bytes);
            var left = PlanLines(PlanOnce(input, rules, style).plan);
            var right = PlanLines(PlanOnce((CombatCommandInput)copy[0], (IReadOnlyList<IMovementTileRule>)copy[1],
                (EnemyTurnPlannerStyle)copy[2]).plan);
            bool same = left.SequenceEqual(right);
            if (!same) problems++;
            Console.WriteLine($"{name,-18} | {bytes.Length,7} | {(same ? "same plan" : "DIFF"),10} | {left[0]}");
        }
        Console.WriteLine($"boards {ids.Length}, problems {problems}");
        return problems;
    }

    /// <summary>계획 프로그램이 보낸 "데움" 틀의 내용(받았으면 Seen).</summary>
    sealed class WarmNote
    {
        public bool Seen, Interrupted;
        public int Planned, Total;
        public double Milliseconds;
        public string Problem = "";

        public override string ToString() => !Seen
            ? "no warmed frame"
            : $"{Planned}/{Total} in {Milliseconds:F0} ms" + (Interrupted ? ", interrupted" : "") + (Problem.Length > 0 ? ", problem: " + Problem : "");
    }

    /// <summary>
    /// 데우기 확인(다른 프로세스 설계 §14 C-2a, 판정 선 M1·M2). 폴더들의 첫 판(<c>board_01.bin</c>, Unity 빌드가 내보낸 진짜 첫 적 턴)마다
    /// 계획 프로그램을 세 번 새로 띄운다.
    /// cold: 데우지 않고 바로 계획한다(견줄 값).
    /// warm: <c>--warm 폴더</c>로 띄워 "데움" 틀을 기다리고 restMs를 쉰 뒤 계획한다. 이어서 두 번 더 계획해 작은 값을 "다 데워진 값"으로 본다.
    ///       M1 = 첫 계획이 그 값의 1.2배 안.
    /// interrupt: <c>--warm</c>으로 띄우고 인사 뒤 interruptMs에 진짜 요청을 보낸다.
    ///       M2 = 답이 오고, 데우기가 도중에 그만뒀다고 알려 오고, 요청을 보낸 때부터 답까지(왕복)가 cold의 왕복보다 길지 않다.
    /// 받은 계획은 모두 같은 이름의 <c>.txt</c>(그 빌드가 세운 계획)와 견준다. 선을 못 지킨 수가 종료 값이다.
    /// 이 도구에 <c>--workers N</c>을 주면 그 수를 계획 프로그램에 넘긴다.
    /// </summary>
    static int WarmCheck(string hostExe, string warmFolder, string[] folders, int restMs, int interruptMs, string hostArguments)
    {
        const double RatioLine = 1.2;
        const int WarmTimeoutMs = 120000;
        int problems = 0;
        string warmArguments = (hostArguments + " --warm \"" + warmFolder.TrimEnd('\\', '/') + "\"").Trim();
        int warmFiles = System.IO.Directory.Exists(warmFolder) ? System.IO.Directory.GetFiles(warmFolder, "*.bin").Length : 0;

        System.Diagnostics.Process Start(bool warm, out System.IO.Stream toHost, out System.IO.Stream fromHost)
        {
            var info = new System.Diagnostics.ProcessStartInfo(hostExe, warm ? warmArguments : hostArguments)
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
            };
            var started = System.Diagnostics.Process.Start(info);
            started.ErrorDataReceived += (_, e) => { };
            started.BeginErrorReadLine();
            toHost = started.StandardInput.BaseStream;
            fromHost = started.StandardOutput.BaseStream;
            return started;
        }

        void Note(byte[] body, WarmNote note)
        {
            PlannerRemoteProtocol.ParseWarmed(body, out note.Planned, out note.Total, out note.Interrupted, out note.Milliseconds, out note.Problem);
            note.Seen = true;
        }

        // 인사를 읽는다. 지문이 이 도구와 다르면 문제로 센다(판 바이트를 서로 읽지 못할 수 있다).
        string Hello(System.IO.Stream fromHost)
        {
            if (!PlannerRemoteProtocol.Read(fromHost, out var kind, out _, out byte[] body) || kind != PlannerRemoteKind.Hello) return null;
            PlannerRemoteProtocol.ParseHello(body, out string fingerprint, out int workers, out string runtime);
            return $"runtime {runtime}, workers {workers}, fingerprint {fingerprint} " +
                   (fingerprint == PlannerRemoteProtocol.Fingerprint() ? "(same as this side)" : "(DIFFERENT from this side: " + PlannerRemoteProtocol.Fingerprint() + ")");
        }

        // "데움" 틀을 기다린다. 시간을 넘기면 프로그램을 죽여 읽기를 풀고 false다.
        bool WaitWarmed(System.Diagnostics.Process process, System.IO.Stream fromHost, WarmNote note)
        {
            var reading = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    while (PlannerRemoteProtocol.Read(fromHost, out var kind, out _, out byte[] body))
                    {
                        if (kind != PlannerRemoteKind.Warmed) continue;
                        Note(body, note);
                        return true;
                    }
                }
                catch (System.IO.IOException)
                {
                    // 프로그램이 죽었다.
                }
                return false;
            });
            if (reading.Wait(WarmTimeoutMs)) return reading.Result;
            process.Kill();
            reading.Wait(2000);
            return false;
        }

        // 계획 하나를 맡기고 답을 기다린다. 그 사이에 온 "데움" 틀은 note에 적는다.
        (string error, EnemyTurnPlan plan, double trip, double hostPlan) Plan(System.IO.Stream toHost, System.IO.Stream fromHost, int id,
            byte[] board, WarmNote note)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                PlannerRemoteProtocol.Write(toHost, PlannerRemoteKind.Plan, id, board);
                while (true)
                {
                    if (!PlannerRemoteProtocol.Read(fromHost, out var kind, out int got, out byte[] body))
                        return ("pipe closed", null, watch.Elapsed.TotalMilliseconds, 0);
                    if (kind == PlannerRemoteKind.Warmed)
                    {
                        if (note != null) Note(body, note);
                        continue;
                    }
                    if (got != id) continue;
                    if (kind == PlannerRemoteKind.Error)
                        return ("host error: " + PlannerRemoteProtocol.ParseError(body), null, watch.Elapsed.TotalMilliseconds, 0);
                    if (kind != PlannerRemoteKind.PlanReply) continue;
                    PlannerRemoteProtocol.ParseReply(body, out _, out double planMs, out _, out byte[] planBytes);
                    double trip = watch.Elapsed.TotalMilliseconds;
                    return (null, (EnemyTurnPlan)PlannerBoardCodec.Read(planBytes), trip, planMs);
                }
            }
            catch (System.IO.IOException exception)
            {
                return ("pipe closed: " + exception.Message, null, watch.Elapsed.TotalMilliseconds, 0);
            }
        }

        void Stop(System.Diagnostics.Process process)
        {
            try
            {
                process.StandardInput.Close();
                if (!process.WaitForExit(5000)) process.Kill();
            }
            catch (Exception)
            {
                // 이미 끝났다.
            }
        }

        Console.WriteLine($"host {hostExe} {hostArguments}");
        Console.WriteLine($"warm folder {warmFolder} ({warmFiles} files), rest {restMs} ms, interrupt at {interruptMs} ms after hello, ratio line {RatioLine:F2}");
        Console.WriteLine("target         | cold trip / plan ms | warm-up            | warmed: first / steady ms, ratio | M1   | " +
                          "interrupt trip / plan ms | warm-up when interrupted      | M2   | decisions");
        bool helloShown = false;
        double coldSum = 0, warmedSum = 0, steadySum = 0;
        foreach (var folder in folders)
        {
            string file = System.IO.Path.Combine(folder, "board_01.bin");
            string label = System.IO.Path.GetFileName(folder.TrimEnd('/', '\\')) + "/board_01";
            byte[] board = System.IO.File.ReadAllBytes(file);
            var expected = System.IO.File.ReadAllLines(System.IO.Path.ChangeExtension(file, ".txt"))
                .Where(l => l.Length > 0 && !l.StartsWith("# ", StringComparison.Ordinal)).ToList();
            bool decisionsSame = true;
            var errors = new List<string>();

            void Check((string error, EnemyTurnPlan plan, double trip, double hostPlan) answer, string what)
            {
                if (answer.error != null)
                {
                    errors.Add(what + ": " + answer.error);
                    return;
                }
                if (!PlannerBoardDump.PlanLines(answer.plan).Skip(1).SequenceEqual(expected.Skip(1))) decisionsSame = false;
            }

            // cold
            var process = Start(false, out var toHost, out var fromHost);
            string hello = Hello(fromHost);
            if (hello == null) errors.Add("cold: no hello");
            if (!helloShown && hello != null)
            {
                Console.WriteLine("hello: " + hello);
                if (hello.Contains("DIFFERENT")) problems++;
                helloShown = true;
            }
            var cold = Plan(toHost, fromHost, 1, board, null);
            Check(cold, "cold");
            Stop(process);

            // warm
            var warmNote = new WarmNote();
            process = Start(true, out toHost, out fromHost);
            if (Hello(fromHost) == null) errors.Add("warm: no hello");
            bool warmedSeen = WaitWarmed(process, fromHost, warmNote);
            if (!warmedSeen) errors.Add("warm: no warmed frame within " + WarmTimeoutMs + " ms");
            (string error, EnemyTurnPlan plan, double trip, double hostPlan) first = ("not run", null, 0, 0);
            double steady = 0;
            if (warmedSeen)
            {
                System.Threading.Thread.Sleep(restMs);
                first = Plan(toHost, fromHost, 1, board, null);
                Check(first, "warmed first");
                var second = Plan(toHost, fromHost, 2, board, null);
                Check(second, "warmed second");
                var third = Plan(toHost, fromHost, 3, board, null);
                Check(third, "warmed third");
                steady = Math.Min(second.hostPlan, third.hostPlan);
            }
            Stop(process);
            double ratio = steady > 0 ? first.hostPlan / steady : 0;
            bool m1 = warmedSeen && first.error == null && steady > 0 && warmNote.Planned == warmNote.Total && warmNote.Total > 0 &&
                      !warmNote.Interrupted && ratio <= RatioLine;

            // interrupt
            var interruptNote = new WarmNote();
            process = Start(true, out toHost, out fromHost);
            if (Hello(fromHost) == null) errors.Add("interrupt: no hello");
            System.Threading.Thread.Sleep(interruptMs);
            var interrupted = Plan(toHost, fromHost, 1, board, interruptNote);
            Check(interrupted, "interrupt");
            Stop(process);
            bool m2 = interrupted.error == null && interruptNote.Seen && interruptNote.Interrupted && interrupted.trip <= cold.trip;

            if (!m1) problems++;
            if (!m2) problems++;
            if (!decisionsSame) problems++;
            problems += errors.Count;
            coldSum += cold.hostPlan;
            warmedSum += first.hostPlan;
            steadySum += steady;
            Console.WriteLine($"{label,-14} | {cold.trip,9:F0} / {cold.hostPlan,-7:F0} | {warmNote,-18} | {first.hostPlan,11:F0} / {steady,-6:F0} {ratio,9:F2} | " +
                              $"{(m1 ? "ok" : "FAIL"),-4} | {interrupted.trip,12:F0} / {interrupted.hostPlan,-9:F0} | {interruptNote,-29} | {(m2 ? "ok" : "FAIL"),-4} | " +
                              (decisionsSame ? "same" : "DIFF"));
            foreach (var error in errors) Console.WriteLine("    " + error);
        }
        Console.WriteLine($"plan ms sums over the targets: cold {coldSum:F0}, first plan after warm-up {warmedSum:F0} " +
                          $"({(coldSum > 0 ? 100.0 * warmedSum / coldSum : 0):F0}% of cold), steady {steadySum:F0}");
        Console.WriteLine($"problems {problems}");
        return problems;
    }

    /// <summary>
    /// 게임 쪽 연결 코드 확인(다른 프로세스 설계 C-1b, LLMTest/docs/2026-12-03-planner-out-of-process-design.md). 게임이 쓰는 것과 같은
    /// <c>PlannerRemote.TryPlan</c>을 이 도구 안에서 부른다. 이 도구의 실행 인자 <c>-researchPlannerHost 경로</c>로 켠다
    /// (<c>-researchPlannerHostLog</c>·<c>-researchPlannerHostTimeout</c>도 같이 쓸 수 있다).
    /// 폴더들의 <c>board_NN.bin</c>마다 계획을 맡기고, null이 오면 게임처럼 그 자리에서 계산한 뒤, <c>.txt</c>의 계획과 견준다.
    /// drill: normal은 그대로, kill은 셋째 판을 기다리는 도중에 계획 프로그램을 죽인다, cancel은 첫 판을 150ms 뒤에 취소한 다음 다시 맡긴다.
    /// prestart는 게임이 시작할 때처럼 <c>PlannerRemote.Prestart</c>를 먼저 부르고 프로그램이 데우기를 마쳤다고 알려 올 때까지 기다린 뒤
    /// 판을 맡긴다(설계 §14 C-2b. 데우는 판을 모두 계획했어야 한다). prestartearly는 미리 띄우기를 부르자마자 첫 판을 맡긴다
    /// (띄우는 도중·데우는 도중에 요청이 온 경우. 데우기가 도중에 그만뒀다고 알려 와야 한다).
    /// 끝에 연결 코드의 상태 줄을 적는다. 계획이 다른 판 수(와 미리 띄우기 시험에서 어긋난 수)가 종료 값이다.
    /// </summary>
    static int RemoteCheck(string[] folders, string drill)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        int problems = 0, number = 0, inside = 0;
        Console.WriteLine($"drill {drill}, status at start: {PlannerRemote.Status}, fingerprint of this side {PlannerRemoteProtocol.Fingerprint()}");
        var watch = new System.Diagnostics.Stopwatch();
        if (drill == "prestart" || drill == "prestartearly")
        {
            watch.Restart();
            PlannerRemote.Prestart();
            // 실행 인자 -researchPlannerPrestart off 를 함께 주면 미리 띄우기가 아무 일도 하지 않아야 한다(끄는 길의 확인).
            string[] all = Environment.GetCommandLineArgs();
            int offAt = Array.FindIndex(all, a => string.Equals(a, "-researchPlannerPrestart", StringComparison.OrdinalIgnoreCase));
            bool off = offAt >= 0 && offAt + 1 < all.Length && string.Equals(all[offAt + 1], "off", StringComparison.OrdinalIgnoreCase);
            if (off)
            {
                System.Threading.Thread.Sleep(2000);
                bool idle = PlannerRemote.Status == "on (not started)";
                if (!idle) problems++;
                Console.WriteLine($"prestart off: {(idle ? "ok" : "PROBLEM")} — status 2 s after the call [{PlannerRemote.Status}]");
            }
            else if (drill == "prestart")
            {
                while (!PlannerRemote.Status.Contains("warmed") && !PlannerRemote.Status.StartsWith("disabled", StringComparison.Ordinal) &&
                       watch.Elapsed.TotalSeconds < 120)
                    System.Threading.Thread.Sleep(50);
                var warmed = System.Text.RegularExpressions.Regex.Match(PlannerRemote.Status, @"warmed (\d+)/(\d+)( interrupted)?");
                bool whole = warmed.Success && warmed.Groups[1].Value == warmed.Groups[2].Value && warmed.Groups[1].Value != "0" && !warmed.Groups[3].Success;
                if (!whole) problems++;
                Console.WriteLine($"prestart: {(whole ? "ok" : "PROBLEM")} — {watch.Elapsed.TotalMilliseconds:F0} ms until status [{PlannerRemote.Status}]");
            }
            else
                Console.WriteLine($"prestart asked, first board follows at once; status [{PlannerRemote.Status}]");
        }
        Console.WriteLine("board          | where   |      ms | decisions | counts | status after");
        foreach (var folder in folders)
            foreach (var file in System.IO.Directory.GetFiles(folder, "board_*.bin").OrderBy(f => f, StringComparer.Ordinal))
            {
                number++;
                string label = System.IO.Path.GetFileName(folder.TrimEnd('/', '\\')) + "/" + System.IO.Path.GetFileNameWithoutExtension(file);
                var expected = System.IO.File.ReadAllLines(System.IO.Path.ChangeExtension(file, ".txt"))
                    .Where(l => l.Length > 0 && !l.StartsWith("# ", StringComparison.Ordinal)).ToList();
                var root = (object[])PlannerBoardCodec.Read(System.IO.File.ReadAllBytes(file));
                var input = (CombatCommandInput)root[0];
                var rules = (IReadOnlyList<IMovementTileRule>)root[1];
                var style = (EnemyTurnPlannerStyle)root[2];

                if (drill == "cancel" && number == 1)
                {
                    using var cancel = new System.Threading.CancellationTokenSource(150);
                    watch.Restart();
                    string outcome;
                    try
                    {
                        var early = PlannerRemote.TryPlan(input, rules, style, cancel.Token);
                        outcome = early == null ? "returned null" : "returned a plan (not cancelled)";
                    }
                    catch (OperationCanceledException)
                    {
                        outcome = "cancelled";
                    }
                    Console.WriteLine($"{label,-14} | cancel  | {watch.Elapsed.TotalMilliseconds,7:F0} | {outcome}; status after: {PlannerRemote.Status}");
                    if (outcome != "cancelled") problems++;
                }
                if (drill == "kill" && number == 3)
                    new System.Threading.Thread(() =>
                    {
                        System.Threading.Thread.Sleep(100);
                        foreach (var host in System.Diagnostics.Process.GetProcessesByName("ProjectL.PlannerHost")) host.Kill();
                    }) { IsBackground = true }.Start();

                watch.Restart();
                var plan = PlannerRemote.TryPlan(input, rules, style, default);
                string where = "outside";
                if (plan == null)
                {
                    where = "inside";
                    inside++;
                    plan = PlanOnce(input, rules, style).plan;
                }
                double ms = watch.Elapsed.TotalMilliseconds;
                var lines = PlannerBoardDump.PlanLines(plan);
                bool same = lines.Skip(1).SequenceEqual(expected.Skip(1)), counts = lines[0] == expected[0];
                if (!same) problems++;
                Console.WriteLine($"{label,-14} | {where,-7} | {ms,7:F0} | {(same ? "same" : "DIFF"),9} | {(counts ? "same" : "DIFF"),6} | {PlannerRemote.Status}");
            }
        if (drill == "prestartearly" && !Environment.GetCommandLineArgs().Contains("off"))
        {
            bool interrupted = PlannerRemote.Status.Contains("interrupted");
            if (!interrupted) problems++;
            Console.WriteLine($"prestartearly: {(interrupted ? "ok" : "PROBLEM")} — the warm-up {(interrupted ? "stopped for the first request" : "did not report that it stopped")}");
        }
        Console.WriteLine($"boards {number}, planned outside {PlannerRemote.RemotePlans}, planned inside {inside}, plans that differ {problems}");
        Console.WriteLine($"status at end: {PlannerRemote.Status}");
        return problems;
    }

    /// <summary>
    /// 네이티브 DLL 확인(LLMTest/docs/2026-12-05-planner-il2cpp-deploy-design.md §13 PN5, 판정 선 P2~P6). 게임이 쓰는 것과 같은 연결 코드
    /// (<c>PlannerNative</c>)로, 이 도구의 프로세스 안에 계획 DLL을 올려 부른다. 이 도구의 실행 인자 <c>-researchPlannerNative DLL경로</c>로 켠다
    /// (<c>-researchPlannerNativeWorkers N</c>, <c>-researchPlannerNativeLog 파일</c>도 같이 쓸 수 있다).
    /// 폴더들의 <c>board_NN.bin</c>(Unity 빌드가 내보낸 판)을 passes바퀴 돌며, 판을 바이트로 바꿔 DLL에 넘기고 받은 계획을 되살려
    /// 같은 이름의 <c>.txt</c>(그 빌드가 세운 계획)와 견준다. 이어서 틀린 바이트(오류 값이 오고 다음 계획이 정상인지),
    /// 취소(1초 안에 멈추고 다음 계획이 정상인지), 게임의 입구 <c>PlannerNative.TryPlan</c>으로 한 바퀴를 본다. 선을 못 지킨 수가 종료 값이다.
    /// DLL 안에서 잡지 못한 오류가 나면 이 도구가 Windows 시스템 오류 창과 함께 죽는다(같은 문서 §11).
    /// </summary>
    static int NativeCheck(string[] folders, int passes)
    {
        int problems = 0;
        Console.WriteLine($"status at start: {PlannerNative.Status}, fingerprint of this side {PlannerRemoteProtocol.Fingerprint()}");
        var boards = new List<(string label, byte[] bytes, CombatCommandInput input, IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style,
            List<string> expected, double unityPlanMs)>();
        foreach (var folder in folders)
            foreach (var file in System.IO.Directory.GetFiles(folder, "board_*.bin").OrderBy(f => f, StringComparer.Ordinal))
            {
                var record = System.IO.File.ReadAllLines(System.IO.Path.ChangeExtension(file, ".txt"));
                string planMeta = record.First(l => l.StartsWith("# planMs ", StringComparison.Ordinal)).Substring(9);
                byte[] bytes = System.IO.File.ReadAllBytes(file);
                var root = (object[])PlannerBoardCodec.Read(bytes);
                boards.Add((System.IO.Path.GetFileName(folder.TrimEnd('/', '\\')) + "/" + System.IO.Path.GetFileNameWithoutExtension(file), bytes,
                    (CombatCommandInput)root[0], (IReadOnlyList<IMovementTileRule>)root[1], (EnemyTurnPlannerStyle)root[2],
                    record.Where(l => l.Length > 0 && !l.StartsWith("# ", StringComparison.Ordinal)).ToList(),
                    double.Parse(planMeta.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture)));
            }

        bool Same(EnemyTurnPlan plan, List<string> expected, out bool counts)
        {
            var lines = PlannerBoardDump.PlanLines(plan);
            counts = lines[0] == expected[0];
            return lines.Skip(1).SequenceEqual(expected.Skip(1));
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        bool started = PlannerNative.EnsureStarted();
        Console.WriteLine($"library ready: {(started ? "yes" : "NO")} after {watch.Elapsed.TotalMilliseconds:F0} ms — status [{PlannerNative.Status}]");
        if (!started)
        {
            Console.WriteLine("problems 1");
            return 1;
        }
        Console.WriteLine($"boards {boards.Count}, passes {passes}");
        Console.WriteLine("pass board          |   bytes | unity planMs | round trip ms | lib read/plan/write ms | outside the plan ms | unity/round trip | decisions | counts");

        var roundTrips = new double[boards.Count];
        var firstPlanMs = new double[boards.Count];
        var lastPlanMs = new double[boards.Count];
        var passTrip = new double[passes];
        var passPlan = new double[passes];
        double unitySum = boards.Sum(b => b.unityPlanMs), worstOutside = 0;
        for (int pass = 0; pass < passes; pass++)
            for (int index = 0; index < boards.Count; index++)
            {
                var board = boards[index];
                // 게임의 TryPlan과 같은 걸음: 판을 바이트로 → DLL → 계획 되살리기.
                watch.Restart();
                byte[] encoded = PlannerBoardCodec.Write(new object[] { board.input, board.rules, board.style });
                byte[] planBytes = PlannerNative.PlanBytes(encoded, default, out double[] times, out string problem);
                EnemyTurnPlan plan = planBytes == null ? null : (EnemyTurnPlan)PlannerBoardCodec.Read(planBytes);
                double ms = watch.Elapsed.TotalMilliseconds;
                roundTrips[index] = ms;
                passTrip[pass] += ms;
                if (plan == null)
                {
                    problems++;
                    Console.WriteLine($"{pass + 1,4} {board.label,-14} | {encoded.Length,7} | {board.unityPlanMs,12:F0} | {ms,13:F0} | {problem}");
                    continue;
                }
                passPlan[pass] += times[1];
                if (pass == 0) firstPlanMs[index] = times[1];
                lastPlanMs[index] = times[1];
                bool same = Same(plan, board.expected, out bool counts);
                if (!same) problems++;
                double outside = ms - times[1];
                if (pass > 0) worstOutside = Math.Max(worstOutside, outside);
                Console.WriteLine($"{pass + 1,4} {board.label,-14} | {encoded.Length,7} | {board.unityPlanMs,12:F0} | {ms,13:F0} | " +
                    $"{times[0],6:F1}/{times[1],6:F0}/{times[2],5:F1} | {outside,19:F1} | {board.unityPlanMs / ms,15:F1}x | " +
                    $"{(same ? "same" : "DIFF"),9} | {(counts ? "same" : "DIFF")}");
            }
        for (int pass = 0; pass < passes; pass++)
            Console.WriteLine($"pass {pass + 1}: round trip sum {passTrip[pass]:F0} ms, library plan sum {passPlan[pass]:F0} ms; unity plan sum {unitySum:F0} ms => {unitySum / passTrip[pass]:F1}x");
        Console.WriteLine($"outside the plan (board to bytes + the call + reading the board + writing and reading the plan), worst after the first pass: {worstOutside:F1} ms");
        if (lastPlanMs[0] > 0)
            Console.WriteLine($"first plan of a fresh library: {boards[0].label} {firstPlanMs[0]:F0} ms, the same board in the last pass {lastPlanMs[0]:F0} ms => {firstPlanMs[0] / lastPlanMs[0]:F2}x");

        int slow = Array.IndexOf(roundTrips, roundTrips.Max()), fast = Array.IndexOf(roundTrips, roundTrips.Min());
        byte[] fastBytes = PlannerBoardCodec.Write(new object[] { boards[fast].input, boards[fast].rules, boards[fast].style });
        byte[] slowBytes = PlannerBoardCodec.Write(new object[] { boards[slow].input, boards[slow].rules, boards[slow].style });

        // 틀린 바이트: 오류 값이 오고(죽지 않고), 그 뒤의 계획은 정상으로 돈다.
        byte[] bad = PlannerNative.PlanBytes(new byte[16], default, out _, out string badProblem);
        byte[] afterBytes = PlannerNative.PlanBytes(fastBytes, default, out _, out string afterProblem);
        bool errorOk = bad == null && badProblem != null && badProblem.StartsWith("library error", StringComparison.Ordinal) && afterBytes != null &&
                       Same((EnemyTurnPlan)PlannerBoardCodec.Read(afterBytes), boards[fast].expected, out _);
        if (!errorOk) problems++;
        Console.WriteLine($"bad bytes: {(errorOk ? "ok" : "PROBLEM")} — answer [{badProblem ?? "a plan came back"}], next request {(afterBytes != null ? "planned" : afterProblem)}");

        // 취소: 가장 오래 걸리는 판을 맡기고 150ms 뒤에 취소 신호를 누른다. 1초 안에 취소로 돌아오고, 다음 계획이 정상이어야 한다.
        string outcome;
        double cancelMs;
        using (var cancel = new System.Threading.CancellationTokenSource())
        {
            var task = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    byte[] got = PlannerNative.PlanBytes(slowBytes, cancel.Token, out _, out string why);
                    return got != null ? "returned a plan (not cancelled)" : "returned null: " + why;
                }
                catch (OperationCanceledException)
                {
                    return "cancelled";
                }
            });
            System.Threading.Thread.Sleep(150);
            watch.Restart();
            cancel.Cancel();
            bool finished = task.Wait(10000);
            cancelMs = watch.Elapsed.TotalMilliseconds;
            outcome = finished ? task.Result : "still running after 10 s";
        }
        watch.Restart();
        byte[] nextBytes = PlannerNative.PlanBytes(fastBytes, default, out _, out string nextProblem);
        double nextMs = watch.Elapsed.TotalMilliseconds;
        bool cancelOk = outcome == "cancelled" && cancelMs < 1000 && nextBytes != null &&
                        Same((EnemyTurnPlan)PlannerBoardCodec.Read(nextBytes), boards[fast].expected, out _);
        if (!cancelOk) problems++;
        Console.WriteLine($"cancel: {(cancelOk ? "ok" : "PROBLEM")} — {boards[slow].label} (takes {roundTrips[slow]:F0} ms) cancelled after 150 ms: {outcome} " +
                          $"{cancelMs:F0} ms after the signal; then {boards[fast].label} {(nextBytes != null ? "answered" : nextProblem)} in {nextMs:F0} ms");

        // 게임의 입구(TryPlan)로 한 바퀴: 판을 받아 계획을 돌려주고, 연결이 꺼지지 않아야 한다.
        int through = 0;
        foreach (var board in boards)
        {
            var plan = PlannerNative.TryPlan(board.input, board.rules, board.style, default);
            if (plan != null && Same(plan, board.expected, out _)) through++;
        }
        bool entryOk = through == boards.Count && PlannerNative.Enabled;
        if (!entryOk) problems++;
        Console.WriteLine($"TryPlan (the game's entry): {(entryOk ? "ok" : "PROBLEM")} — {through} of {boards.Count} boards planned by the library with the same decisions; status [{PlannerNative.Status}]");

        using (var self = System.Diagnostics.Process.GetCurrentProcess())
            Console.WriteLine($"this process (tool + library): peak working set {self.PeakWorkingSet64 / (1024.0 * 1024.0):F0} MB");
        Console.WriteLine($"problems {problems}");
        return problems;
    }

    /// <summary>세 번 데운 뒤 아홉 번 재어 중간값(ms).</summary>
    static double MedianMs(Action action)
    {
        for (int warm = 0; warm < 3; warm++) action();
        var times = new double[9];
        for (int round = 0; round < times.Length; round++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            action();
            times[round] = watch.Elapsed.TotalMilliseconds;
        }
        Array.Sort(times);
        return times[times.Length / 2];
    }

    static (EnemyTurnPlan plan, EnemyDecisionDiagnostics diagnostics) PlanOnce(CombatCommandInput input,
        IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style)
    {
        EnemyTurnPlan plan = null;
        var diagnostics = new EnemyDecisionDiagnostics();
        foreach (var _ in EnemyTurnPlanner.Plan(input, rules, diagnostics, value => plan = value, style)) { }
        return (plan, diagnostics);
    }

    /// <summary>적 턴 전체를 게임처럼(행동마다 새 세션, 같은 옆 캐시) 진행한다. 돌려주는 판은 마지막으로 받아들여진 행동 뒤의 판이다.</summary>
    static (List<string> done, int rejects, int fallbacks, CombatCommandInput board, bool ended) PlayTurn(CombatCommandInput input,
        IReadOnlyList<IMovementTileRule> rules, EnemyTurnPlannerStyle style)
    {
        var settings = new EnemyDecisionSettings(decisionModel: EnemyDecisionModel.TurnPlanner, plannerStyle: style);
        var cache = new EnemyDecisionSideCache();
        var board = input;
        int rejects = 0, fallbacks = 0;
        bool ended = false;
        var done = new List<string>();
        for (int guard = 0; guard < 64; guard++)
        {
            var diagnostics = new EnemyDecisionDiagnostics();
            using var session = new EnemyDecisionSession(board, rules, settings, diagnostics, cache);
            CombatCommandTransition transition;
            while (true)
            {
                while (!session.IsReady) { session.Step(); if (session.IsWaiting) System.Threading.Thread.Sleep(1); }
                transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
                if (transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                rejects++;
                session.RejectSelected();
            }
            fallbacks += diagnostics.CapHits;
            done.Add(Text(session.Decision));
            if (!transition.Accepted) { done.Add("REJECTED-END"); break; }
            if (session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
            board = CombatCommandComposition.Project(transition);
            if (transition.Outcome.IsStageEnded) { ended = true; done.Add("End(stage ended)"); break; }
        }
        return (done, rejects, fallbacks, board, ended);
    }

    /// <summary>
    /// 막판 판: 벤치마크 일반 판(EnemyAiBenchmarkFixtures.Build의 N 판)과 같은 값(HP 100, 공격 10, 이동 3, 사거리 4, 16×16, 적 진영 차례)에
    /// 플레이어 메인(멀리 (0,0))과 HP 1인 플레이어 유닛((13,13)), 그 옆의 적 둘만 둔다.
    /// 끈 값은 HP 1 유닛을 잡으면 남은 상대(메인)가 멀어 걸음 벌점이 두 유닛 몫으로 늘어 잡지 않는다(시뮬레이터 knobs 설계 §12.8).
    /// </summary>
    static CombatCommandInput EndgameBoard()
    {
        const int size = 16;
        var template = CombatCommandTestData.Input(empty: true);
        var characters = new[]
        {
            CombatCommandTestData.Character(1, EntityKey.Unit_MainCharacter, new CellCoord(0, 0), Owner.Player, 10, main: true),
            CombatCommandTestData.With(CombatCommandTestData.Character(2, EntityKey.Unit_Cowboy, new CellCoord(13, 13), Owner.Player, 10), hp: 1),
            CombatCommandTestData.With(CombatCommandTestData.Character(11, EntityKey.Unit_Demon, new CellCoord(13, 15), Owner.Enemy, 10), appointRange: 4),
            CombatCommandTestData.With(CombatCommandTestData.Character(12, EntityKey.Unit_Demon, new CellCoord(15, 14), Owner.Enemy, 10), appointRange: 4),
        };
        var single = new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.Single, TargetingSplash.None, 0);
        var profiles = characters.Select(c => c.CharacterKey).Distinct()
            .Select(key => new CombatAttackProfile(CombatCommandTestData.Spec(key, 10, CategoryKey.Main), single)).ToArray();
        var tiles = new List<MovementTileFact>();
        var definitions = new List<ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks.StageGimmickSpec>();
        var environment = new MovementEnvironmentFacts(tiles);
        var state = new CombatCommandState(size, size, CombatFlowPhase.Automatic,
            Array.Empty<StructureCombatFacts>(), new CombatTurnFacts(StagePhase.Combat, controllerPhase: CombatControllerPhase.Enemy,
                controllerTurnSequence: 2, completedPlayerTurnCount: 1, completedControllerTurnCount: 1),
            environment, EnvironmentProgressFacts.Initial(environment, 1u), itemRandomState: 1u);
        state = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks.StageGimmickComposition.Initialize(state, definitions);
        var owned = characters.Where(c => c.OwnedId.HasValue)
            .Select(c => new OwnedCharacterRecord(c.OwnedId.Value, c.CharacterKey, c.OwnershipRole.Value)).ToArray();
        var input = new CombatCommandInput(0, CombatCommandKind.CompleteEnemyTurn, EntityId.Empty, default,
            state, characters, profiles, template.Main, owned, owned.ToDictionary(o => o.Id, _ => 0),
            template.Souls, template.Artifacts,
            battle: new CombatBattleFacts(8, 1, 2, 2, Array.Empty<CharacterInstanceId>(), 0, Array.Empty<CellCoord>(), definitions),
            processingKind: CombatProcessingKind.Advance, battleInstanceId: 1,
            environmentBindings: new EnvironmentSemanticBindings(tiles.OfType<StaticTerrainFact>().Select(t => t.Id).ToArray(),
                Array.Empty<long>(), Array.Empty<EntityId>()),
            expectedBattleInstanceId: 1, expectedControllerTurnSequence: 2);
        var main = input.Characters.Single(c => c.OwnershipRole == CharacterOwnershipRole.Main);
        return input.WithWorld(input.State, input.Characters, input.Main.With(currentHealth: main.Health.CurrentHealth,
            persistentMaxHealth: main.Health.MaxHealth, persistentAttack: main.Stats.AttackPower), input.SoulCounts, input.Souls, input.EnvironmentBindings);
    }

    /// <summary>
    /// 차례대로 둬 보기 확인(한 턴 더 보기 설계 §10 LA-c). 시작 판에서 바로 턴을 넘긴 위험 판에서 플레이어 유닛마다
    /// (가) 같은 판에서 따로 고른 응수(옛 깊은 V의 꼴)와 (나) 앞 유닛의 응수가 반영된 판에서 고른 응수(한 턴 더 보기의 꼴)를 나란히 적는다.
    /// 응수마다 다친 적 유닛(ID:잃은 HP, 죽으면 †)을 적는다. (가)는 여럿이 같은 적을 노릴 수 있고, (나)는 앞 유닛이 잡은 적을 다시 노리지 않는다.
    /// weak면 첫 유닛이 (가)에서 가장 많이 깎은 적의 HP를 그 피해만큼으로 낮춘 판에서 본다(한 방에 죽게 — 벤치마크 판은 한 방에 죽는 적이 없다).
    /// </summary>
    static int Sequential(string[] ids, bool weak)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var Enemy = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy;
        var Player = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Player;
        var InProgress = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.StageOutcome.InProgress;
        var CommandKind = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.CombatProcessingKind.Command;
        var EndTurn = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.CombatCommandKind.EndPlayerTurn;
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            var fair = PlannerBoard.Fair(input);
            var evaluator = new PlannerEvaluator(fair);
            var simulator = new PlannerSimulator(rules);
            var risk = PlannerReply.TurnToPlayer(new PlannerState(fair, InProgress), simulator, PlannerBoard.Seed(input));
            if (risk == null || risk.IsEnded)
            {
                Console.WriteLine($"{id}: risk board {(risk == null ? "rejected" : "ended " + risk.Outcome)}");
                continue;
            }
            var start = PlannerBoard.Rebuild(risk.Input, CommandKind, EndTurn);
            PlannerState Pick(CombatCommandInput board, CharacterCombatFacts unit)
            {
                PlannerState best = null;
                foreach (var _ in PlannerReply.BestReplySteps(board, unit, Player, evaluator, simulator,
                    evaluator.Assets(board, Player), evaluator.Assets(board, Enemy), (had, chosen) => best = chosen)) { }
                return best;
            }
            if (weak)
            {
                var first = PlannerEvaluator.Living(start, Player).Select(u => Pick(start, u)).FirstOrDefault(b => b != null);
                var victim = first == null ? null : PlannerEvaluator.Living(start, Enemy)
                    .Select(e => (e, lost: e.Health.CurrentHealth - (first.Input.Characters.SingleOrDefault(c => c.EntityId == e.EntityId)?.Health.CurrentHealth ?? 0)))
                    .Where(x => x.lost > 0).OrderByDescending(x => x.lost).Select(x => ((CharacterCombatFacts e, int lost)?)x).FirstOrDefault();
                if (victim.HasValue)
                {
                    var (e, lost) = victim.Value;
                    var health = new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.HealthStateSnapshot(lost, e.Health.MaxHealth);
                    var characters = start.Characters.Select(c => c.EntityId == e.EntityId ? c.WithHealth(health) : c).ToArray();
                    start = start.WithWorld(start.State, characters, start.Main, start.SoulCounts, start.Souls, start.EnvironmentBindings);
                    Console.WriteLine($"{id}: enemy {e.EntityId.Value} HP {e.Health.CurrentHealth} -> {lost}");
                }
            }
            string Hurt(CombatCommandInput before, CombatCommandInput after)
            {
                var parts = new List<string>();
                foreach (var e in PlannerEvaluator.Living(before, Enemy))
                {
                    var later = after.Characters.SingleOrDefault(c => c.EntityId == e.EntityId);
                    int left = later == null || !PlannerEvaluator.OnField(later) ? 0 : later.Health.CurrentHealth;
                    if (left < e.Health.CurrentHealth) parts.Add($"{e.EntityId.Value}:{e.Health.CurrentHealth - left}{(left == 0 ? "†" : "")}");
                }
                return parts.Count == 0 ? "(none)" : string.Join(",", parts);
            }
            var apart = new List<string>();
            foreach (var unit in PlannerEvaluator.Living(start, Player).ToArray())
            {
                var best = Pick(start, unit);
                apart.Add($"{unit.EntityId.Value}->{(best == null ? "stay" : Hurt(start, best.Input))}");
            }
            var together = new List<string>();
            var board = start;
            foreach (var pid in PlannerEvaluator.Living(start, Player).Select(c => c.EntityId).ToArray())
            {
                var unit = board.Characters.SingleOrDefault(c => c.EntityId == pid);
                if (unit == null || !PlannerEvaluator.OnField(unit)) { together.Add($"{pid.Value}->gone"); continue; }
                var best = Pick(board, unit);
                if (best == null) { together.Add($"{pid.Value}->stay"); continue; }
                together.Add($"{pid.Value}->{Hurt(board, best.Input)}");
                if (best.IsEnded) { together.Add("ended " + best.Outcome); break; }
                board = PlannerBoard.Rebuild(best.Input, CommandKind, EndTurn);
            }
            Console.WriteLine($"{id}: apart    {string.Join("  ", apart)}");
            Console.WriteLine($"{id}: together {string.Join("  ", together)}");
        }
        return 0;
    }

    /// <summary>계획 하나가 새로 만드는 메모리(이 스레드에서 할당한 바이트)와 시간. GC 부담을 보려고 잰다(별도 스레드·병렬 설계 §8).</summary>
    static int Alloc(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        Console.WriteLine("fixture | plan ms | allocated MB | MB/s");
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            long before = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { })) { }
            double ms = watch.Elapsed.TotalMilliseconds;
            double mb = (GC.GetAllocatedBytesForCurrentThread() - before) / 1048576.0;
            Console.WriteLine($"{id,-4} | {ms,8:F0} | {mb,10:F0} | {mb / (ms / 1000),6:F0}");
        }
        return 0;
    }

    /// <summary>계획의 기본 동작 하나가 할당하는 바이트(평균). 계획 하나의 호출 수를 곱해 어디서 많이 만드는지 본다.</summary>
    static int AllocParts(string id)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var Enemy = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy;
        var input = Consistent(id, 1);
        var fair = PlannerBoard.Fair(input);
        var root = new PlannerState(fair, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.StageOutcome.InProgress);
        var evaluator = new PlannerEvaluator(fair);
        var simulator = new PlannerSimulator(rules);
        var enemies = PlannerEvaluator.Living(fair, Enemy).ToArray();
        var paths = enemies.SelectMany(u => PlannerCandidates.Paths(fair, u).Take(5).Select(p => (u, p))).ToArray();
        var boards = paths.Select(x => simulator.ApplyEnemy(root, EnemyDecision.Move(x.u.EntityId, x.p, default))).Where(b => b != null).ToArray();
        foreach (var b in boards) evaluator.Value(b);   // 도달 표 데우기
        void Measure(string name, int count, Action work)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            work();
            Console.WriteLine($"{name,-34} {(GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0 / count,9:F1} KB/call {watch.Elapsed.TotalMilliseconds / count,8:F3} ms/call");
        }
        Measure("ApplyEnemy(move)+Project", paths.Length, () => { foreach (var (u, p) in paths) simulator.ApplyEnemy(root, EnemyDecision.Move(u.EntityId, p, default)); });
        Measure("Value (warm reach)", boards.Length, () => { foreach (var b in boards) evaluator.Value(b); });
        Measure("  Risk", boards.Length, () => { foreach (var b in boards) evaluator.Risk(b.Input, Enemy); });
        Measure("  Opportunity", boards.Length, () => { foreach (var b in boards) evaluator.Opportunity(b.Input, Enemy); });
        Measure("  GoalTerm", boards.Length, () => { foreach (var b in boards) evaluator.GoalTerm(b.Input); });
        Measure("  Assets x2", boards.Length, () => { foreach (var b in boards) { evaluator.Assets(b.Input, Enemy); evaluator.Assets(b.Input, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Player); } });
        Measure("Signature", boards.Length, () => { foreach (var b in boards) PlannerBoard.Signature(b.Input); });
        Measure("Aims (GetAttackRange) per unit", enemies.Length, () => { foreach (var u in enemies) PlannerCandidates.Aims(fair, u, null).ToArray(); });
        Measure("Paths per unit", enemies.Length, () => { foreach (var u in enemies) PlannerCandidates.Paths(fair, u).ToArray(); });
        Measure("TargetsNear per path", paths.Length, () => { foreach (var (u, p) in paths) PlannerCandidates.TargetsNear(fair, u, p.Endpoint); });
        Measure("QuickMoveScore per path", paths.Length, () => { foreach (var (u, p) in paths) evaluator.QuickMoveScore(fair, u, p.Endpoint); });
        var plannerFresh = new PlannerEvaluator(fair);
        Measure("Reach (cold) per unit", enemies.Length, () => { foreach (var u in enemies) plannerFresh.Reach(u, u.Anchor.Value); });
        Measure("Fair", 5, () => { for (int i = 0; i < 5; i++) PlannerBoard.Fair(input); });
        var Player = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Player;
        var board0 = boards[0].Input;
        var players = PlannerEvaluator.Living(board0, Player).ToArray();
        var enemyTargets = PlannerEvaluator.Targets(board0, Player);
        Measure("Living(player)", 100, () => { for (int i = 0; i < 100; i++) PlannerEvaluator.Living(board0, Player).ToArray(); });
        Measure("Targets(player side)", 100, () => { for (int i = 0; i < 100; i++) PlannerEvaluator.Targets(board0, Player); });
        Measure("CanStrike per player unit", players.Length * 20, () => { for (int r = 0; r < 20; r++) foreach (var u in players) PlannerEvaluator.CanStrike(board0, u, false); });
        Measure("Reach (warm) per player unit", players.Length * 20, () => { for (int r = 0; r < 20; r++) foreach (var u in players) evaluator.Reach(u, u.Anchor.Value); });
        Measure("BestStrike per player unit", players.Length * 5, () => { for (int r = 0; r < 5; r++) foreach (var u in players) evaluator.BestStrike(board0, u, enemyTargets, false); });
        var pairs = players.SelectMany(u => enemyTargets.Select(t => (u, t))).Take(40).ToArray();
        Measure("Estimate per pair", pairs.Length, () => { foreach (var (u, t) in pairs) evaluator.Estimate(board0, u, t, 100); });
        Measure("  RequiredProfile per pair", pairs.Length, () => { foreach (var (u, t) in pairs) CombatCommandCalculator.RequiredProfile(board0, u); });
        Measure("  RequiredProfile+CommonAttackDamage", pairs.Length, () => { foreach (var (u, t) in pairs) CombatAttackCalculator.CommonAttackDamage(board0, u, CombatCommandCalculator.RequiredProfile(board0, u), ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.CombatDamageKind.OrdinaryAttack); });
        int inReach = players.Sum(u => enemyTargets.Count(t => t.Cells.Any(c => evaluator.Reach(u, u.Anchor.Value).TryGetValue(c, out var v) && v > 0)));
        Console.WriteLine($"player units {players.Length}, enemy targets {enemyTargets.Count}, (unit,target) pairs in reach {inReach}");
        return 0;
    }

    /// <summary>
    /// 계획 하나가 할당한 메모리를 형식별로 나눈다. 런타임의 할당 표본(약 100KB마다 그때 만든 객체의 형식 하나)을 모은다.
    /// 누가 만들었는지(Core·계획 AI)는 모르고 무엇을 만들었는지만 안다.
    /// </summary>
    static int AllocByType(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var total = new Dictionary<string, long>();
        long allocatedTotal = 0;
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { }, EnemyTurnPlannerStyle.Default.WithLookahead(false))) { } // 데우기(JIT 할당 빼기). l0(옛 깊은 V)으로 잰다
            Dictionary<string, long> bytes;
            long allocated;
            using (var sampler = new AllocationSampler())
            {
                System.Threading.Thread.Sleep(500);
                long before = GC.GetAllocatedBytesForCurrentThread();
                foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { }, EnemyTurnPlannerStyle.Default.WithLookahead(false))) { }
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                System.Threading.Thread.Sleep(2000);
                bytes = sampler.Snapshot();
            }
            long sampled = bytes.Values.Sum();
            Console.WriteLine($"{id,-4} allocated {allocated / 1048576.0,8:F0} MB, sampled {sampled / 1048576.0,8:F0} MB ({bytes.Values.Count} kinds)");
            foreach (var category in Categorize(bytes).OrderByDescending(p => p.Value))
                Console.WriteLine($"     {category.Key,-28} {100.0 * category.Value / sampled,5:F1}%");
            foreach (var pair in bytes) total[pair.Key] = total.TryGetValue(pair.Key, out var v) ? v + pair.Value : pair.Value;
            allocatedTotal += allocated;
        }
        long all = total.Values.Sum();
        Console.WriteLine($"ALL  allocated {allocatedTotal / 1048576.0,8:F0} MB, sampled {all / 1048576.0,8:F0} MB");
        foreach (var category in Categorize(total).OrderByDescending(p => p.Value))
            Console.WriteLine($"     {category.Key,-28} {100.0 * category.Value / all,5:F1}%");
        Console.WriteLine("top types (all boards):");
        foreach (var pair in total.OrderByDescending(p => p.Value).Take(40))
            Console.WriteLine($"  {100.0 * pair.Value / all,5:F1}%  {Category(pair.Key),-28} {pair.Key}");
        return 0;
    }

    /// <summary>
    /// 계획 하나(l1, 일꾼 1명)가 만든 객체의 수를 어림한다(할당 줄이기 설계 AR-0). 런타임의 할당 표본은 약 100KB마다 그때 만든 객체 하나의
    /// 형식과 크기를 알려 준다. 표본 하나는 "그 크기의 객체가 (표본 간격 ÷ 크기)개 있었다"로 센다(큰 객체일수록 표본에 잘 걸리므로).
    /// 판마다 할당 바이트, 어림한 객체 수, 평균 크기, 정산·판 매김 하나당 객체 수를 적고, 끝에 크기 구간별·형식별 몫을 적는다.
    /// Unity(Mono)에서는 객체 하나를 만드는 데 드는 시간이 .NET보다 길어서(스레드 측정 시험), 객체 수가 그쪽 비용의 근거가 된다.
    /// </summary>
    static int AllocCount(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var bytesByType = new Dictionary<string, double>();
        var countByType = new Dictionary<string, double>();
        var edges = new long[] { 32, 48, 64, 96, 128, 256, 1024, 85000, long.MaxValue };
        var bucketCount = new double[edges.Length];
        var bucketBytes = new double[edges.Length];
        double allBytes = 0, allCount = 0, allMs = 0;
        long allSims = 0, allEvals = 0;
        Console.WriteLine("fixture | plan ms | allocated MB | objects (M, est) | mean B | sims  evals | objects per sim+eval");
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { }, workers: 1)) { } // 데우기
            EnemyTurnPlan plan = null;
            List<(string type, long amount, long size)> samples;
            long allocated;
            double ms;
            using (var sampler = new AllocationSampler(sizes: true))
            {
                System.Threading.Thread.Sleep(500);
                long before = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => plan = value, workers: 1)) { }
                ms = watch.Elapsed.TotalMilliseconds;
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                System.Threading.Thread.Sleep(2000);
                samples = sampler.SnapshotSizes();
            }
            double count = 0, sampled = 0;
            foreach (var (type, amount, size) in samples)
            {
                if (size <= 0) continue;
                double objects = (double)amount / size;
                count += objects;
                sampled += amount;
                bytesByType[type] = (bytesByType.TryGetValue(type, out var b) ? b : 0) + amount;
                countByType[type] = (countByType.TryGetValue(type, out var c) ? c : 0) + objects;
                int bucket = Array.FindIndex(edges, edge => size <= edge);
                bucketCount[bucket] += objects;
                bucketBytes[bucket] += amount;
            }
            // 표본 합이 실제 할당과 조금 다르므로 실제 할당에 맞춰 늘린다.
            double scale = sampled > 0 ? allocated / sampled : 0;
            count *= scale;
            var stats = plan.Stats;
            long work = stats.Simulations + stats.ReplySimulations + stats.Evaluations;
            Console.WriteLine($"{id,-7} | {ms,7:F0} | {allocated / 1048576.0,12:F0} | {count / 1e6,16:F2} | {allocated / Math.Max(1, count),6:F0} | " +
                $"{stats.Simulations + stats.ReplySimulations,5} {stats.Evaluations,5} | {count / Math.Max(1, work),8:F0}");
            allBytes += allocated; allCount += count; allMs += ms;
            allSims += stats.Simulations + stats.ReplySimulations; allEvals += stats.Evaluations;
        }
        Console.WriteLine($"ALL     | {allMs,7:F0} | {allBytes / 1048576.0,12:F0} | {allCount / 1e6,16:F2} | {allBytes / Math.Max(1, allCount),6:F0} | " +
            $"{allSims,5} {allEvals,5} | {allCount / Math.Max(1, allSims + allEvals),8:F0}");
        Console.WriteLine($"objects per ms (.NET): {allCount / allMs:F0}");
        double sumCount = bucketCount.Sum(), sumBytes = bucketBytes.Sum();
        Console.WriteLine("size bucket (bytes) | objects %  bytes %");
        long lower = 0;
        for (int i = 0; i < edges.Length; i++)
        {
            string label = edges[i] == long.MaxValue ? $"> {lower}" : $"{lower + 1}..{edges[i]}";
            Console.WriteLine($"  {label,-16} | {100 * bucketCount[i] / sumCount,8:F1}  {100 * bucketBytes[i] / sumBytes,7:F1}");
            lower = edges[i];
        }
        Console.WriteLine("top types by object count (all boards): objects %  bytes %  mean B");
        foreach (var pair in countByType.OrderByDescending(p => p.Value).Take(40))
            Console.WriteLine($"  {100 * pair.Value / sumCount,5:F1}  {100 * bytesByType[pair.Key] / sumBytes,5:F1}  {bytesByType[pair.Key] / pair.Value,7:F0}  {pair.Key}");
        return 0;
    }

    /// <summary>
    /// 계획 하나(l1)의 할당을 "어느 Core 함수의 람다·반복기가 만들었나"로 나눈다(람다 걷기 측정, 2026-11-18).
    /// 할당 표본의 형식 핸들(TypeID)을 Core·계획 AI 어셈블리의 형식과 맞춰, 람다 묶음 객체(<c>&lt;&gt;c__DisplayClass</c>)와
    /// 반복기(<c>&lt;함수&gt;d__N</c>)를 둘러싼 형식·함수 이름으로 바꾼다. 대리자(<c>Func</c>)·LINQ 반복기 자체는 자리를 알 수 없어 형식 이름으로 남긴다.
    /// </summary>
    static int AllocBySite(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var handles = new Dictionary<long, Type>();
        foreach (var t in CoreTypes.Values)
            try { handles[t.TypeHandle.Value.ToInt64()] = t; } catch { }
        var total = new Dictionary<string, long>();
        long all = 0;
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { })) { }
            Dictionary<(string, long), long> bytes;
            using (var sampler = new AllocationSampler(byHandle: true))
            {
                System.Threading.Thread.Sleep(500);
                foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { })) { }
                System.Threading.Thread.Sleep(2000);
                bytes = sampler.SnapshotByHandle();
            }
            foreach (var pair in bytes)
            {
                string site = Site(pair.Key.Item1, handles.TryGetValue(pair.Key.Item2, out var type) ? type : null);
                total[site] = total.TryGetValue(site, out var v) ? v + pair.Value : pair.Value;
                all += pair.Value;
            }
        }
        Console.WriteLine($"sampled {all / 1048576.0:F0} MB over {string.Join(",", ids)} (l1)");
        foreach (var pair in total.OrderByDescending(p => p.Value).Take(80))
            Console.WriteLine($"  {100.0 * pair.Value / all,5:F1}%  {pair.Key}");
        return 0;
    }

    /// <summary>
    /// 계획 하나(l1)에서 같은 정산이 몇 번 되풀이되나(속도 방향 C, 병렬 설계 §21). 정산마다 두 열쇠로 센다.
    /// 좁은 열쇠 = 판 상태 객체·캐릭터 목록 객체가 같고 행동이 같음(확실히 같은 정산). 넓은 열쇠 = 판 서명(위치·체력·행동 사용)이 같고 행동이 같음
    /// (서명에 없는 상태가 다르면 다른 정산일 수 있어 위쪽 한계).
    /// </summary>
    static int SettleRepeat(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        Console.WriteLine("fixture | settlements | exact repeats | signature repeats");
        long all = 0, allExact = 0, allWide = 0;
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            var exact = new HashSet<(object, object, string)>();
            var wide = new HashSet<string>();
            long total = 0, exactHits = 0, wideHits = 0;
            PlannerSimulator.Observe = (board, decision) =>
            {
                string action = decision != null ? Text(decision)
                    : board.Kind + "#" + board.ActorId.Value + (board.Path != null ? " path " + string.Join(">", board.Path.Cells.Select(c => c.X + "," + c.Y)) : "")
                      + " aim " + board.Aim.Kind + (board.Aim.Cell.HasValue ? "@" + board.Aim.Cell.Value.X + "," + board.Aim.Cell.Value.Y : "") + "/" + board.Aim.Direction;
                total++;
                if (!exact.Add((board.State, board.Characters, action))) exactHits++;
                if (!wide.Add(PlannerBoard.Signature(board) + "||" + action)) wideHits++;
            };
            try { foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { })) { } }
            finally { PlannerSimulator.Observe = null; }
            Console.WriteLine($"{id,-4} | {total,8} | {exactHits,7} ({100.0 * exactHits / Math.Max(1, total),5:F1}%) | {wideHits,7} ({100.0 * wideHits / Math.Max(1, total),5:F1}%)");
            all += total; allExact += exactHits; allWide += wideHits;
        }
        Console.WriteLine($"ALL  | {all,8} | {allExact,7} ({100.0 * allExact / Math.Max(1, all),5:F1}%) | {allWide,7} ({100.0 * allWide / Math.Max(1, all),5:F1}%)");
        return 0;
    }

    /// <summary>람다 묶음·반복기 형식이면 "둘러싼 형식.함수 [종류]", 아니면 형식 이름.</summary>
    static string Site(string name, Type type)
    {
        if (type == null || type.DeclaringType == null) return name;
        var outer = type.DeclaringType;
        while (outer.DeclaringType != null && outer.Name.StartsWith("<")) outer = outer.DeclaringType;
        string owner = outer.FullName.Substring(outer.FullName.LastIndexOf('.') + 1);
        if (type.Name.StartsWith("<>c__DisplayClass"))
        {
            var lambdas = type.GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly)
                .Select(m => m.Name).Where(n => n.StartsWith("<")).Select(n => n.Substring(1, n.IndexOf('>') - 1)).Distinct().ToArray();
            return $"{owner}.{string.Join("/", lambdas)} [람다 묶음]";
        }
        if (type.Name.StartsWith("<") && type.Name.Contains(">d__"))
            return $"{owner}.{type.Name.Substring(1, type.Name.IndexOf('>') - 1)} [반복기]";
        return $"{owner}+{type.Name}";
    }

    /// <summary>
    /// 일꾼 수별 계획 시간(여러 코어 설계 §8-4·6). 판마다 일꾼 1명으로 한 번 데우고(그 계획이 기준), 라운드마다 일꾼 수를 차례로 바꿔 가며
    /// 잰다(같은 실행 안에서 번갈아 재어 PC 부하가 한쪽에 몰리지 않게). 일꾼 수마다 평균 시간과 일꾼 1명 대비 배수를 적는다.
    /// 잴 때마다 고른 계획(행동 순서)과 정산 수·판 매김 수가 기준과 같은지 견준다. 하나라도 다르면 실패(0이 아닌 종료 값)다.
    /// </summary>
    static int Scale(string[] ids, int rounds, int[] workerCounts)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        Console.WriteLine($"logical cores {Environment.ProcessorCount}, auto workers {EnemyTurnPlannerConfig.AutoWorkers(Environment.ProcessorCount)}, " +
            $"server GC {System.Runtime.GCSettings.IsServerGC}, concurrent GC {System.Runtime.GCSettings.LatencyMode}, rounds {rounds}");
        Console.WriteLine("fixture | " + string.Join(" | ", workerCounts.Select(w => $"w{w,-2} ms    x   bundles")) + " | same");
        var totals = new double[workerCounts.Length];
        int different = 0;
        string Key(EnemyTurnPlan plan)
        {
            var s = plan.Stats;
            return $"sims={s.Simulations} reply={s.ReplySimulations} evals={s.Evaluations} beam={s.BeamSteps} fail={s.Failures} " +
                $"last={s.LastFailure} reranked={s.Reranked} flipped={s.Flipped} replies={s.LookaheadReplies} damageCalls={s.DamageCalls} " +
                $"blocked={s.DamageBlocked} | " + string.Join(" ", plan.Decisions.Select(Text));
        }
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            EnemyTurnPlan reference = null;
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => reference = value, workers: 1)) { }
            string expected = Key(reference);
            var ms = new double[workerCounts.Length];
            var bundles = new int[workerCounts.Length];
            var last = new EnemyTurnPlan[workerCounts.Length];
            int wrong = 0;
            for (int r = 0; r < rounds; r++)
                for (int w = 0; w < workerCounts.Length; w++)
                {
                    GC.Collect();
                    EnemyTurnPlan plan = null;
                    var watch = Stopwatch.StartNew();
                    foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => plan = value, workers: workerCounts[w])) { }
                    ms[w] += watch.Elapsed.TotalMilliseconds;
                    bundles[w] = Math.Max(bundles[w], plan.Stats.Bundles);
                    last[w] = plan;
                    if (Key(plan) != expected)
                    {
                        wrong++;
                        if (wrong == 1)
                        {
                            Console.WriteLine($"   {id} w{workerCounts[w]} differs:");
                            Console.WriteLine($"     base {expected}");
                            Console.WriteLine($"     this {Key(plan)}");
                        }
                    }
                }
            different += wrong;
            for (int w = 0; w < workerCounts.Length; w++) { ms[w] /= rounds; totals[w] += ms[w]; }
            Console.WriteLine($"{id,-7} | " + string.Join(" | ", workerCounts.Select((count, w) => $"{ms[w],8:F0} {ms[0] / ms[w],5:F2} {bundles[w],5}")) +
                $" | {(wrong == 0 ? "yes" : "NO x" + wrong)}");
            // 묶음마다 기억을 따로 채우는 몫(진단): 도달 표·덮는 칸을 새로 만든 수, 예상 피해 기억 적중률, 기믹 예보에 물은 수.
            Console.WriteLine("        | " + string.Join(" | ", workerCounts.Select((count, w) =>
            {
                var s = last[w].Stats;
                return $"reach {s.ReachComputations} cover {s.CoverComputations} hit {(s.DamageCalls == 0 ? 0 : 100.0 * s.DamageHits / s.DamageCalls):F1}% hazard {s.HazardQueries}";
            })));
        }
        Console.WriteLine($"ALL     | " + string.Join(" | ", workerCounts.Select((count, w) => $"{totals[w],8:F0} {totals[0] / totals[w],5:F2}      ")) +
            $" | different {different}");
        return different == 0 ? 0 : 1;
    }

    /// <summary>
    /// 계획 하나(l1)의 시간·할당. 판마다 한 번 데운 뒤 rounds번 잰 평균(람다 걷기 측정, 2026-11-18).
    /// 할당은 프로세스 전체의 것이다(일꾼이 여럿이면 다른 스레드의 할당도 세야 한다. 일꾼 1명일 때는 계획 스레드의 할당과 같다).
    /// </summary>
    static int Bench(string[] ids, int rounds)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        Console.WriteLine($"workers {EnemyTurnPlannerConfig.Workers}");
        double allMs = 0, allMb = 0;
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { })) { }
            double ms = 0, mb = 0;
            for (int r = 0; r < rounds; r++)
            {
                GC.Collect();
                long before = GC.GetTotalAllocatedBytes(true);
                var watch = Stopwatch.StartNew();
                foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { })) { }
                ms += watch.Elapsed.TotalMilliseconds;
                mb += (GC.GetTotalAllocatedBytes(true) - before) / 1048576.0;
            }
            ms /= rounds; mb /= rounds;
            allMs += ms; allMb += mb;
            Console.WriteLine($"{id,-4} | {ms,8:F0} ms | {mb,8:F0} MB");
        }
        Console.WriteLine($"ALL  | {allMs,8:F0} ms | {allMb,8:F0} MB");
        return 0;
    }

    static readonly Dictionary<string, Type> CoreTypes = AppDomain.CurrentDomain.GetAssemblies()
        .Where(a => a.GetName().Name.StartsWith("ProjectL"))
        .SelectMany(a => { try { return a.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); } })
        .GroupBy(t => t.FullName).ToDictionary(g => g.Key, g => g.First());

    static Dictionary<string, long> Categorize(Dictionary<string, long> bytes)
    {
        var result = new Dictionary<string, long>();
        foreach (var pair in bytes)
        {
            string key = Category(pair.Key);
            result[key] = result.TryGetValue(key, out var v) ? v + pair.Value : pair.Value;
        }
        return result;
    }

    /// <summary>할당 표본 형식 이름 하나를 묶음 이름으로. 배열·컬렉션은 담는 형식을 본다.</summary>
    static string Category(string typeName)
    {
        string name = typeName ?? "";
        bool collection = name.EndsWith("[]") || name.Contains("`");
        string inner = name;
        if (collection)
        {
            int open = name.IndexOf('[');
            inner = open >= 0 && name.Length > open + 1 && name[open + 1] != ']' ? name.Substring(open + 1) : name.Replace("[]", "");
        }
        bool IsEvent(string n) => CoreTypes.Where(p => n.Contains(p.Key)).Any(p => typeof(CombatEvent).IsAssignableFrom(p.Value));
        bool eventish = inner.Contains("CombatHealthExecution") || inner.Contains("CombatHealthClaim") || inner.Contains("CombatDamageOrigin") ||
            inner.Contains("Evidence") || inner.Contains("HealthStep") ||
            inner.Contains(typeof(CombatEvent).FullName) && !inner.Contains(typeof(CombatEvent).FullName + "Kind") || IsEvent(inner);
        // 람다·LINQ·반복기는 담는 형식과 상관없이 따로 센다(무엇을 셌는지가 아니라 어떻게 셌는지의 비용).
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^<\w+Steps>d__")) return "Core 단계 반복기(yield)";
        if (name.StartsWith("System.Func`") || name.StartsWith("System.Action`") || name.StartsWith("System.Predicate`") ||
            name.Contains("Iterator") || name.Contains("Enumerator") || name.Contains("DisplayClass") || name.StartsWith("<") ||
            name.Contains("+<") || name.Contains("Linq") || name.Contains("Grouping") || name.Contains("Lookup"))
            return eventish ? "사건 관련 (LINQ·람다)" : "LINQ·람다·반복기";
        if (eventish) return "사건·증거 (객체·목록)";
        if (inner.Contains("CharacterCombatFacts") || inner.Contains("CharacterStateChange") || inner.Contains("CharacterHealth") ||
            inner.Contains("CharacterStats") || inner.Contains("CharacterTraitEffects"))
            return "캐릭터 사실 (객체·배열·사전)";
        if (inner.Contains(".EnemyPlanner.")) return "계획 AI 형식";
        if (inner.Contains("ProjectL.")) return collection ? "Core 형식 (배열·집합·사전)" : "Core 형식 (객체)";
        if (collection) return "시스템 배열·컬렉션";
        return "시스템 기타";
    }

    /// <summary>
    /// 정산 한 번에 사건이 몇 개 나오는지, 정산·결과 검증·다음 판 만들기에 시간·할당이 얼마나 드는지 잰다.
    /// 판마다 적 유닛의 제자리 공격(유닛당 3개)·이동(유닛당 5개)을 돌린다. 결과 검증은 같은 값으로 결과 묶음을 다시 만들어 잰다.
    /// </summary>
    static int Settle(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var Enemy = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy;
        const int Repeat = 20;
        var kinds = new Dictionary<CombatEventKind, long>();
        Console.WriteLine("fixture kind   n | events avg max | settle ms KB | rebuild ms KB | project ms KB");
        foreach (var id in ids)
        {
            var fair = PlannerBoard.Fair(Consistent(id, 1));
            var decisions = new List<(string kind, EnemyDecision decision)>();
            foreach (var unit in PlannerEvaluator.Living(fair, Enemy).ToArray())
            {
                foreach (var (aim, source) in PlannerCandidates.Aims(fair, unit, null).Take(3))
                    decisions.Add(("attack", EnemyDecision.Attack(unit.EntityId, aim, source)));
                foreach (var path in PlannerCandidates.Paths(fair, unit).Take(5))
                    decisions.Add(("move", EnemyDecision.Move(unit.EntityId, path, default)));
            }
            foreach (var group in decisions.GroupBy(d => d.kind))
            {
                var accepted = new List<(EnemyDecision decision, CombatCommandTransition transition)>();
                foreach (var (_, decision) in group)
                {
                    var t = CombatCommandCalculator.AdvancePrepared(fair, decision, rules); // 데우기 겸 수락 거름
                    if (t.Accepted) accepted.Add((decision, t));
                }
                if (accepted.Count == 0) continue;
                foreach (var (_, t) in accepted) foreach (var e in t.Events) kinds[e.Kind] = kinds.TryGetValue(e.Kind, out var c) ? c + 1 : 1;
                (double ms, double kb) Measure(Action<(EnemyDecision decision, CombatCommandTransition transition)> work)
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    var watch = Stopwatch.StartNew();
                    for (int r = 0; r < Repeat; r++) foreach (var item in accepted) work(item);
                    int n = Repeat * accepted.Count;
                    return (watch.Elapsed.TotalMilliseconds / n, (GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0 / n);
                }
                var settle = Measure(x => CombatCommandCalculator.AdvancePrepared(fair, x.decision, rules));
                var rebuild = Measure(x => CombatCommandComposition.WithEvents(x.transition, x.transition.Events));
                var project = Measure(x => CombatCommandComposition.Project(x.transition));
                double avg = accepted.Average(x => x.transition.Events.Count);
                int max = accepted.Max(x => x.transition.Events.Count);
                Console.WriteLine($"{id,-4} {group.Key,-6} {accepted.Count,3} | {avg,6:F1} {max,3} | {settle.ms,6:F3} {settle.kb,6:F0} | {rebuild.ms,6:F3} {rebuild.kb,5:F1} | {project.ms,6:F3} {project.kb,5:F1}");
            }
        }
        Console.WriteLine("event kinds (all):");
        long sum = kinds.Values.Sum();
        foreach (var pair in kinds.OrderByDescending(p => p.Value))
            Console.WriteLine($"  {pair.Key,-22} {pair.Value,6} ({100.0 * pair.Value / sum:F1}%)");
        return 0;
    }

    static string Text(EnemyDecision d)
    {
        if (d.Kind == EnemyDecisionKind.EndEnemyPhase) return "End";
        string text = d.Kind + "#" + d.ActorId.Value;
        if (d.Path != null) text += " path " + string.Join(">", d.Path.Cells.Select(c => c.X + "," + c.Y));
        if (d.Kind == EnemyDecisionKind.Attack)
            text += " aim " + d.Aim.Kind + (d.Aim.Cell.HasValue ? "@" + d.Aim.Cell.Value.X + "," + d.Aim.Cell.Value.Y : "") + "/" + d.Aim.Direction;
        if (!d.TauntSourceId.IsEmpty) text += " taunt " + d.TauntSourceId.Value;
        return text;
    }

    static CombatCommandInput Consistent(string id, int seed)
    {
        var input = EnemyAiBenchmarkFixtures.Build(id, seed);
        var main = input.Characters.Single(c => c.OwnershipRole == ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster.CharacterOwnershipRole.Main);
        return input.WithWorld(input.State, input.Characters, input.Main.With(currentHealth: main.Health.CurrentHealth,
            persistentMaxHealth: main.Health.MaxHealth, persistentAttack: main.Stats.AttackPower), input.SoulCounts, input.Souls, input.EnvironmentBindings);
    }

    /// <summary>
    /// 새 룰 tac의 연기 시험(LLMTest/docs/2026-12-08-tac-core-port-design.md §11.1). 판 · 씨앗 · 종류(Tactical · TacticalReckless · TacticalCautious)마다
    /// 적 턴 전체를 게임처럼(결정마다 새 세션, 같은 옆 캐시, 받아들인 결정을 정산해 다음 판으로) 돌려 한 줄씩 적는다:
    /// 결정 수, 거절 수, 지금 AI로 넘긴 수(CapHits), 결정 하나의 시간(최대 · 평균, ms), 세션 한 걸음의 최대 시간, 행동 목록(대괄호는 결정을 낸 방식).
    /// 판마다 먼저 새 룰의 벽 가림 판정(TacBoard.Blocks)이 게임의 공격 가림(AttackOcclusionResolver.FindBlock)과 같은 답을 내는지 벽 둘레의 칸 짝으로 견준다.
    /// records에 파일 경로를 주면 결정마다의 결정 직전 판과 결정 기록(설계 FP13의 JSON)을 한 줄씩 적는다.
    /// turns가 2 이상이면 적 턴을 그만큼 잇는다: 적 턴이 끝나면 플레이어가 아무것도 하지 않고 턴을 넘긴다(계획 AI의 턴 넘기기 함수를 쓴다).
    /// 턴이 바뀔 때 턴 상태가 비워지고 대치 수가 이어지는지 보는 데 쓴다. 맨 앞에서 전투별 기억(TacBattles)의 규칙을 따로 확인한다.
    /// 예외 · 거절 · 넘김 · 벽 판정 어긋남 · 기억 규칙 어긋남이 있으면 종료 값이 0이 아니다.
    /// 환경 변수 RESEARCH_TAC_HAZARD=0이면 새 룰의 기믹 읽기를 끈다(설계 문서 §12 GH6. 기믹 읽기를 넣기 전과 같은 결정).
    /// </summary>
    static int Tac(string[] ids, int[] seeds, string records, int turns)
    {
        ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyTactical.TacValues.ReadHazards =
            Environment.GetEnvironmentVariable("RESEARCH_TAC_HAZARD") != "0";
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var kinds = new[] { EnemyDecisionModel.Tactical, EnemyDecisionModel.TacticalReckless, EnemyDecisionModel.TacticalCautious };
        var lines = records == null ? null : new List<string>();
        int problems = TacMemoryCheck();
        Console.WriteLine("fixture seed kind | decisions rejects fallbacks | decision ms max mean | step ms max | wall pairs blocked differ | replay | actions");
        foreach (var id in ids)
            foreach (var seed in seeds)
            {
                CombatCommandInput input;
                int pairs, blocked, differ;
                try
                {
                    input = id == "MIX" ? TacMixBoard(seed, false) : id == "TER" ? TacMixBoard(seed, true)
                        : id == "STL" ? TacStallBoard(seed) : Consistent(id, seed);
                    (pairs, blocked, differ) = TacWallCheck(input);
                }
                catch (Exception e)
                {
                    problems++;
                    Console.WriteLine($"{id,-4} {seed,3} | BOARD ERROR {e.GetType().Name}: {e.Message}");
                    continue;
                }
                problems += differ;
                foreach (var kind in kinds)
                {
                    TacBattles.Forget();
                    var settings = new EnemyDecisionSettings(decisionModel: kind);
                    var cache = new EnemyDecisionSideCache();
                    var board = input;
                    int decisions = 0, rejects = 0, fallbacks = 0;
                    double maxStep = 0;
                    var times = new List<double>();
                    var actions = new List<string>();
                    string failure = null;
                    int turn = 1;
                    var simulator = new PlannerSimulator(rules);
                    try
                    {
                        for (int guard = 0; guard < 128 * turns; guard++)
                        {
                            var diagnostics = new EnemyDecisionDiagnostics();
                            var watch = Stopwatch.StartNew();
                            using var session = new EnemyDecisionSession(board, rules, settings, diagnostics, cache);
                            CombatCommandTransition transition;
                            while (true)
                            {
                                while (!session.IsReady)
                                {
                                    long before = watch.ElapsedTicks;
                                    session.Step();
                                    maxStep = Math.Max(maxStep, (watch.ElapsedTicks - before) * 1000.0 / Stopwatch.Frequency);
                                }
                                transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
                                if (transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                                rejects++;
                                actions.Add("REJECTED " + Text(session.Decision) + " (" + transition.Reason + ")");
                                session.RejectSelected();
                            }
                            times.Add(watch.Elapsed.TotalMilliseconds);
                            decisions++;
                            fallbacks += diagnostics.CapHits;
                            var tac = cache.TacTurn;
                            actions.Add(Text(session.Decision) + " [" + (tac?.How ?? "?") + "]");
                            if (tac?.Failure != null) failure = tac.Failure;
                            lines?.Add($"{{\"fixture\":\"{id}\",\"seed\":{seed},\"kind\":\"{kind}\",\"turn\":{turn},\"ordinal\":{decisions}," +
                                $"\"decision\":\"{Text(session.Decision)}\",\"board\":{TacBoardJson(board)},\"tac\":{tac?.Record ?? "null"}}}");
                            if (!transition.Accepted)
                            {
                                actions.Add("REJECTED-END (" + transition.Reason + ")");
                                problems++;
                                break;
                            }
                            if (transition.Outcome.IsStageEnded) break;
                            if (session.Decision.Kind != EnemyDecisionKind.EndEnemyPhase)
                            {
                                board = CombatCommandComposition.Project(transition);
                                continue;
                            }
                            if (turn >= turns) break;
                            // 다음 적 턴으로: 적 턴 끝 → 플레이어 턴 시작 → 플레이어가 그대로 턴 종료 → 적 턴 시작.
                            var player = PlannerReply.TurnToPlayer(new PlannerState(board, StageOutcome.InProgress), simulator, (uint)seed);
                            var enemy = player == null || player.IsEnded ? player : PlannerReply.TurnToEnemy(
                                PlannerBoard.Rebuild(player.Input, CombatProcessingKind.Command, CombatCommandKind.EndPlayerTurn), simulator, (uint)seed);
                            if (enemy == null || enemy.IsEnded)
                            {
                                actions.Add(enemy == null ? "TURN-PASS-REJECTED" : "STAGE-ENDED");
                                if (enemy == null) problems++;
                                break;
                            }
                            board = enemy.Input;
                            turn++;
                            actions.Add("|");
                        }
                    }
                    catch (Exception e)
                    {
                        problems++;
                        failure = e.GetType().Name + ": " + e.Message;
                        Console.WriteLine(e.StackTrace?.Split('\n').Take(12).Aggregate((a, b) => a + "\n" + b));
                    }
                    if (rejects > 0 || fallbacks > 0) problems++;
                    // 준비 취소 흉내: 결정마다 세션을 한 번 준비만 하고 버린 뒤 다시 열어도 같은 턴이 나와야 한다(턴 상태 되돌리기).
                    string replay;
                    try
                    {
                        replay = TacTurnActions(input, kind, false).SequenceEqual(TacTurnActions(input, kind, true)) ? "same" : "DIFF";
                    }
                    catch (Exception e)
                    {
                        replay = "ERROR " + e.GetType().Name + ": " + e.Message;
                    }
                    if (replay != "same") problems++;
                    Console.WriteLine($"{id,-4} {seed,3} {kind,-16} | {decisions,3} {rejects,3} {fallbacks,3} | " +
                        $"{(times.Count > 0 ? times.Max() : 0),7:F1} {(times.Count > 0 ? times.Average() : 0),7:F1} | {maxStep,7:F1} | " +
                        $"{pairs,6} {blocked,6} {differ,3} | {replay} | {string.Join("  ", actions)}");
                    if (failure != null) Console.WriteLine("     failure: " + failure);
                }
            }
        if (lines != null) System.IO.File.WriteAllText(records, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));
        Console.WriteLine(problems == 0 ? "tac smoke: no problems" : $"tac smoke: {problems} problem(s)");
        return problems;
    }

    /// <summary>
    /// 새 룰로 적 턴 하나를 게임처럼 돌린 행동 목록. ghost면 결정마다 세션을 한 번 준비만 하고 버린 뒤(게임의 준비 취소) 다시 연다.
    /// 버린 세션이 미리 고친 턴 상태를 다음 세션이 되돌려야 두 목록이 같다.
    /// </summary>
    static List<string> TacTurnActions(CombatCommandInput input, EnemyDecisionModel kind, bool ghost)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var settings = new EnemyDecisionSettings(decisionModel: kind);
        TacBattles.Forget();
        var cache = new EnemyDecisionSideCache();
        var board = input;
        var actions = new List<string>();
        for (int guard = 0; guard < 128; guard++)
        {
            if (ghost)
            {
                using var dropped = new EnemyDecisionSession(board, rules, settings, new EnemyDecisionDiagnostics(), cache);
                while (!dropped.IsReady) dropped.Step();
            }
            using var session = new EnemyDecisionSession(board, rules, settings, new EnemyDecisionDiagnostics(), cache);
            while (!session.IsReady) session.Step();
            var transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
            actions.Add(Text(session.Decision) + " [" + (cache.TacTurn?.How ?? "?") + "] " + (cache.TacTurn?.Record ?? "null"));
            if (!transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase || transition.Outcome.IsStageEnded) break;
            board = CombatCommandComposition.Project(transition);
        }
        return actions;
    }

    // ---------------------------------------------------------------- 새 룰 위의 LLM 고르는 층 (tacllm)
    /// <summary>tacllm 모드의 판 하나를 돈 결과.</summary>
    sealed class TacLlmResult
    {
        public List<string> Actions = new List<string>();
        public List<string> Lines = new List<string>();
        public SortedDictionary<string, int> Picks = new SortedDictionary<string, int>();
        public int Decisions, Rejects, Fallbacks, Requests, Cached, Calls, Waits;
        // 고르는 층을 지난 결정을 받는 자리(TacOracle.Decided)가 불린 수, 그 글자의 꼴이 틀린 수, 결정 기록에 남은 고르는 층의 줄 수.
        public int Decided, DecidedBad, PickCount;
        public bool WaitingLeft, Abandoned;
        public string Failure;
    }

    /// <summary>
    /// 새 룰 위의 LLM 고르는 층 확인(LLMTest/docs/2026-12-09-tac-llm-unity-design.md §5 U0~U3의 하네스 몫). LLM은 쓰지 않는다.
    /// 먼저 글자를 본다: 지시문 상수가 파일 · 고정한 SHA256과 같은가, 답의 형식과 답 읽기가 시뮬레이터와 같은가(tac_llm_cases.json).
    /// 그다음 판 · 씨앗마다
    ///   ① 묻는 길을 비우고 LLM 두 종류로 돌려 행동이 Tactical과 모두 같은지 본다(U1의 하네스 판),
    ///   ② 가짜 묻는 길(TacFakeOracle)로 판을 끝까지 돌려 채택 · 불일치 · 오류 · 시간 초과 · 그만 묻기를 센다,
    ///   ③ 준비 취소 흉내(같은 판에서 세션을 두 번 연다)로 같은 화면을 한 번만 묻는지 본다,
    ///   ④ 늦게 답하는 가짜로 기다림 표시가 켜졌다 꺼지는지, 기다리던 세션을 버리고 다시 열어도 새로 묻지 않는지 본다.
    /// records에 파일 경로를 주면 결정마다의 판과 결정 기록(고르는 층의 칸과 화면 글자 포함)을 한 줄씩 적는다. 시뮬레이터와 견주는 데 쓴다
    /// (python LLMTest/tools/core_tac_harness.py 기록 파일). 문제 수가 종료 값이다.
    /// </summary>
    static int TacLlm(string[] ids, int[] seeds, string records, int turns)
    {
        TacValues.ReadHazards = Environment.GetEnvironmentVariable("RESEARCH_TAC_HAZARD") != "0";
        int problems = TacLlmTextCheck();
        var lines = records == null ? null : new List<string>();
        var totals = new SortedDictionary<string, int>();
        var kinds = new[] { EnemyDecisionModel.TacticalLlmReckless, EnemyDecisionModel.TacticalLlmCautious };
        // (종류, 가짜 묻는 길). slow:… 는 그 규칙으로 3ms 뒤에 답한다. silent는 답이 없어 시간 초과(20ms로 줄여 둔다)로 간다.
        var plan = new[]
        {
            (EnemyDecisionModel.TacticalLlmReckless, "boldest"), (EnemyDecisionModel.TacticalLlmCautious, "safest"),
            (EnemyDecisionModel.TacticalLlmReckless, "first"), (EnemyDecisionModel.TacticalLlmCautious, "garbage"),
            (EnemyDecisionModel.TacticalLlmReckless, "refuse"), (EnemyDecisionModel.TacticalLlmCautious, "silent"),
            (EnemyDecisionModel.TacticalLlmReckless, "mixed"), (EnemyDecisionModel.TacticalLlmCautious, "mixed"),
            (EnemyDecisionModel.TacticalLlmReckless, "slow:boldest")
        };
        bool screens = TacPicker.RecordScreen;
        int timeout = TacOracle.TimeoutMilliseconds, firstTimeout = TacOracle.FirstTimeoutMilliseconds;
        int notices = 0;
        var notice = TacOracle.Notice;
        TacOracle.Notice = _ => notices++;
        TacPicker.RecordScreen = true;
        Console.WriteLine("fixture seed kind fake | decisions rejects fallbacks | calls requests cached waits | picks");
        try
        {
            foreach (var id in ids)
                foreach (var seed in seeds)
                {
                    CombatCommandInput input;
                    try
                    {
                        input = id == "MIX" ? TacMixBoard(seed, false) : id == "TER" ? TacMixBoard(seed, true)
                            : id == "STL" ? TacStallBoard(seed) : Consistent(id, seed);
                    }
                    catch (Exception e)
                    {
                        problems++;
                        Console.WriteLine($"{id,-4} {seed,3} | BOARD ERROR {e.GetType().Name}: {e.Message}");
                        continue;
                    }
                    void Report(string kind, string fake, TacLlmResult run, string note)
                    {
                        if (run.Failure != null || run.Rejects > 0 || run.Fallbacks > 0 || run.WaitingLeft) problems++;
                        // 고르는 층을 지난 결정마다 받는 자리가 한 번씩 불렸고(기록의 줄 수와 같다) 글자의 꼴이 맞아야 한다.
                        if (run.Decided != run.PickCount || run.DecidedBad > 0)
                        {
                            problems++;
                            Console.WriteLine($"     Decided {run.Decided} (bad {run.DecidedBad}) but the records hold {run.PickCount} picks.");
                        }
                        totals["decided"] = (totals.TryGetValue("decided", out int d) ? d : 0) + run.Decided;
                        foreach (var pair in run.Picks) totals[pair.Key] = totals.TryGetValue(pair.Key, out int n) ? n + pair.Value : pair.Value;
                        totals["waits"] = (totals.TryGetValue("waits", out int w) ? w : 0) + run.Waits;
                        totals["cached"] = (totals.TryGetValue("cached", out int c) ? c : 0) + run.Cached;
                        Console.WriteLine($"{id,-4} {seed,3} {kind,-19} {fake,-12} | {run.Decisions,3} {run.Rejects,2} {run.Fallbacks,2} | " +
                            $"{run.Calls,3} {run.Requests,3} {run.Cached,3} {run.Waits,4} | " +
                            string.Join(" ", run.Picks.Select(p => p.Key + "=" + p.Value)) + (note == null ? "" : " | " + note));
                        if (run.Failure != null) Console.WriteLine("     failure: " + run.Failure);
                        if (run.WaitingLeft) Console.WriteLine("     기다림 표시가 켜진 채 결정이 끝났습니다.");
                        lines?.AddRange(run.Lines);
                    }

                    // ① 묻는 길이 비면 Tactical과 같다.
                    var rule = TacLlmRun(id, seed, input, EnemyDecisionModel.Tactical, null, turns);
                    foreach (var kind in kinds)
                    {
                        var empty = TacLlmRun(id, seed, input, kind, null, turns);
                        bool same = rule.Actions.SequenceEqual(empty.Actions) && empty.Calls == 0;
                        if (!same) problems++;
                        Report(kind.ToString(), "(none)", empty, same ? "same as Tactical" : "DIFFERS FROM Tactical");
                    }
                    // ② 가짜 묻는 길.
                    foreach (var (kind, fake) in plan)
                    {
                        bool silent = fake == "silent";
                        TacOracle.TimeoutMilliseconds = silent ? 20 : timeout;
                        TacOracle.FirstTimeoutMilliseconds = silent ? 20 : firstTimeout;
                        var run = TacLlmRun(id, seed, input, kind, fake, turns);
                        string note = null;
                        // ③ 준비 취소 흉내: 같은 판에서 세션을 두 번 열어도 행동이 같고, 같은 화면을 다시 묻지 않는다(읽을 수 있었던 답만 기억한다).
                        if (fake == "boldest" || fake == "safest")
                        {
                            var ghost = TacLlmRun(id, seed, input, kind, fake, turns, ghost: true);
                            // 버린 세션이 물은 것을 다시 연 세션이 기억해 둔 답으로 받는다: 묻는 수는 그대로이고, 다시 연 세션은 새로 묻지 않는다
                            // (한 번만 연 실행에서 새로 물은 것과 기억해 둔 답을 쓴 것 모두가 기억해 둔 답으로 온다).
                            bool same = run.Actions.SequenceEqual(ghost.Actions) && ghost.Calls == run.Calls &&
                                ghost.Requests == 0 && ghost.Cached == run.Requests + run.Cached;
                            if (!same) problems++;
                            totals["cached"] = (totals.TryGetValue("cached", out int known) ? known : 0) + ghost.Cached;
                            note = same ? $"replay same, calls {ghost.Calls}, cached {ghost.Cached}"
                                : $"REPLAY DIFF (calls {run.Calls} → {ghost.Calls}, requests {ghost.Requests}, cached {ghost.Cached})";
                            // 결정을 받는 쪽(Unity의 겹쳐 그리기 · 기록)이 예외를 내도 결정은 그대로여야 한다.
                            var thrown = TacLlmRun(id, seed, input, kind, fake, turns, throwing: true);
                            bool swallowed = run.Actions.SequenceEqual(thrown.Actions) && thrown.Failure == null && thrown.Fallbacks == 0 &&
                                thrown.Decided == thrown.PickCount;
                            if (!swallowed) problems++;
                            else totals["listener threw"] = (totals.TryGetValue("listener threw", out int t) ? t : 0) + thrown.Decided;
                            note += swallowed ? ", listener exception swallowed" : ", LISTENER EXCEPTION CHANGED THE RUN";
                        }
                        // ④ 기다리던 세션을 버리고 같은 판에서 다시 열어도 걸려 있던 요청을 이어 본다(새로 묻지 않는다).
                        if (fake.StartsWith("slow:"))
                        {
                            var again = TacLlmRun(id, seed, input, kind, fake, turns, abandon: true);
                            bool same = run.Actions.SequenceEqual(again.Actions) && again.Calls == run.Calls;
                            if (!same) problems++;
                            if (again.Abandoned) totals["abandoned"] = (totals.TryGetValue("abandoned", out int a) ? a : 0) + 1;
                            note = (same ? "abandon same" : $"ABANDON DIFF (calls {run.Calls} → {again.Calls})") + (again.Abandoned ? "" : ", no wait to abandon");
                        }
                        Report(kind.ToString(), fake, run, note);
                    }
                    TacOracle.TimeoutMilliseconds = timeout;
                    TacOracle.FirstTimeoutMilliseconds = firstTimeout;
                }
        }
        finally
        {
            TacOracle.Ask = null;
            TacOracle.Notice = notice;
            TacOracle.TimeoutMilliseconds = timeout;
            TacOracle.FirstTimeoutMilliseconds = firstTimeout;
            TacPicker.RecordScreen = screens;
            TacBattles.Forget();
        }
        if (lines != null) System.IO.File.WriteAllText(records, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));
        Console.WriteLine("totals: " + string.Join(" ", totals.Select(p => p.Key + "=" + p.Value)) + $" notices={notices}");
        // 모든 길을 한 번 이상 지났는가: 채택, 불일치, 못 읽은 답, 요청 오류, 시간 초과, 오류가 이어져 그만 묻기, 기다림, 기억해 둔 답, 버린 세션.
        foreach (string need in new[] { "adopted", "disagree", "single", "error:parse", "error:request", "error:timeout", "skip:errors",
                     "skip:no_oracle", "waits", "cached", "abandoned", "decided", "listener threw" })
            if (!totals.TryGetValue(need, out int count) || count == 0)
            {
                problems++;
                Console.WriteLine("never passed: " + need);
            }
        if (notices == 0)
        {
            problems++;
            Console.WriteLine("never passed: notice");
        }
        Console.WriteLine(problems == 0 ? "tac llm: no problems" : $"tac llm: {problems} problem(s)");
        return problems;
    }

    /// <summary>
    /// 가짜 묻는 길로 판 하나를 게임처럼(결정마다 새 세션, 같은 옆 캐시) 끝까지 돈다. fake가 null이면 묻는 길을 비운다.
    /// ghost면 결정마다 세션을 한 번 준비만 하고 버린 뒤 다시 연다. abandon이면 처음으로 기다리게 된 세션을 그 자리에서 버리고 다시 연다.
    /// 세션이 기다리는 동안에는 1ms 쉬고 다시 본다(게임이 프레임을 넘기는 것과 같다).
    /// </summary>
    static TacLlmResult TacLlmRun(string id, int seed, CombatCommandInput input, EnemyDecisionModel kind, string fake, int turns,
        bool ghost = false, bool abandon = false, bool throwing = false)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var result = new TacLlmResult();
        TacBattles.Forget();
        Func<string, string, string, TacOracleTicket> inner = fake == null ? null
            : fake.StartsWith("slow:") ? TacSlowOracle(fake.Substring(5), 3) : TacFakeOracle.Of(fake);
        TacOracle.Ask = inner == null ? null : (system, user, schema) =>
        {
            result.Calls++;
            return inner(system, user, schema);
        };
        // 고르는 층을 지난 결정을 받는 자리: 불린 수를 세고 글자의 꼴을 본다. throwing이면 받는 쪽이 예외를 낸다(Core가 삼켜야 한다).
        TacOracle.Decided = json =>
        {
            result.Decided++;
            try
            {
                using var parsed = System.Text.Json.JsonDocument.Parse(json);
                var root = parsed.RootElement;
                string action = root.GetProperty("action").GetString();
                string how = root.GetProperty("pick").GetProperty("how").GetString();
                bool known = root.GetProperty("name").GetString().StartsWith("Unit_") &&
                    (root.GetProperty("llm").GetString() == "reckless" || root.GetProperty("llm").GetString() == "cautious") &&
                    (action == "wait" || action == "attack" || action == "move" || action == "move_attack") &&
                    (root.GetProperty("picked").ValueKind == System.Text.Json.JsonValueKind.True ||
                     root.GetProperty("picked").ValueKind == System.Text.Json.JsonValueKind.False) &&
                    (how == "single" || how == "adopted" || how == "disagree" || how == "error" || how == "skip");
                // 룰과 다른 수를 뒀다고 알리는 것은 채택됐거나 묶음이 하나일 때뿐이어야 한다(나머지는 룰의 선택이다).
                if (root.GetProperty("picked").GetBoolean() && how != "adopted") known = false;
                if (!known) result.DecidedBad++;
            }
            catch (Exception)
            {
                result.DecidedBad++;
            }
            if (throwing) throw new InvalidOperationException("받는 쪽의 예외(확인용)");
        };
        var settings = new EnemyDecisionSettings(decisionModel: kind);
        var cache = new EnemyDecisionSideCache();
        var board = input;
        var simulator = new PlannerSimulator(rules);
        int turn = 1;
        void Ready(EnemyDecisionSession session)
        {
            while (!session.IsReady)
            {
                session.Step();
                if (!session.IsWaiting) continue;
                result.Waits++;
                System.Threading.Thread.Sleep(1);
            }
        }
        try
        {
            for (int guard = 0; guard < 128 * turns; guard++)
            {
                if (ghost)
                {
                    using var dropped = new EnemyDecisionSession(board, rules, settings, new EnemyDecisionDiagnostics(), cache);
                    Ready(dropped);
                }
                if (abandon && !result.Abandoned)
                {
                    // 기다리게 될 때까지만 돌리고 버린다. 버리면 기다림 표시가 꺼져야 한다.
                    var dropped = new EnemyDecisionSession(board, rules, settings, new EnemyDecisionDiagnostics(), cache);
                    while (!dropped.IsReady && !dropped.IsWaiting) dropped.Step();
                    bool waited = dropped.IsWaiting;
                    dropped.Dispose();
                    if (waited)
                    {
                        result.Abandoned = true;
                        if (dropped.IsWaiting) result.WaitingLeft = true;
                    }
                }
                var diagnostics = new EnemyDecisionDiagnostics();
                using var session = new EnemyDecisionSession(board, rules, settings, diagnostics, cache);
                CombatCommandTransition transition;
                while (true)
                {
                    Ready(session);
                    transition = CombatCommandCalculator.AdvancePrepared(board, session.Decision, rules);
                    if (transition.Accepted || session.Decision.Kind == EnemyDecisionKind.EndEnemyPhase) break;
                    result.Rejects++;
                    session.RejectSelected();
                }
                if (session.IsWaiting) result.WaitingLeft = true;
                result.Decisions++;
                result.Fallbacks += diagnostics.CapHits;
                var tac = cache.TacTurn;
                result.Actions.Add(Text(session.Decision) + " [" + (tac?.How ?? "?") + "]");
                if (tac?.Failure != null) result.Failure = tac.Failure;
                if (tac?.Record != null) TacLlmCount(result, tac.Record);
                result.Lines.Add($"{{\"fixture\":\"{id}\",\"seed\":{seed},\"kind\":\"{kind}\",\"fake\":{(fake == null ? "null" : "\"" + fake + "\"")}," +
                    $"\"ghost\":{(ghost ? "true" : "false")},\"turn\":{turn},\"ordinal\":{result.Decisions}," +
                    $"\"decision\":\"{Text(session.Decision)}\",\"board\":{TacBoardJson(board)},\"tac\":{tac?.Record ?? "null"}}}");
                if (!transition.Accepted)
                {
                    result.Failure = "진영 종료가 거절됐습니다: " + transition.Reason;
                    break;
                }
                if (transition.Outcome.IsStageEnded) break;
                if (session.Decision.Kind != EnemyDecisionKind.EndEnemyPhase)
                {
                    board = CombatCommandComposition.Project(transition);
                    continue;
                }
                if (turn >= turns) break;
                var player = PlannerReply.TurnToPlayer(new PlannerState(board, StageOutcome.InProgress), simulator, (uint)seed);
                var enemy = player == null || player.IsEnded ? player : PlannerReply.TurnToEnemy(
                    PlannerBoard.Rebuild(player.Input, CombatProcessingKind.Command, CombatCommandKind.EndPlayerTurn), simulator, (uint)seed);
                if (enemy == null || enemy.IsEnded)
                {
                    if (enemy == null) result.Failure = "턴 넘기기가 거절됐습니다.";
                    break;
                }
                board = enemy.Input;
                turn++;
            }
        }
        catch (Exception e)
        {
            result.Failure = e.GetType().Name + ": " + e.Message;
            Console.WriteLine(e.StackTrace?.Split('\n').Take(12).Aggregate((a, b) => a + "\n" + b));
        }
        // ghost · abandon 실행의 줄은 견줌 기록에 넣지 않는다(같은 판의 되풀이다).
        if (ghost || abandon) result.Lines.Clear();
        TacOracle.Ask = null;
        TacOracle.Decided = null;
        return result;
    }

    /// <summary>결정 기록의 고르는 층 줄들을 센다: 어떻게(how), 건너뛴 까닭(skip:…), 오류 종류(error:…), 새로 물은 수, 기억해 둔 답을 쓴 수.</summary>
    static void TacLlmCount(TacLlmResult result, string record)
    {
        using var parsed = System.Text.Json.JsonDocument.Parse(record);
        if (!parsed.RootElement.TryGetProperty("picks", out var picks)) return;
        void Add(string key) => result.Picks[key] = result.Picks.TryGetValue(key, out int n) ? n + 1 : 1;
        foreach (var pick in picks.EnumerateArray())
        {
            string how = pick.GetProperty("how").GetString();
            if (how == "skip") Add("skip:" + pick.GetProperty("skip").GetString());
            else if (how == "error") Add("error:" + pick.GetProperty("error").GetString());
            else Add(how);
            result.PickCount++;
            result.Requests += pick.GetProperty("requests").GetInt32();
            result.Cached += pick.GetProperty("cached").GetInt32();
        }
    }

    /// <summary>늦게 답하는 가짜 묻는 길: 그 규칙의 답을 delay ms 뒤에 다른 스레드에서 채운다. 기다림 표시를 지나게 하는 데 쓴다.</summary>
    static Func<string, string, string, TacOracleTicket> TacSlowOracle(string rule, int delay) => (system, user, schema) =>
    {
        var ticket = new TacOracleTicket();
        string content = TacFakeOracle.Answer(rule, user, schema);
        System.Threading.Tasks.Task.Delay(delay).ContinueWith(_ => ticket.Complete(content, delay));
        return ticket;
    };

    /// <summary>
    /// 글자 확인. 지시문 상수의 SHA256이 고정한 값 · 지시문 파일과 같은가, 답의 형식(JSON 스키마) 글자와 답 읽기의 판정이 시뮬레이터와 같은가.
    /// 기대값은 시뮬레이터의 함수로 만든 LLMTest/core_port/harness/tac_llm_cases.json이다(저장소 시험 test_core_tac_llm.py가 같은 파일을 시뮬레이터와 견준다).
    /// 저장소 루트에서 돌려야 파일을 찾는다. 어긋난 수를 돌려준다.
    /// </summary>
    static int TacLlmTextCheck()
    {
        int wrong = 0;
        void Expect(bool ok, string what)
        {
            if (ok) return;
            wrong++;
            Console.WriteLine("text check FAILED: " + what);
        }
        string Sha(byte[] bytes) => string.Concat(System.Security.Cryptography.SHA256.HashData(bytes).Select(b => b.ToString("x2")));
        foreach (var (name, text, pinned, file) in new[]
                 {
                     ("reckless", TacPrompts.Reckless, TacPrompts.RecklessSha256, TacPrompts.RecklessFile),
                     ("cautious", TacPrompts.Cautious, TacPrompts.CautiousSha256, TacPrompts.CautiousFile)
                 })
        {
            Expect(Sha(System.Text.Encoding.UTF8.GetBytes(text)) == pinned, $"prompt {name}: constant differs from the pinned SHA256");
            Expect(TacPicker.PromptOf(name) == text, $"prompt {name}: PromptOf");
            string path = System.IO.Path.Combine("LLMTest", "prompts", file);
            if (!System.IO.File.Exists(path)) Expect(false, $"prompt {name}: file not found ({path}). Run from the repository root.");
            else Expect(Sha(System.IO.File.ReadAllBytes(path)) == pinned, $"prompt {name}: file differs from the pinned SHA256");
        }
        Expect(TacPicker.PersonaOf(EnemyDecisionModel.TacticalLlmReckless) == "reckless" &&
            TacPicker.PersonaOf(EnemyDecisionModel.TacticalLlmCautious) == "cautious" &&
            TacPicker.PersonaOf(EnemyDecisionModel.Tactical) == null, "PersonaOf");
        Expect(TacPersona.Of(EnemyDecisionModel.TacticalLlmReckless) == TacPersona.None &&
            TacPersona.Of(EnemyDecisionModel.TacticalLlmCautious) == TacPersona.None, "the rule under the layer must be the base row");

        string casesPath = System.IO.Path.Combine("LLMTest", "core_port", "harness", "tac_llm_cases.json");
        if (!System.IO.File.Exists(casesPath))
        {
            Expect(false, $"cases file not found ({casesPath}). Run from the repository root.");
            return wrong;
        }
        using var cases = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(casesPath));
        int schemas = 0, answers = 0, fakes = 0;
        foreach (var item in cases.RootElement.GetProperty("schemas").EnumerateArray())
        {
            schemas++;
            var aliases = TacScreen.Aliases(item.GetProperty("count").GetInt32());
            string mine = TacScreen.Schema(aliases, item.GetProperty("reason").GetBoolean());
            Expect(mine == item.GetProperty("text").GetString(), $"schema {aliases.Length}/{item.GetProperty("reason")}: {mine}");
        }
        foreach (var item in cases.RootElement.GetProperty("answers").EnumerateArray())
        {
            answers++;
            string raw = item.GetProperty("raw").ValueKind == System.Text.Json.JsonValueKind.Null ? null : item.GetProperty("raw").GetString();
            var aliases = item.GetProperty("aliases").EnumerateArray().Select(a => a.GetString()).ToArray();
            string kind = TacPicker.ReadAnswer(raw, aliases, out long[] scores, out string choice, out _);
            string wantChoice = item.GetProperty("choice").ValueKind == System.Text.Json.JsonValueKind.Null ? null : item.GetProperty("choice").GetString();
            long[] wantScores = item.GetProperty("scores").ValueKind == System.Text.Json.JsonValueKind.Null ? null
                : item.GetProperty("scores").EnumerateArray().Select(s => s.GetInt64()).ToArray();
            bool sameScores = scores == null ? wantScores == null : wantScores != null && scores.SequenceEqual(wantScores);
            Expect(kind == item.GetProperty("kind").GetString() && choice == wantChoice && sameScores,
                $"answer {raw ?? "(null)"}: kind '{kind}' choice '{choice}' (expected '{item.GetProperty("kind").GetString()}' '{wantChoice}')");
        }
        foreach (var item in cases.RootElement.GetProperty("fakes").EnumerateArray())
        {
            fakes++;
            string mine = TacFakeOracle.Answer(item.GetProperty("rule").GetString(), item.GetProperty("user").GetString(),
                item.GetProperty("schema").GetString());
            Expect(mine == item.GetProperty("content").GetString(),
                $"fake {item.GetProperty("rule").GetString()} on {item.GetProperty("name").GetString()}: {mine} (expected {item.GetProperty("content").GetString()})");
        }
        // 화면의 유닛 이름: 유닛 키마다 시뮬레이터가 적는 이름(유닛 에셋의 파일 이름)과 같은가(설계 문서 §9.3 · §9.4).
        int names = 0;
        foreach (var item in cases.RootElement.GetProperty("names").EnumerateArray())
        {
            names++;
            string keyName = item.GetProperty("key").GetString();
            if (!Enum.TryParse(keyName, out EntityKey key)) Expect(false, $"unit name {keyName}: no such EntityKey");
            else Expect(TacScreen.NameOf(key) == item.GetProperty("name").GetString(),
                $"unit name {keyName}: {TacScreen.NameOf(key)} (expected {item.GetProperty("name").GetString()})");
        }
        Console.WriteLine(wrong == 0
            ? $"tac llm text check: ok (prompts 2, schemas {schemas}, answers {answers}, fake answers {fakes}, unit names {names})"
            : $"tac llm text check: {wrong} wrong");
        return wrong;
    }

    /// <summary>
    /// 전투별 기억(TacBattles, 설계 FP7)의 규칙을 확인한다: 첫 적 턴은 대치 수 0, 칠 수 있었는데 아무도 치지 않은 턴 뒤에는 +1,
    /// 누가 쳤으면 0, 같은 진영 턴이 보관 칸 없이 이어지면 그대로, 같은 순번인데 보관 칸이 다르면 새 전투, 순번이 뒤로 가면 새 전투.
    /// 어긋난 수를 돌려준다.
    /// </summary>
    static int TacMemoryCheck()
    {
        var input = Consistent("N5", 1);
        CombatCommandInput At(long sequence) => input.WithWorld(input.State.With(turn: new CombatTurnFacts(StagePhase.Combat,
            CombatControllerPhase.Enemy, sequence, input.State.Turn.CompletedPlayerTurnCount)), input.Characters, input.Main,
            input.SoulCounts, input.Souls, input.EnvironmentBindings);
        int wrong = 0;
        void Expect(string name, TacTurn turn, int stall, bool could, bool struck)
        {
            if (turn.Stall == stall && turn.Could == could && turn.Struck == struck) return;
            wrong++;
            Console.WriteLine($"memory check FAILED at {name}: stall {turn.Stall} could {turn.Could} struck {turn.Struck} (expected {stall} {could} {struck})");
        }
        TacBattles.Forget();
        var first = new EnemyDecisionSideCache();
        var a = TacBattles.Begin(At(2), first);
        Expect("first turn", a, 0, false, false);
        a.Could = true;
        TacBattles.Remember(a);
        var b = TacBattles.Begin(At(4), new EnemyDecisionSideCache());
        Expect("after a turn that could strike but did not", b, 1, false, false);
        b.Could = true;
        TacBattles.Remember(b);
        var c = TacBattles.Begin(At(6), first);
        Expect("second stalled turn (same cache object, as the dump test does)", c, 2, false, false);
        Expect("same turn again without a cache", TacBattles.Begin(At(6), null), 2, false, false);
        c.Could = true;
        c.Struck = true;
        TacBattles.Remember(c);
        Expect("same turn again without a cache, flags kept", TacBattles.Begin(At(6), null), 2, true, true);
        var d = TacBattles.Begin(At(8), new EnemyDecisionSideCache());
        Expect("after a turn where someone struck", d, 0, false, false);
        d.Could = true;
        TacBattles.Remember(d);
        Expect("same sequence with another cache = another battle", TacBattles.Begin(At(8), new EnemyDecisionSideCache()), 0, false, false);
        var e = TacBattles.Begin(At(10), new EnemyDecisionSideCache());
        Expect("next turn of the new battle", e, 0, false, false);
        e.Could = true;
        TacBattles.Remember(e);
        Expect("sequence went backwards = another battle", TacBattles.Begin(At(2), new EnemyDecisionSideCache()), 0, false, false);
        TacBattles.Forget();
        Console.WriteLine(wrong == 0 ? "tac memory check: ok" : $"tac memory check: {wrong} wrong");
        return wrong;
    }

    /// <summary>
    /// 결정 직전 판을 JSON으로 적는다(연기 시험의 기록 파일용): 판 크기, 벽 칸, 구조물, 필드에 산 유닛의 수치 · 지정 방식 · 상태.
    /// 시뮬레이터의 tac을 같은 판에 세워 결정을 견주는 데 쓴다(시험 판은 에셋이 없어 유닛 정의를 여기서 함께 적는다).
    /// </summary>
    static string TacBoardJson(CombatCommandInput input)
    {
        var state = input.State;
        string Cell(CellCoord c) => $"[{c.X},{c.Y}]";
        string Flag(bool value) => value ? "true" : "false";
        var units = input.Characters.Where(TacBoard.OnField).OrderBy(c => c.EntityId.Value).Select(c =>
        {
            var profile = CombatCommandCalculator.RequiredProfile(input, c);
            var method = profile.Method;
            return $"{{\"id\":{c.EntityId.Value},\"key\":\"{c.CharacterKey}\",\"owner\":\"{c.Owner}\",\"main\":{Flag(TacBoard.IsMain(c))}," +
                $"\"cell\":{Cell(c.Anchor.Value)},\"cells\":{c.OccupiedCells.Count},\"hp\":{c.Health.CurrentHealth},\"maxHp\":{c.Health.MaxHealth}," +
                $"\"attack\":{c.Stats.AttackPower},\"defense\":{c.Stats.PhysicalDefense},\"move\":{c.Stats.MoveRange},\"range\":{c.Stats.AppointRange}," +
                $"\"use\":\"{c.ActionUse}\",\"category\":{(int)c.Stats.Category.Key},\"leap\":{Flag(TacBoard.HasLeap(c))}," +
                $"\"bind\":{Flag(CombatActionAdmission.IsMovementRestricted(c))},\"disarm\":{Flag(CombatActionAdmission.IsAttackRestricted(c))}," +
                $"\"canAttack\":{Flag(profile.Definition.Behavior.CanBasicAttack)},\"canMove\":{Flag(profile.Definition.Behavior.CanMoveVoluntarily)}," +
                $"\"shape\":{(int)method.Shape},\"choice\":{(int)method.ChoiceMode},\"splash\":{(int)method.Splash},\"splashPercent\":{method.SplashPercent}," +
                $"\"angle\":{(int)method.ChoiceAngle},\"delivery\":{(int)profile.Occlusion.Delivery},\"propagation\":{(int)profile.Occlusion.Propagation}," +
                $"\"traits\":[{string.Join(",", c.Stats.TraitStatuses.ToArray().Select(t => "\"" + t.Key + "\""))}]}}";
        });
        var walls = state.Environment.Tiles.OfType<StaticTerrainFact>().Where(t => t.Active && t.Kind == StaticTerrainKind.Wall).Select(t => Cell(t.Cell));
        var terrain = state.Environment.Tiles.OfType<StaticTerrainFact>().Where(t => t.Active && t.Kind != StaticTerrainKind.Wall).Select(t =>
            $"{{\"kind\":\"{t.Kind}\",\"cell\":{Cell(t.Cell)},\"threshold\":{t.EntryThreshold},\"entries\":{t.EntryCount}}}");
        var others = state.Environment.Tiles.Where(t => !(t is StaticTerrainFact)).Select(t => "\"" + t.GetType().Name + "\"");
        var structures = state.Structures.Where(s => !s.IsDestroyed).OrderBy(s => s.EntityId.Value).Select(s =>
            $"{{\"id\":{s.EntityId.Value},\"owner\":\"{s.Owner}\",\"cells\":[{string.Join(",", s.OccupiedCells.Select(Cell))}]," +
            $"\"hp\":{s.Health.CurrentHealth},\"maxHp\":{s.Health.MaxHealth}}}");
        return $"{{\"w\":{state.BoardWidth},\"h\":{state.BoardHeight},\"sequence\":{state.Turn.ControllerTurnSequence},\"cut\":{state.WallBlocking.CornerCutTicks}," +
            $"\"gimmicks\":{state.Gimmicks.Entries.Count},\"walls\":[{string.Join(",", walls)}],\"terrain\":[{string.Join(",", terrain)}]," +
            $"\"otherTiles\":[{string.Join(",", others)}]," +
            $"\"structures\":[{string.Join(",", structures)}],\"units\":[{string.Join(",", units)}]}}";
    }

    /// <summary>
    /// 벽 둘레의 칸 짝마다 새 룰의 벽 가림 판정과 게임의 공격 가림 판정(고지대 · 벽 넘김 없이)을 견준다: (견준 짝, 막힌 짝, 답이 다른 짝).
    /// 벽이 없는 판은 견줄 것이 없다.
    /// </summary>
    static (int pairs, int blocked, int differ) TacWallCheck(CombatCommandInput input)
    {
        var board = new TacBoard(input, Owner.Enemy);
        int pairs = 0, blocked = 0, differ = 0;
        var near = new HashSet<CellCoord>();
        foreach (var run in board.Walls.Runs)
            foreach (var wall in run.Cells)
                for (int dx = -5; dx <= 5; dx++)
                    for (int dy = -5; dy <= 5; dy++)
                    {
                        var cell = new CellCoord(wall.X + dx, wall.Y + dy);
                        if (board.Inside(cell)) near.Add(cell);
                    }
        foreach (var start in near)
            for (int dx = -4; dx <= 4; dx++)
                for (int dy = -4; dy <= 4; dy++)
                {
                    var end = new CellCoord(start.X + dx, start.Y + dy);
                    if ((dx == 0 && dy == 0) || !board.Inside(end)) continue;
                    pairs++;
                    bool mine = board.Blocks(start, end);
                    bool game = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat.AttackOcclusionResolver.FindBlock(
                        start, end, board.Walls,
                        ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results.AttackOcclusionPhase.Direct, false) != null;
                    if (mine) blocked++;
                    if (mine != game) differ++;
                }
        return (pairs, blocked, differ);
    }

    /// <summary>
    /// 대치 깨기를 보는 판: N5에서 적을 하나(14번)만 남기고 공격력 1 · 체력 20(최대 100)으로 낮춘다. 칠 수 있는 칸은 아군 둘 이상이 닿아
    /// 잡힐 수 있는 칸이고 얻는 것은 작아서, 칠 수 있는데도 치지 않고 물러나는 턴이 생긴다. 그런 턴이 이어지면 공격 의지가 올라 친다.
    /// 턴을 여럿 이어(넷째 인자) 대치 수가 턴 사이에 이어지는지 본다.
    /// </summary>
    static CombatCommandInput TacStallBoard(int seed)
    {
        var input = Consistent("N5", seed);
        return CombatCommandTestData.With(input, characters: input.Characters.Where(c => c.Owner != Owner.Enemy || c.EntityId.Value == 14)
            .Select(c => c.Owner != Owner.Enemy ? c : CombatCommandTestData.With(CombatCommandTestData.Character(c.EntityId.Value,
                c.CharacterKey, c.Anchor.Value, Owner.Enemy, 1), hp: 20, appointRange: 4)).ToArray());
    }

    /// <summary>
    /// 새 룰 연기 시험용 판. 벤치마크 판은 유닛이 모두 메인 직군이고 본진이 없어 병종 줄 · 자리 항 · 본진 배수 · 포병의 한 방이 돌지 않는다.
    /// N8에서 적 여덟을 병종 넷(메인 직군 · 기병 · 중장 · 포병 둘씩)으로, 아군 셋을 포병 · 중장 · 기병으로 바꾸고, 포병에게 둘레 번짐 50%를,
    /// 기병에게 도약을 주고, ㄱ자 벽 하나와 적 본진을 놓는다. terrain이면 고지대 · 모래폭풍 · 낭떠러지 · 약한 지반(다음 진입에 무너지는 것과
    /// 아닌 것)도 놓고, 양쪽에 속박된 유닛과 무장 해제된 유닛을 하나씩 둔다(TER 판).
    /// </summary>
    static CombatCommandInput TacMixBoard(int seed, bool terrain)
    {
        var input = Consistent("N8", seed);
        var categories = new Dictionary<EntityKey, CategoryKey>
        {
            [EntityKey.Unit_MainCharacter] = CategoryKey.Main, [EntityKey.Unit_Cowboy] = CategoryKey.Cannon,
            [EntityKey.Unit_DynamiteHammer] = CategoryKey.Heavy, [EntityKey.Unit_Sniper] = CategoryKey.Rider,
            [EntityKey.Unit_Demon] = CategoryKey.Main, [EntityKey.Unit_ShotGun] = CategoryKey.Rider,
            [EntityKey.Unit_Akimbo] = CategoryKey.Heavy, [EntityKey.Unit_Gravekeeper] = CategoryKey.Cannon
        };
        var enemyKeys = new[] { EntityKey.Unit_Demon, EntityKey.Unit_ShotGun, EntityKey.Unit_Akimbo, EntityKey.Unit_Gravekeeper };
        var characters = input.Characters.Select(c =>
        {
            var unit = c.Owner != Owner.Enemy ? c : CombatCommandTestData.With(CombatCommandTestData.Character(c.EntityId.Value,
                enemyKeys[(c.EntityId.Value - 11) % 4], c.Anchor.Value, Owner.Enemy, 10), appointRange: 4);
            return CombatCommandTestData.With(unit, category:
                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.CategorySnapshot.CreateStateless(
                    categories[unit.CharacterKey]));
        }).ToArray();
        var plain = new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.Single, TargetingSplash.None, 0);
        var splash = new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.Single, TargetingSplash.Radial, 50);
        var profiles = categories.Select(pair => new CombatAttackProfile(CombatCommandTestData.Spec(pair.Key, 10, pair.Value),
            pair.Value == CategoryKey.Cannon ? splash : plain)).ToArray();
        input = CombatCommandTestData.With(input, characters: characters, profiles: profiles);
        if (terrain)
        {
            // 속박(이동 제한): 적 15, 아군 3. 무장 해제(공격 제한): 적 17, 아군 4.
            ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.StatusEffectSet Restricted(
                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.StatusEffectKey key, TraitKey trait) =>
                new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.StatusEffectSet(
                    new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.AppliedStatus[]
                    {
                        new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.ActionRestrictionStatus(key,
                            new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.EffectOriginKey(
                                ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.EffectOwnerKind.Trait,
                                2, (int)trait, "tac-smoke"), 2)
                    });
            var bind = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.StatusEffectKey.Bind;
            var disarm = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects.StatusEffectKey.Disarm;
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c =>
                c.EntityId.Value == 15 || c.EntityId.Value == 3 ? c.WithStatusEffects(Restricted(bind, TraitKey.AnkleBreaker))
                : c.EntityId.Value == 17 || c.EntityId.Value == 4 ? c.WithStatusEffects(Restricted(disarm, TraitKey.Disarm)) : c).ToArray());
        }
        foreach (var rider in new[] { EntityKey.Unit_ShotGun, EntityKey.Unit_Sniper })
            input = TraitCombatFixtures.Equip(input, rider,
                new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits.LeapTraitSpec());
        var walls = new List<StaticTerrainFact>(new[] { new CellCoord(3, 3), new CellCoord(4, 3), new CellCoord(4, 4) }
            .Select((cell, index) => WallStateLifecycleTests.Wall(100 + index, cell)));
        if (terrain)
        {
            var both = new[] { Owner.Player, Owner.Enemy };
            long next = 200;
            foreach (var cell in new[] { new CellCoord(0, 0), new CellCoord(0, 1), new CellCoord(1, 0), new CellCoord(1, 1), new CellCoord(6, 0) })
                walls.Add(new StaticTerrainFact(next++, cell, StaticTerrainKind.HighGround, true, both));
            foreach (var cell in new[] { new CellCoord(2, 0), new CellCoord(6, 1), new CellCoord(3, 0), new CellCoord(7, 3) })
                walls.Add(new StaticTerrainFact(next++, cell, StaticTerrainKind.Sandstorm, true, both));
            foreach (var cell in new[] { new CellCoord(5, 3), new CellCoord(6, 3), new CellCoord(2, 2) })
                walls.Add(new StaticTerrainFact(next++, cell, StaticTerrainKind.Cliff, true, both));
            walls.Add(new StaticTerrainFact(next++, new CellCoord(4, 1), StaticTerrainKind.WeakGround, true, both, 1, 0));
            walls.Add(new StaticTerrainFact(next++, new CellCoord(3, 1), StaticTerrainKind.WeakGround, true, both, 3, 0));
            walls.Add(new StaticTerrainFact(next++, new CellCoord(5, 0), StaticTerrainKind.WeakGround, true, both, 2, 1));
        }
        var environment = new MovementEnvironmentFacts(walls);
        var hqCell = new CellCoord(10, 2);
        var hq = new StructureCombatFacts(new EntityId(40), new StructureSpec(EntityKey.Structure_Headquarters, 1, 1,
            new[] { CellCoord.Zero }, 30, false, 0),
            new ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.HealthStateSnapshot(30, 30),
            hqCell, Rotation4.R0, new[] { hqCell }, Owner.Enemy);
        var state = input.State.With(structures: new[] { hq }, environment: environment,
            environmentProgress: EnvironmentProgressFacts.Initial(environment, (uint)seed));
        return input.WithWorld(state, input.Characters, input.Main, input.SoulCounts, input.Souls,
            new EnvironmentSemanticBindings(walls.Select(w => w.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>()));
    }

    /// <summary>
    /// 계산이 어디에 쓰이는지: (1) 빔과 2단 평가의 시간·엔진 수, (2) 시작 판에서 적 유닛 후보의 종류별 수,
    /// (3) 위험 판에서 플레이어 유닛 응수의 종류별 수(제자리 공격 / 이동을 돌린 수 / 이동 뒤 공격).
    /// </summary>
    /// <summary>
    /// 일 크기 재기(여러 코어 설계 MC-0, LLMTest/docs/2026-12-02-planner-multicore-design.md): 계획 하나를 빔의 (판, 유닛) 일과
    /// 다시 매김 후보로 쪼개 시간을 재고, 일꾼 수마다 계획 시간이 몇 배 줄지 계산한다. 판마다 먼저 계획을 한 번 돌려 데운 뒤 잰다.
    /// unit-level = 일을 유닛 단위로 나눌 때, item-level = 후보 단위(낙관적), perfect = 빔 일이 얼마든지 잘게 나뉠 때.
    /// 탐침이 고른 계획이 실제 계획(<see cref="EnemyTurnPlanner.Plan"/>)과 다르면 종료 값 1.
    /// </summary>
    static int Jobs(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var style = EnemyTurnPlannerStyle.Default;
        int[] workers = { 1, 2, 3, 4, 6, 8 };
        int different = 0;
        var all = new List<ProjectL.Research.Measurement.PlannerJobProbe.Result>();
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            EnemyTurnPlan plan = null;
            foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => plan = value, style)) { }
            ProjectL.Research.Measurement.PlannerJobProbe.Measure(input, rules, style);      // 탐침 길도 한 번 데운다
            var result = ProjectL.Research.Measurement.PlannerJobProbe.Measure(input, rules, style);
            bool same = plan.Decisions.SequenceEqual(result.Decisions);
            if (!same) different++;
            all.Add(result);
            Console.Write(ProjectL.Research.Measurement.PlannerJobProbe.Summary(id, result, same, workers));
        }
        double total = all.Sum(r => r.TotalMs);
        Console.WriteLine($"ALL boards={all.Count} total={total:F0}ms beam={all.Sum(r => r.JobMs) / total:P0} rerank={all.Sum(r => r.RerankMs) / total:P0} other={all.Sum(r => r.OtherMs) / total:P0}");
        Console.WriteLine("  workers:    " + string.Join("  ", workers.Select(w => w.ToString().PadLeft(5))));
        Console.WriteLine("  unit-level: " + string.Join("  ", workers.Select(w => (total / all.Sum(r => r.UnitLevel(w))).ToString("F2").PadLeft(5))));
        Console.WriteLine("  item-level: " + string.Join("  ", workers.Select(w => (total / all.Sum(r => r.ItemLevel(w))).ToString("F2").PadLeft(5))));
        Console.WriteLine("  perfect:    " + string.Join("  ", workers.Select(w => (total / all.Sum(r => r.Perfect(w))).ToString("F2").PadLeft(5))));
        return different == 0 ? 0 : 1;
    }

    static int Breakdown(string[] ids)
    {
        var rules = EnemyAiBenchmarkFixtures.Rules;
        var Enemy = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Enemy;
        var Player = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.Owner.Player;
        Console.WriteLine("fixture | beam ms sims evals | deep ms sims | root enemy: inPlace nearDest(moveSims) moveAttack moveOnly | risk-board player: inPlace nearDest moveAttack");
        foreach (var id in ids)
        {
            var input = Consistent(id, 1);
            var fair = PlannerBoard.Fair(input);
            var root = new PlannerState(fair, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common.StageOutcome.InProgress);
            var evaluator = new PlannerEvaluator(fair);
            var simulator = new PlannerSimulator(rules);
            var beam = new PlannerBeam(root, evaluator, simulator);
            var watch = Stopwatch.StartNew();
            foreach (var _ in beam.Run()) { }
            double beamMs = watch.Elapsed.TotalMilliseconds;
            int beamSims = simulator.Simulations, beamEvals = evaluator.Evaluations;
            var top = beam.Pool.OrderByDescending(n => n.Value).Take(EnemyTurnPlannerStyle.Default.Rerank).ToList();
            watch.Restart();
            foreach (var node in top)
                foreach (var _ in PlannerReply.DeepSteps(node.State, evaluator, simulator, PlannerBoard.Seed(input), (v, r) => { })) { }
            double deepMs = watch.Elapsed.TotalMilliseconds;
            int deepSims = simulator.Simulations - beamSims;

            // 시작 판의 적 후보 종류
            int inPlace = 0, near = 0, moveAttack = 0, moveOnly = 0;
            var counter = new PlannerSimulator(rules);
            foreach (var unit in PlannerEvaluator.Living(fair, Enemy).ToArray())
            {
                var options = new List<PlannerOption>();
                int before = counter.Simulations;
                foreach (var _ in PlannerCandidates.EnemySteps(root, unit, counter, options)) { }
                near += counter.Simulations - before;
                inPlace += options.Count(o => o.HasAttack && o.Path == null);
                moveAttack += options.Count(o => o.HasAttack && o.Path != null);
                moveOnly += options.Count(o => !o.HasAttack);
            }

            // 위험 판(시작 판에서 바로 턴을 넘긴 판)의 플레이어 응수 종류
            int pInPlace = 0, pNear = 0, pMoveAttack = 0;
            var risk = PlannerReply.TurnToPlayer(root, new PlannerSimulator(rules), PlannerBoard.Seed(input));
            if (risk != null && !risk.IsEnded)
            {
                var command = PlannerBoard.Rebuild(risk.Input, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.CombatProcessingKind.Command,
                    ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.CombatCommandKind.EndPlayerTurn);
                var probe = new PlannerSimulator(rules);
                foreach (var unit in PlannerEvaluator.Living(command, Player).ToArray())
                {
                    pInPlace += PlannerCandidates.Aims(command, unit, null).Count();
                    foreach (var path in PlannerCandidates.Paths(command, unit))
                    {
                        if (!PlannerCandidates.TargetsNear(command, unit, path.Endpoint)) continue;
                        pNear++;
                        var moved = probe.ApplyCommand(ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.CombatCommandComposition.Intent(
                            command.WithActor(unit.EntityId), ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.CombatCommandKind.Move,
                            cell: path.Endpoint, path: path));
                        if (moved == null || moved.IsEnded) continue;
                        var mover = moved.Input.Characters.SingleOrDefault(c => c.EntityId == unit.EntityId);
                        if (mover != null && PlannerEvaluator.OnField(mover)) pMoveAttack += PlannerCandidates.Aims(moved.Input, mover, null).Count();
                    }
                }
            }
            Console.WriteLine($"{id,-4} | {beamMs,7:F0} {beamSims,5} {beamEvals,5} | {deepMs,6:F0} {deepSims,5} | {inPlace,4} {near,5} {moveAttack,5} {moveOnly,5} | {pInPlace,4} {pNear,5} {pMoveAttack,5}");
        }
        return 0;
    }
}

/// <summary>런타임 할당 표본(GCAllocationTick)을 형식 이름별 바이트로 모은다. 측정 동안만 켠다.</summary>
sealed class AllocationSampler : System.Diagnostics.Tracing.EventListener
{
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _bytes = new();
    readonly System.Collections.Concurrent.ConcurrentDictionary<(string, long), long> _byHandle = new();
    readonly bool _keepHandle;
    readonly bool _keepSizes;
    readonly System.Collections.Concurrent.ConcurrentQueue<(string, long, long)> _sizes = new();
    bool _on;

    public AllocationSampler(bool byHandle = false, bool sizes = false) { _on = true; _keepHandle = byHandle; _keepSizes = sizes; }

    protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source)
    {
        if (source.Name == "Microsoft-Windows-DotNETRuntime")
            EnableEvents(source, System.Diagnostics.Tracing.EventLevel.Verbose, (System.Diagnostics.Tracing.EventKeywords)0x1);
    }

    protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e)
    {
        if (!_on || e.EventName == null || !e.EventName.StartsWith("GCAllocationTick")) return;
        int nameAt = e.PayloadNames.IndexOf("TypeName");
        int amountAt = e.PayloadNames.IndexOf("AllocationAmount64");
        if (amountAt < 0) amountAt = e.PayloadNames.IndexOf("AllocationAmount");
        if (nameAt < 0 || amountAt < 0) return;
        string name = e.Payload[nameAt] as string ?? "?";
        long amount = Convert.ToInt64(e.Payload[amountAt]);
        _bytes.AddOrUpdate(name, amount, (_, v) => v + amount);
        if (_keepSizes)
        {
            int sizeAt = e.PayloadNames.IndexOf("ObjectSize");
            _sizes.Enqueue((name, amount, sizeAt < 0 ? 0 : Convert.ToInt64(e.Payload[sizeAt])));
        }
        if (_keepHandle)
        {
            int handleAt = e.PayloadNames.IndexOf("TypeID");
            long handle = handleAt < 0 ? 0 : e.Payload[handleAt] switch { IntPtr h => h.ToInt64(), UIntPtr h => (long)h.ToUInt64(), ulong h => (long)h, var h => Convert.ToInt64(h) };
            _byHandle.AddOrUpdate((name, handle), amount, (_, v) => v + amount);
        }
    }

    public Dictionary<(string, long), long> SnapshotByHandle()
    {
        _on = false;
        return new Dictionary<(string, long), long>(_byHandle);
    }

    /// <summary>표본마다 (형식, 표본이 대표하는 바이트, 그 객체의 크기). 크기를 주지 않는 런타임이면 크기가 0이다.</summary>
    public List<(string type, long amount, long size)> SnapshotSizes()
    {
        _on = false;
        return _sizes.ToList();
    }

    public Dictionary<string, long> Snapshot()
    {
        _on = false;
        return new Dictionary<string, long>(_bytes);
    }
}
