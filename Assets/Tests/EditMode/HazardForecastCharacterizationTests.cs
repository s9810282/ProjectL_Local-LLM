using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.Core
{
    public sealed class HazardForecastCharacterizationTests
    {
        private const string CaptureVariable = "PROJECTL_HAZARD_FORECAST_CAPTURE";
        private const string CaptureMode = "d2-baseline";
        private const string ReferencePath = "docs/superpowers/reports/2026-11-17-hazard-forecast-d2-evidence/forecast-baseline.txt";
        private const string Schema = "schema 1";
        private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        [Test, Explicit("Creates the frozen D2 forecast reference.")]
        public void CaptureBaseline()
        {
            if (Environment.GetEnvironmentVariable(CaptureVariable) != CaptureMode)
                Assert.Ignore($"{CaptureVariable}={CaptureMode} 설정으로 기준을 캡처합니다.");
            Assert.That(File.Exists(ReferencePath), Is.False, "기존 동결 기준을 덮어쓰지 않습니다.");
            Directory.CreateDirectory(Path.GetDirectoryName(ReferencePath));
            string dumps = Directory.CreateDirectory(DumpDirectory("baseline")).FullName;
            var reference = new List<string> { Schema };
            foreach (var scenario in Scenarios())
            {
                string recorded = Record(scenario);
                File.WriteAllText(Path.Combine(dumps, scenario.Id + ".txt"), recorded, Utf8);
                reference.Add(ReferenceLine(scenario.Id, recorded));
            }

            using var stream = new FileStream(ReferencePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(stream, Utf8) { NewLine = "\n" };
            foreach (string line in reference)
                writer.WriteLine(line);
        }

        [Test]
        public void ForecastMatchesFrozenBaseline()
        {
            Assert.That(File.Exists(ReferencePath), Is.True, "D2-a capture has not been run.");
            string dumps = Directory.CreateDirectory(DumpDirectory("current")).FullName;
            var actual = Scenarios().Select(s => (s.Id, Text: Record(s))).ToArray();
            foreach (var (id, recorded) in actual)
                File.WriteAllText(Path.Combine(dumps, id + ".txt"), recorded, Utf8);

            var mismatches = Compare(File.ReadAllLines(ReferencePath), actual);
            Assert.That(mismatches, Is.Empty, Describe(mismatches));
        }

        [Test]
        public void ComparisonReportsChangedScenario()
        {
            var actual = new[] { (Id: "X1", Text: "L 1"), (Id: "X2", Text: "L 2") };
            var first = ReferenceLine("X1", "L 1");
            var changed = ReferenceLine("X2", "L 3");
            Assert.That(Compare(new[] { Schema, first, changed }, actual), Is.EqualTo(new[] { "X2" }));
            Assert.That(Compare(new[] { Schema, changed, first }, actual), Is.EqualTo(new[] { "<order>" }));
        }

        private static string DumpDirectory(string mode) => Path.Combine(Path.GetTempPath(), "ProjectL-D2-Forecast", mode);

        private static string ReferenceLine(string id, string recorded) =>
            FormattableString.Invariant($"{id}\t{recorded.Count(c => c == '\n') + 1}\t{EnemyAiBenchmarkFixtures.Hash(recorded)}");

        private static IReadOnlyList<string> Compare(string[] reference, IReadOnlyList<(string Id, string Text)> actual)
        {
            if (reference.Length == 0 || reference[0] != Schema)
                return new[] { "<schema>" };
            if (!reference.Skip(1).Select(line => line.Split('\t')[0]).SequenceEqual(actual.Select(s => s.Id)))
                return new[] { "<order>" };

            var mismatches = new List<string>();
            for (int i = 0; i < actual.Count; i++)
            {
                var (id, recorded) = actual[i];
                if (reference[i + 1] != ReferenceLine(id, recorded))
                    mismatches.Add(id);
            }

            return mismatches;
        }

        private static string Describe(IReadOnlyList<string> mismatches)
        {
            if (mismatches.Count == 0) return string.Empty;
            string message = $"동결 예보 불일치: {string.Join(", ", mismatches)}";
            string id = mismatches[0];
            if (id == "<schema>" || id == "<order>") return message;

            string baselinePath = Path.Combine(DumpDirectory("baseline"), id + ".txt");
            string currentPath = Path.Combine(DumpDirectory("current"), id + ".txt");
            if (!File.Exists(baselinePath) || !File.Exists(currentPath)) return message;

            string[] baseline = File.ReadAllLines(baselinePath);
            string[] current = File.ReadAllLines(currentPath);
            for (int i = 0; i < Math.Max(baseline.Length, current.Length); i++)
            {
                string before = i < baseline.Length ? baseline[i] : "<EOF>";
                string after = i < current.Length ? current[i] : "<EOF>";
                if (before != after)
                    return $"{message}\n{id} {i + 1}번째 줄\n기준: {before}\n현재: {after}";
            }

            return message;
        }

        private static string Record((string Id, CombatCommandInput Input, bool FullBoard) scenario)
        {
            var input = scenario.Input;
            using var builder = new StageHazardForecast.Builder(input);
            var forecast = EnemyHazardForecastTests.Finish(builder);
            var units = input.Characters.Where(c => c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead)
                .OrderBy(c => c.EntityId.Value).ToArray();
            var cells = CellsFor(scenario.FullBoard, input, forecast).ToArray();
            var lines = new List<string> { FormattableString.Invariant($"L {forecast.LastBoundaryCount}") };

            for (int i = 0; i < forecast.Facts.Count; i++)
            {
                var f = forecast.Facts[i];
                lines.Add(FormattableString.Invariant($"F {i} {f.Id.Value} {f.Key} {f.BoundaryCount} {Cell(f.Cell)} {(int)f.Gaps}"));
            }

            foreach (var unit in units)
                foreach (var cell in cells)
                {
                    var exposure = forecast.Evaluate(unit, Array.Empty<CellCoord>(), cell);
                    lines.Add(FormattableString.Invariant($"E {unit.EntityId.Value} {Cell(cell)} {Exposure(exposure)}"));
                }

            var directions = new[] { ("Right", CellCoord.Right), ("Up", CellCoord.Up), ("Left", CellCoord.Left), ("Down", CellCoord.Down) };
            foreach (var unit in units)
            {
                if (!unit.Anchor.HasValue) continue;
                foreach (var (direction, step) in directions)
                {
                    var path = new List<CellCoord> { unit.Anchor.Value };
                    for (int length = 1; length <= 3; length++)
                    {
                        var endpoint = path[^1] + step;
                        if (!input.State.IsInside(endpoint)) break;
                        path.Add(endpoint);
                        var exposure = forecast.Evaluate(unit, path, endpoint);
                        lines.Add(FormattableString.Invariant($"P {unit.EntityId.Value} {direction} {length} {Exposure(exposure)}"));
                    }
                }
            }

            foreach (var unit in units)
                foreach (var cell in cells)
                    lines.Add(FormattableString.Invariant($"G {unit.EntityId.Value} {Cell(cell)} {(int)forecast.EntryGaps(unit, cell)}"));

            var attackers = units.Where(c => c.Owner == Owner.Enemy && c.Anchor.HasValue).Select(c => c.Anchor.Value);
            var primaries = units.Where(c => c.Owner == Owner.Player).SelectMany(c => c.OccupiedCells).ToArray();
            long current = input.State.Turn.CompletedControllerTurnCount;
            foreach (var attacker in attackers)
                foreach (var primary in primaries)
                    for (long boundary = current; boundary <= forecast.LastBoundaryCount; boundary++)
                    {
                        bool? allowed = forecast.CanDesignateAt(attacker, primary, boundary);
                        string result = allowed.HasValue ? (allowed.Value ? "true" : "false") : "null";
                        lines.Add(FormattableString.Invariant($"D {Cell(attacker)} {Cell(primary)} {boundary} {result}"));
                    }

            return string.Join("\n", lines);
        }

        private static string Cell(CellCoord? cell) =>
            cell.HasValue ? FormattableString.Invariant($"{cell.Value.X}:{cell.Value.Y}") : "-";

        private static string Exposure(HazardExposure exposure)
        {
            string evidence = string.Join(";", exposure.Evidence.Select(f =>
                FormattableString.Invariant($"{f.Id.Value}/{f.Key}/{f.BoundaryCount}/{Cell(f.Cell)}")));
            int additionalBind = exposure.AdditionalBindAtNextOpportunity ? 1 : 0;
            return FormattableString.Invariant($"{exposure.KnownHpLoss} {exposure.PossibleHpLoss} {exposure.BindEndCount} {exposure.PossibleBindEndCount} {additionalBind} {(int)exposure.Gaps} [{evidence}]");
        }

        private static IEnumerable<CellCoord> CellsFor(bool fullBoard, CombatCommandInput input, StageHazardForecast forecast)
        {
            var occupied = input.Characters.SelectMany(c => c.OccupiedCells).ToArray();
            var factCells = new HashSet<CellCoord>(forecast.Facts.Where(f => f.Cell.HasValue).Select(f => f.Cell.Value));
            for (int y = 0; y < input.State.BoardHeight; y++)
                for (int x = 0; x < input.State.BoardWidth; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (fullBoard || factCells.Contains(cell) || occupied.Any(c => Math.Abs(c.X - x) <= 2 && Math.Abs(c.Y - y) <= 2))
                        yield return cell;
                }
        }

        private static IEnumerable<(string Id, CombatCommandInput Input, bool FullBoard)> Scenarios()
        {
            foreach (string id in EnemyAiBenchmarkFixtures.Ids)
                foreach (int seed in EnemyAiBenchmarkFixtures.Seeds)
                    yield return (FormattableString.Invariant($"B-{id}-{seed}"), EnemyAiBenchmarkFixtures.Build(id, seed), seed == 1);

            var targeted = new (string Id, Func<CombatCommandInput> Build)[]
            {
                ("T01-legacy-registry", LegacyRegistry),
                ("T02-main-death-cutoff", MainDeathCutoff),
                ("T03-railway-batch", RailwayBatch),
                ("T04-rockfall-bind-disarm", RockfallBindDisarm),
                ("T05-tornado-railway", TornadoRailway),
                ("T06-tornado-railway-immune", ImmuneTornadoRailway),
                ("T07-tornado-haboob", TornadoHaboob),
                ("T08-meteor", Meteor),
                ("T09-chain-unwarned", UnwarnedChain),
                ("T10-chain-warned", WarnedChain),
                ("T11-chain-warned-wall", BlockedChain),
                ("T12-rockfall-meteor-chain", RockfallMeteorChain)
            };
            foreach (var (id, build) in targeted)
            {
                var input = build();
                input.State.Gimmicks.ValidateDefinitions(input.Battle.GimmickDefinitions, input.State.BoardWidth, input.State.BoardHeight);
                yield return (id, input, true);
            }
        }

        private static CombatCommandInput LegacyRegistry()
        {
            var definitions = new StageGimmickSpec[] {
                new RockfallGimmickSpec(), new HaboobGimmickSpec(initialAnchor: new CellCoord(3, 3)),
                new RailwayGimmickSpec(5, 2), new TornadoGimmickSpec(new[] {
                    new TornadoMemberSpec(71, new[] { Owner.Enemy, Owner.Player }, new CellCoord(2, 2), 1) }) };
            return EnemyHazardForecastTests.Input(definitions, warning: true);
        }

        private static CombatCommandInput MainDeathCutoff()
        {
            var input = EnemyHazardForecastTests.Input(new StageGimmickSpec[] { new RockfallGimmickSpec(), new RailwayGimmickSpec(5, 2) },
                warning: true).WithActor(new EntityId(2));
            input = AlignMainWithRail(input);
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            return WithState(input, new RockfallGimmickState(new StageGimmickId(1), RockfallGimmickPhase.Warning, 5, actor.OccupiedCells));
        }

        private static CombatCommandInput RailwayBatch() =>
            AlignMainWithRail(EnemyHazardForecastTests.Input(new StageGimmickSpec[] { new RailwayGimmickSpec(5, 2) },
                rails: new[] { new CellCoord(1, 3), new CellCoord(4, 3) }).WithActor(new EntityId(2)));

        private static CombatCommandInput AlignMainWithRail(CombatCommandInput input) =>
            CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId.Value == 10
                ? CombatCommandTestData.With(c, position: new CellCoord(1, 3))
                : c.EntityId.Value == 1 ? CombatCommandTestData.With(c, position: new CellCoord(0, 0)) : c).ToArray());

        private static CombatCommandInput RockfallBindDisarm()
        {
            var input = EnemyHazardForecastTests.Input(new StageGimmickSpec[] { new RockfallGimmickSpec(bindAffectedSideTurns: 2) },
                warning: true).WithActor(new EntityId(2));
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId).WithStatusEffects(
                new StatusEffectSet(new AppliedStatus[] { new ActionRestrictionStatus(StatusEffectKey.Disarm,
                    new EffectOriginKey(EffectOwnerKind.Item, 2, 999, "status"), 3) }));
            return CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == actor.EntityId ? actor : c).ToArray(),
                state: input.State.With(gimmicks: input.State.Gimmicks.Replace(new RockfallGimmickState(new StageGimmickId(1),
                    RockfallGimmickPhase.Warning, 5, actor.OccupiedCells))));
        }

        private static CombatCommandInput TornadoRailway() =>
            EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), new RailwayGimmickSpec(5, 2));

        private static CombatCommandInput ImmuneTornadoRailway()
        {
            var input = TornadoRailway();
            var profiles = input.Profiles.Select(p =>
            {
                if (p.Definition.Key != EntityKey.Unit_Demon) return p;
                var d = p.Definition;
                return new CombatAttackProfile(new UnitSpec(d.Key, d.Role, d.FootprintWidth, d.FootprintHeight,
                    d.FootprintLocalCells.ToArray(), d.MaxHealth, d.MoveMethod, d.AttackRange, d.CategoryKey,
                    d.AttackPower, d.PhysicalDefense, d.Priority, d.Traits.ToArray(), d.OwnerEligibility,
                    behavior: new UnitBehaviorSpec(true, true, true)), p.Method);
            }).ToArray();
            return CombatCommandTestData.With(input, profiles: profiles);
        }

        private static CombatCommandInput TornadoHaboob() =>
            EnemyCombinedHazardAssessmentTests.Input(EnemyCombinedHazardAssessmentTests.Tornado(), EnemyCombinedHazardAssessmentTests.Haboob());

        private static CombatCommandInput Meteor() =>
            WithState(EnemyHazardForecastTests.Input(new[] { MeteorSpec() }), MeteorState(new StageGimmickId(1)));

        private static CombatCommandInput UnwarnedChain() => EnemyHazardForecastTests.Input(new[] { ChainSpec() });

        private static CombatCommandInput WarnedChain() =>
            WithState(UnwarnedChain(), new LavaChainGimmickState(new StageGimmickId(1), new CellCoord(6, 0), 5, true, CellCoord.Up));

        private static CombatCommandInput BlockedChain() => LavaChainGimmickTests.Walls(WarnedChain(), new CellCoord(6, 3));

        private static CombatCommandInput RockfallMeteorChain() =>
            WithState(EnemyHazardForecastTests.Input(new StageGimmickSpec[] { new RockfallGimmickSpec(), MeteorSpec(), ChainSpec() },
                warning: true), MeteorState(new StageGimmickId(2)));

        private static CombatCommandInput WithState(CombatCommandInput input, StageGimmickState state) =>
            CombatCommandTestData.With(input, state: input.State.With(gimmicks: input.State.Gimmicks.Replace(state)));

        private static LavaChainGimmickSpec ChainSpec() => new(new CellCoord(6, 0), 3, 1, 1);

        private static MeteorGimmickSpec MeteorSpec() => new(4, 2, 2, 4, 3, 60, 3, 4);

        private static MeteorGimmickState MeteorState(StageGimmickId id) =>
            new(id, 6, new[] { new MeteorFootprint(6, 1, Square(0, 0)), new MeteorFootprint(6, 2, Square(5, 5)) },
                new[] { new MeteorFlameArea(new MeteorFootprint(4, 1, Square(0, 5)), 8) });

        private static CellCoord[] Square(int x, int y) =>
            (from row in Enumerable.Range(y, 3) from column in Enumerable.Range(x, 3) select new CellCoord(column, row)).ToArray();
    }
}
