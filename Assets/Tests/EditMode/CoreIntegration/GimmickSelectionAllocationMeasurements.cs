using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Unity.Profiling;

namespace ProjectL.Tests.CoreIntegration
{
    /// <summary>Unity의 GC.Alloc 호출 수를 측정한다. 순수 Core 시험 어셈블리에 엔진 참조를 추가하지 않는다.</summary>
    public sealed class GimmickSelectionAllocationMeasurements
    {
        private const string Folder = "docs/superpowers/reports/2026-11-18-gimmick-local-optimization-evidence";
        private const int Repeats = 9;
        private const int Batch = 24;

        [Test, Explicit("Requires an isolated approved Unity run.")]
        public void CaptureMeasurements()
        {
            string phase = Environment.GetEnvironmentVariable("PROJECTL_GIMMICK_OPT_PHASE");
            if (phase != "baseline" && phase != "red" && phase != "optimized")
                Assert.Ignore("할당 측정 모드를 명시한 실행에서만 측정합니다.");
            if (phase == "baseline") Assert.That(File.Exists(Folder + "/baseline.csv"), Is.False);
            Directory.CreateDirectory(Folder);
            var type = Type.GetType("ProjectL.Tests.Core.GimmickSelectionOptimizationTests, ProjectL.Tests.Core", true);
            var workloads = (Dictionary<string, Func<object>>)type.GetMethod("Workloads", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            var rows = new List<string> { "operation,sample,iterations,allocationCalls,ticks,frequency" };
            using var recorder = new ProfilerRecorder(ProfilerCategory.Memory, "GC.Alloc", 1,
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached | ProfilerRecorderOptions.SumAllSamplesInFrame |
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            Assert.That(recorder.Valid, Is.True);
            recorder.Start();
            for (int i = 0; i < 8; i++) GC.KeepAlive(new byte[4096]);
            recorder.Stop();
            long probe = recorder.Count > 0 ? recorder.GetSample(0).Count : 0;
            Assert.That(probe, Is.GreaterThanOrEqualTo(8), "Unity 할당 호출 카운터 확인");
            recorder.Reset();
            foreach (var pair in workloads)
            {
                for (int i = 0; i < 8; i++) GC.KeepAlive(pair.Value());
                for (int sample = 0; sample < Repeats; sample++)
                {
                    // 시간은 할당 기록을 끈 별도 반복에서 잰다.
                    long start = Stopwatch.GetTimestamp();
                    for (int i = 0; i < Batch; i++) GC.KeepAlive(pair.Value());
                    long ticks = Stopwatch.GetTimestamp() - start;
                    recorder.Start();
                    for (int i = 0; i < Batch; i++) GC.KeepAlive(pair.Value());
                    recorder.Stop();
                    long calls = recorder.Count > 0 ? recorder.GetSample(0).Count : 0;
                    recorder.Reset();
                    rows.Add(string.Join(",", pair.Key, sample, Batch, calls, ticks, Stopwatch.Frequency));
                }
            }
            File.WriteAllLines(Folder + "/" + phase + ".csv", rows, new UTF8Encoding(false));
            if (phase == "baseline") return;
            var before = ReadCalls("baseline");
            var after = ReadCalls(phase);
            var failed = new List<string>();
            foreach (string name in new[] { "eruption-plan-32", "meteor-plan-32", "meteor-blocked-32", "haboob-initialize-32" })
                if (after[name] >= before[name] * 0.85) failed.Add(name + ": " + before[name] + " -> " + after[name]);
            Assert.That(failed, Is.Empty, "최소 15% 할당 호출 감소: " + string.Join("; ", failed));
        }

        private static Dictionary<string, double> ReadCalls(string phase) => File.ReadAllLines(Folder + "/" + phase + ".csv").Skip(1)
            .Select(line => line.Split(',')).GroupBy(row => row[0]).ToDictionary(group => group.Key, group =>
            {
                var ordered = group.Select(row => double.Parse(row[3], CultureInfo.InvariantCulture) / int.Parse(row[2], CultureInfo.InvariantCulture)).OrderBy(n => n).ToArray();
                return ordered[ordered.Length / 2];
            });
    }
}
