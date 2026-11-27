using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.Factory.DBFactory;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using Unity.Profiling;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed partial class EnemyStageBehaviorCorpus
    {
        // 시간 측정과 따로 실행한다. 메인 스레드에서 결정 마커 아래 GC.Alloc의 실제 크기만 합한다.
        [UnityTest, Timeout(1800000), Explicit("운영 스테이지 결정별 메인 스레드 할당량")]
        public IEnumerator MeasureProductionDecisionAllocations() => MeasureAllocations(builders: false);

        [UnityTest, Timeout(900000), Explicit("1132·1134의 1차 후보와 교전 필드 메인 스레드 할당량")]
        public IEnumerator MeasureExpensiveStageBuilderAllocations() => MeasureAllocations(builders: true);

        private static IEnumerator MeasureAllocations(bool builders)
        {
            RequireFullRegression();
            string folder = Environment.GetEnvironmentVariable("PROJECTL_ENEMY_AI_RAW");
            Assert.That(folder, Is.Not.Null.And.Not.Empty);
            Assert.That(new EnemyDecisionSideCache().VerifyHits, Is.False);
            Directory.CreateDirectory(folder);
            var catalog = AssetDatabase.LoadAssetAtPath<DatabaseCatalogSO>("Assets/ProjectL/DataBaseSO/DatabaseCatalogSO.asset");
            var production = (IDataBaseQueryContext)DataBaseFactory.Create(catalog);
            var stages = CombatStages(production);
            var artifact = RepresentativeArtifact(production);
            const string emptyName = "EnemyCorpus.Empty", arrayName = "EnemyCorpus.Array";
            const string detailedName = "EnemyCorpus.Detailed", leanName = "EnemyCorpus.Lean";
            var empty = new ProfilerMarker(emptyName);
            var array = new ProfilerMarker(arrayName);
            var detail = new ProfilerMarker(detailedName);
            var lean = new ProfilerMarker(leanName);
            bool wasEnabled = ProfilerDriver.enabled;
            bool wasEditor = ProfilerDriver.profileEditor;
            bool cpu = ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU);
            string rawPath = Path.Combine(folder, $"enemy-alloc-{Guid.NewGuid():N}.raw");
            string savedLog = Profiler.logFile;
            Assert.That(Profiler.enableBinaryLog, Is.False, "별도 기록 중인 프로파일러에는 연결하지 않습니다.");
            try
            {
                ProfilerDriver.profileEditor = true;
                ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU, true);
                StartRecording(rawPath);
                yield return null;
                using (empty.Auto()) { }
                using (array.Auto()) GC.KeepAlive(new byte[4096]);
                yield return null;
                var calibration = ReadMarkerBytes(rawPath, emptyName, arrayName);
                Assert.That(calibration.Count, Is.EqualTo(1));
                Assert.That(calibration[0].first, Is.Zero);
                Assert.That(calibration[0].second, Is.InRange(4096L, 4160L));
                TestContext.Out.WriteLine($"GC.Alloc calibration: empty={calibration[0].first}, byte[4096]={calibration[0].second}");
                string suffix = builders ? "builder-allocations" : "allocations";
                using var writer = new StreamWriter(Path.Combine(folder, $"corpus-{suffix}.tsv"));
                writer.WriteLine("stage\tscript\tloadout\tround\tordinal\t" +
                    (builders ? "orderingBytes\tfieldBytes" : "detailedBytes\tleanBytes"));
                foreach (var stage in stages)
                foreach (Script script in Enum.GetValues(typeof(Script)))
                foreach (Loadout loadout in Enum.GetValues(typeof(Loadout)))
                {
                    if (builders && !IsMeasuredBuilderStage(stage.StageKey)) continue;
                    var inputs = new List<(int round, int ordinal, CombatCommandInput input, string trace)>();
                    var run = new CorpusRun(production, stage, script, loadout, artifact);
                    run.CaptureInput = (round, ordinal, input, trace) => inputs.Add((round, ordinal, input, trace));
                    run.Execute();
                    var detailedCache = new EnemyDecisionSideCache();
                    var leanCache = new EnemyDecisionSideCache();
                    var previous = new Dictionary<EntityId, string>();
                    StartRecording(rawPath);
                    yield return null;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var sample = inputs[i];
                        if (builders)
                        {
                            if (sample.ordinal == 1) previous.Clear();
                            MeasureBuilders(sample.input, run.Record.Decisions[i], previous);
                            yield return null;
                            continue;
                        }
                        var detailed = new EnemyDecisionDiagnostics(captureAlternatives: true);
                        var basic = new EnemyDecisionDiagnostics();
                        CombatCommandTransition detailedResult;
                        CombatCommandTransition leanResult;
                        using (detail.Auto())
                            detailedResult = CombatCommandCalculator.AdvanceUtility(sample.input, Rules, detailed, detailedCache);
                        using (lean.Auto())
                            leanResult = CombatCommandCalculator.AdvanceUtility(sample.input, Rules, basic, leanCache);
                        Assert.That(Trace(leanResult, basic), Is.EqualTo(sample.trace));
                        Assert.That(Trace(detailedResult, new EnemyDecisionDiagnostics { SelectedAim = detailed.SelectedAim }),
                            Is.EqualTo(sample.trace));
                        yield return null;
                    }
                    var measurements = builders
                        ? ReadMarkerBytes(rawPath, OrderingMarkerName, FieldMarkerName, optionalRepeatedSecond: true)
                        : ReadMarkerBytes(rawPath, detailedName, leanName);
                    Assert.That(measurements.Count, Is.EqualTo(inputs.Count), $"{stage.StageKey}/{script}/{loadout}");
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var sample = inputs[i];
                        writer.WriteLine($"{stage.StageKey}\t{script}\t{loadout}\t{sample.round}\t{sample.ordinal}\t{measurements[i].first}\t{measurements[i].second}");
                    }
                    writer.Flush();
                }
            }
            finally
            {
                StopRecording();
                Profiler.logFile = savedLog;
                ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU, cpu);
                ProfilerDriver.profileEditor = wasEditor;
                ProfilerDriver.enabled = wasEnabled;
            }
        }

        private static void StartRecording(string path)
        {
            ProfilerDriver.enabled = true;
            Profiler.logFile = path;
            Profiler.enableBinaryLog = true;
            Profiler.enabled = true;
        }

        private static void StopRecording()
        {
            ProfilerDriver.enabled = false;
            Profiler.enabled = false;
            Profiler.logFile = string.Empty;
            Profiler.enableBinaryLog = false;
        }

        private static List<(long first, long second)> ReadMarkerBytes(string path, string first, string second,
            bool optionalRepeatedSecond = false)
        {
            StopRecording();
            Assert.That(ProfilerDriver.LoadProfile(path, false), Is.True, path);
            var result = new List<(long, long)>();
            for (int frame = ProfilerDriver.firstFrameIndex; frame <= ProfilerDriver.lastFrameIndex && frame >= 0; frame++)
            {
                using var raw = ProfilerDriver.GetRawFrameDataView(frame, 0);
                if (raw == null || !raw.valid) continue;
                int firstId = raw.GetMarkerId(first);
                int secondId = raw.GetMarkerId(second);
                int allocId = raw.GetMarkerId("GC.Alloc");
                if (firstId < 0 || (!optionalRepeatedSecond && secondId < 0) || allocId < 0) continue;
                var bytes = new long?[2];
                for (int i = 0; i < raw.sampleCount; i++)
                {
                    int id = raw.GetSampleMarkerId(i);
                    if (id != firstId && id != secondId) continue;
                    int end = i + raw.GetSampleChildrenCountRecursive(i);
                    long total = 0;
                    while (i < end)
                    {
                        if (raw.GetSampleMarkerId(++i) == allocId)
                            total += raw.GetSampleMetadataAsLong(i, 0);
                    }
                    int slot = id == firstId ? 0 : 1;
                    if (slot == 0 || !optionalRepeatedSecond)
                        Assert.That(bytes[slot].HasValue, Is.False, "같은 프레임에 측정 마커가 중복됩니다.");
                    bytes[slot] = bytes[slot].GetValueOrDefault() + total;
                }
                if (!optionalRepeatedSecond || bytes[1].HasValue)
                    Assert.That(bytes[0].HasValue, Is.EqualTo(bytes[1].HasValue), "결정 마커 한 쌍이 불완전합니다.");
                if (bytes[0].HasValue) result.Add((bytes[0].Value, bytes[1].GetValueOrDefault()));
            }
            Assert.That(result, Is.Not.Empty, $"{first}, {second}: {path}, frames={ProfilerDriver.firstFrameIndex}..{ProfilerDriver.lastFrameIndex}");
            ProfilerDriver.ClearAllFrames();
            File.Delete(path);
            return result;
        }
    }
}
