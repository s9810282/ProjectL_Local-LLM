using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using NUnit.Framework;

namespace ProjectL.Tests.CoreIntegration
{
    /// <summary>
    /// 연구 저장소 전용 측정(LLMTest/docs/2026-12-02-planner-multicore-design.md §12.3): 이 실행기(Unity의 Mono)에서 스레드를 늘리면
    /// 일이 얼마나 빨라지는지를 일의 종류별로 잰다. 스레드마다 같은 양의 일을 주고 전체 시간을 재므로, 서로 방해하지 않으면
    /// 스레드 수와 상관없이 시간이 같다(처리량 = 스레드 수 배). 종류: 할당 없는 계산, 작은 객체 할당, 작은 배열 할당,
    /// 할당과 계산을 섞은 것. 만든 객체는 스레드마다 최근 1,024개만 붙잡는다(힙이 자라지 않게). 환경 변수 RESEARCH_SCALING_OUT(결과 파일 경로)이 없으면 아무 일도 하지 않는다.
    /// 계획 AI 코드는 부르지 않는다.
    /// </summary>
    public sealed class ResearchThreadScaling
    {
        private sealed class Small
        {
            internal int A;
            internal long B;
        }

        [Test, Timeout(1800000)]
        public void ResearchMeasureThreadScaling()
        {
            string path = Environment.GetEnvironmentVariable("RESEARCH_SCALING_OUT");
            if (string.IsNullOrEmpty(path)) Assert.Ignore("RESEARCH_SCALING_OUT이 없어 건너뜁니다(연구용 측정).");
            var counts = new[] { 1, 2, 3, 6 };
            var kinds = new (string name, Func<int, long> work)[]
            {
                ("compute (no allocation)", Compute),
                ("small objects (2 fields)", SmallObjects),
                ("small arrays (int[16])", SmallArrays),
                ("mixed (1 object per ~200 ns of compute)", Mixed),
            };
            var text = new StringBuilder();
            text.AppendLine(string.Format(CultureInfo.InvariantCulture, "logical cores {0}, incremental GC {1}, GC mode {2}",
                Environment.ProcessorCount, UnityEngine.Scripting.GarbageCollector.isIncremental, UnityEngine.Scripting.GarbageCollector.GCMode));
            text.AppendLine("kind | threads: wall ms (throughput x vs 1 thread, GC collections during run)");
            foreach (var (name, work) in kinds)
            {
                Run(work, 1, 1); // 데우기
                double single = 0.0;
                var parts = new List<string>();
                foreach (int threads in counts)
                {
                    var (ms, collections) = Run(work, threads, 3);
                    if (threads == 1) single = ms;
                    parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:F0} ms (x{2:F2}, gc {3})", threads, ms,
                        threads * single / ms, collections));
                }
                text.AppendLine(name + " | " + string.Join(" | ", parts));
            }
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
            TestContext.Out.WriteLine(text.ToString());
        }

        /// <summary>스레드 threads개가 같은 일을 함께 시작해 모두 끝날 때까지의 시간(rounds번 중 가장 짧은 것)과 그 사이 GC 수집 수.</summary>
        private static (double ms, int collections) Run(Func<int, long> work, int threads, int rounds)
        {
            double best = double.MaxValue;
            int collections = 0;
            for (int round = 0; round < rounds; round++)
            {
                GC.Collect();
                int before = GC.CollectionCount(0);
                using var start = new ManualResetEventSlim(false);
                var workers = new Thread[threads];
                long sink = 0;
                for (int index = 0; index < threads; index++)
                {
                    int seed = index + 1;
                    workers[index] = new Thread(() =>
                    {
                        start.Wait();
                        Interlocked.Add(ref sink, work(seed));
                    });
                    workers[index].Start();
                }
                var watch = Stopwatch.StartNew();
                start.Set();
                foreach (var worker in workers) worker.Join();
                double ms = watch.Elapsed.TotalMilliseconds;
                if (ms < best)
                {
                    best = ms;
                    collections = GC.CollectionCount(0) - before;
                }
                GC.KeepAlive(sink);
            }
            return (best, collections);
        }

        private static long Compute(int seed)
        {
            ulong state = (ulong)seed * 0x9E3779B97F4A7C15UL;
            long total = 0;
            for (int i = 0; i < 300_000_000; i++)
            {
                state ^= state << 13;
                state ^= state >> 7;
                state ^= state << 17;
                total += (long)(state & 0xFF);
            }
            return total;
        }

        private static long SmallObjects(int seed)
        {
            var keep = new Small[1024];
            long total = 0;
            for (int i = 0; i < 20_000_000; i++)
            {
                var made = new Small { A = i, B = seed };
                keep[i & 1023] = made;
                total += made.A & 1;
            }
            return total;
        }

        private static long SmallArrays(int seed)
        {
            var keep = new int[1024][];
            long total = 0;
            for (int i = 0; i < 10_000_000; i++)
            {
                var made = new int[16];
                made[i & 15] = seed;
                keep[i & 1023] = made;
                total += made.Length;
            }
            return total;
        }

        private static long Mixed(int seed)
        {
            var keep = new Small[1024];
            ulong state = (ulong)seed * 0x9E3779B97F4A7C15UL;
            long total = 0;
            for (int i = 0; i < 5_000_000; i++)
            {
                for (int k = 0; k < 60; k++)
                {
                    state ^= state << 13;
                    state ^= state >> 7;
                    state ^= state << 17;
                }
                var made = new Small { A = i, B = (long)state };
                keep[i & 1023] = made;
                total += made.B & 1;
            }
            return total;
        }
    }
}
