using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.Factory.DBFactory;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEditor;
using Unity.Profiling;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed partial class EnemyStageBehaviorCorpus
    {
        private const string OrderingMarkerName = "EnemyCorpus.Ordering";
        private const string FieldMarkerName = "EnemyCorpus.Field";
        private static readonly ProfilerMarker OrderingMarker = new(OrderingMarkerName);
        private static readonly ProfilerMarker FieldMarker = new(FieldMarkerName);

        private static bool IsMeasuredBuilderStage(int stage) => stage == 1132 || stage == 1134;

        [Test, Explicit("운영 스테이지에서 1차 후보와 교전 필드의 비용·반복 출력을 비교합니다."), Timeout(900000)]
        public void MeasureExpensiveStageBuilders()
        {
            RequireFullRegression();
            string folder = Environment.GetEnvironmentVariable("PROJECTL_ENEMY_AI_RAW");
            Assert.That(folder, Is.Not.Null.And.Not.Empty);
            Assert.That(new EnemyDecisionSideCache().VerifyHits, Is.False);
            Directory.CreateDirectory(folder);
            var catalog = AssetDatabase.LoadAssetAtPath<DatabaseCatalogSO>("Assets/ProjectL/DataBaseSO/DatabaseCatalogSO.asset");
            var production = (IDataBaseQueryContext)DataBaseFactory.Create(catalog);
            var artifact = RepresentativeArtifact(production);
            using var writer = new StreamWriter(Path.Combine(folder, "corpus-builders.tsv"));
            writer.WriteLine("stage\tscript\tloadout\tround\tordinal\trep\torderingTicks\tfields\tfieldTicks\tcompared\tequalFields\tequalFieldTicks");
            foreach (var stage in CombatStages(production).Where(s => IsMeasuredBuilderStage(s.StageKey)))
            foreach (Script script in Enum.GetValues(typeof(Script)))
            foreach (Loadout loadout in Enum.GetValues(typeof(Loadout)))
            {
                var inputs = new List<CombatCommandInput>();
                var run = new CorpusRun(production, stage, script, loadout, artifact);
                run.CaptureInput = (_, _, input, _) => inputs.Add(input);
                run.Execute();
                for (int rep = 0; rep <= 3; rep++)
                {
                    var previous = new Dictionary<EntityId, string>();
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var row = run.Record.Decisions[i];
                        if (row.Ordinal == 1) previous.Clear();
                        var cost = MeasureBuilders(inputs[i], row, previous);
                        if (rep > 0) writer.WriteLine($"{stage.StageKey}\t{script}\t{loadout}\t{row.Round}\t{row.Ordinal}\t{rep}\t{cost}");
                    }
                }
            }
        }

        private static string MeasureBuilders(CombatCommandInput input, DecisionRow row, Dictionary<EntityId, string> previous)
        {
            var context = new EnemyDecisionContext(input, EnemyDecisionSettings.Default);
            foreach (var _ in context.IndexSteps()) { }
            StageHazardForecast hazards = null;
            foreach (var _ in context.ForecastSteps(value => hazards = value)) { }
            foreach (var _ in context.GeometrySteps(_ => { })) { }
            foreach (var _ in context.TargetSteps(_ => { })) { }
            var pending = new List<EnemyActionCandidates>();
            long fieldTicks = 0, equalTicks = 0;
            int fields = 0, compared = 0, equal = 0;
            try
            {
                long start = Stopwatch.GetTimestamp();
                using (OrderingMarker.Auto())
                {
                    foreach (var actor in context.Actors.Values)
                    {
                        var candidates = new EnemyActionCandidates(context, actor, hazards);
                        pending.Add(candidates);
                        while (!candidates.IsComplete && !candidates.OrderReady) candidates.Step();
                    }
                    pending.Sort((a, b) => a.OrderKey.CompareTo(b.OrderKey));
                }
                long orderTicks = Stopwatch.GetTimestamp() - start;
                Assert.That(pending.Count, Is.EqualTo(row.OrderingActors));
                foreach (var candidates in pending.Take(row.EvaluatedActors))
                {
                    while (!candidates.IsComplete) candidates.Step();
                    if (candidates.Field == null) continue;
                    var actor = candidates.Actor;
                    var intent = CombatCommandComposition.Intent(input.WithActor(actor.EntityId), CombatCommandKind.Attack);
                    var restriction = candidates.RequiredTauntSource.IsEmpty ? null : new[] { candidates.RequiredTauntSource };
                    EnemyEngagementField field = null;
                    start = Stopwatch.GetTimestamp();
                    using (FieldMarker.Auto())
                        foreach (var _ in EnemyEngagementField.BuildSteps(context, intent, actor, restriction, value => field = value)) { }
                    long elapsed = Stopwatch.GetTimestamp() - start;
                    fields++;
                    fieldTicks += elapsed;
                    string signature = FieldSignature(input, field);
                    Assert.That(signature, Is.EqualTo(FieldSignature(input, candidates.Field)));
                    if (previous.TryGetValue(actor.EntityId, out string last))
                    {
                        compared++;
                        if (signature == last) { equal++; equalTicks += elapsed; }
                    }
                    previous[actor.EntityId] = signature;
                }
                return string.Join("\t", orderTicks, fields, fieldTicks, compared, equal, equalTicks);
            }
            finally
            {
                foreach (var candidates in pending) candidates.Dispose();
            }
        }

        // 필드 소비자가 조회할 수 있는 칸별 거리·목표·진척과 모든 대상 가치를 비교한다.
        private static string FieldSignature(CombatCommandInput input, EnemyEngagementField field)
        {
            var text = new StringBuilder().Append(field.IsTruncated).Append('/').Append(field.ExpandedNodes);
            for (int y = 0; y < input.State.BoardHeight; y++)
            for (int x = 0; x < input.State.BoardWidth; x++)
            {
                var cell = new CellCoord(x, y);
                text.Append('|');
                if (field.TryGetCost(cell, out int cost)) text.Append(cost);
                text.Append('/');
                if (field.TryGetBestTarget(cell, out var target)) text.Append(target.Value);
                text.Append('/').Append(field.Progress(cell));
            }
            foreach (var id in input.Characters.Select(c => c.EntityId).Concat(input.State.Structures.Select(s => s.EntityId)).OrderBy(id => id.Value))
            {
                long value = field.TargetValue(id);
                if (value != 0) text.Append('|').Append(id.Value).Append('=').Append(value);
            }
            return text.ToString();
        }
    }
}
