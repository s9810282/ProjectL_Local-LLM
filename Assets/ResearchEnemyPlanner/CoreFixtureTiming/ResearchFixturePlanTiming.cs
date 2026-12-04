using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Tests.Core
{
    /// <summary>
    /// 연구 저장소 전용 측정(LLMTest/docs/2026-12-02-planner-allocation-design.md AR-0): 측정 도구(.NET 8)가 쓰는 기준 판과 같은 판에서
    /// 턴 계획 하나의 시간을 이 실행기(Unity의 Mono)로 잰다. 같은 판·같은 계획이므로 측정 도구의 값과 바로 견줄 수 있다.
    /// 판마다 한 번 데운 뒤 정한 횟수만큼 재고, 평균·가장 짧은 시간, 정산 수·판 매김 수, 그 사이 GC 수집 수를 적는다.
    /// 환경 변수 RESEARCH_FIXTURE_OUT(결과 파일 경로)이 없으면 아무 일도 하지 않는다. 일꾼은 1명으로 돈다.
    /// </summary>
    public sealed class ResearchFixturePlanTiming
    {
        [Test, Timeout(3600000)]
        public void ResearchMeasureFixturePlans()
        {
            string path = Environment.GetEnvironmentVariable("RESEARCH_FIXTURE_OUT");
            if (string.IsNullOrEmpty(path)) Assert.Ignore("RESEARCH_FIXTURE_OUT이 없어 건너뜁니다(연구용 측정).");
            string filter = Environment.GetEnvironmentVariable("RESEARCH_FIXTURE_IDS");
            var ids = string.IsNullOrEmpty(filter) ? new[] { "N5", "N8", "T8", "G16" } : filter.Split(',');
            const int rounds = 3;
            var rules = EnemyAiBenchmarkFixtures.Rules;
            var text = new StringBuilder();
            text.AppendLine("fixture | mean ms | min ms | sims evals | gc collections (mean) | allocated MB (thread counter, 0 if unsupported)");
            double total = 0.0, totalMin = 0.0;
            foreach (string id in ids)
            {
                var input = Consistent(id, 1);
                foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => { }, workers: 1)) { } // 데우기
                double sum = 0.0, min = double.MaxValue, collections = 0.0, megabytes = 0.0;
                EnemyTurnPlan plan = null;
                for (int round = 0; round < rounds; round++)
                {
                    GC.Collect();
                    int before = GC.CollectionCount(0);
                    long bytes = GC.GetAllocatedBytesForCurrentThread();
                    var watch = Stopwatch.StartNew();
                    foreach (var _ in EnemyTurnPlanner.Plan(input, rules, null, value => plan = value, workers: 1)) { }
                    double ms = watch.Elapsed.TotalMilliseconds;
                    megabytes += (GC.GetAllocatedBytesForCurrentThread() - bytes) / 1048576.0;
                    collections += GC.CollectionCount(0) - before;
                    sum += ms;
                    min = Math.Min(min, ms);
                }
                var stats = plan.Stats;
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-7} | {1,7:F0} | {2,6:F0} | {3} {4} | {5:F1} | {6:F0}", id,
                    sum / rounds, min, stats.Simulations + stats.ReplySimulations, stats.Evaluations, collections / rounds, megabytes / rounds));
                total += sum / rounds;
                totalMin += min;
            }
            text.AppendLine(string.Format(CultureInfo.InvariantCulture, "ALL     | {0,7:F0} | {1,6:F0}", total, totalMin));
            File.WriteAllText(path, text.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
            TestContext.Out.WriteLine(text.ToString());
        }

        // 측정 도구의 Consistent와 같다: 판의 메인 지속 상태를 판의 메인 캐릭터에 맞춘다.
        private static CombatCommandInput Consistent(string id, int seed)
        {
            var input = EnemyAiBenchmarkFixtures.Build(id, seed);
            var main = input.Characters.Single(c => c.OwnershipRole == CharacterOwnershipRole.Main);
            return input.WithWorld(input.State, input.Characters, input.Main.With(currentHealth: main.Health.CurrentHealth,
                persistentMaxHealth: main.Health.MaxHealth, persistentAttack: main.Stats.AttackPower), input.SoulCounts, input.Souls,
                input.EnvironmentBindings);
        }
    }
}
