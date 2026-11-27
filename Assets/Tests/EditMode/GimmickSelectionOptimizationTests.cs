using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.Core
{
    public sealed class GimmickSelectionOptimizationTests
    {
        private const string Folder = "docs/superpowers/reports/2026-11-18-gimmick-local-optimization-evidence";
        private const string Reference = Folder + "/selection-baseline.txt";
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static readonly StageGimmickId Id = new(1);

        [Test, Explicit("Captures the original selection behavior exactly once.")]
        public void CaptureOriginalBaseline()
        {
            if (Environment.GetEnvironmentVariable("PROJECTL_GIMMICK_OPT_PHASE") != "baseline")
                Assert.Ignore("기준 캡처는 baseline 모드에서만 실행합니다.");
            Assert.That(File.Exists(Reference), Is.False, "기존 동결 기준은 덮어쓰지 않습니다.");
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Reference, Characterize(), Utf8);
        }

        [Test]
        public void SelectionsAndRandomStateMatchOriginalBaseline()
        {
            Assert.That(File.Exists(Reference), Is.True, "최적화 전에 원본 기준을 캡처해야 합니다.");
            Assert.That(Characterize(), Is.EqualTo(File.ReadAllText(Reference)));
        }

        private static string Characterize()
        {
            var text = new StringBuilder("selection-schema-1\n");
            foreach (var board in new[] { (8, 8), (12, 10), (3, 3), (7, 3) })
            for (int mode = 0; mode < 3; mode++)
            for (uint seed = 0; seed < 24; seed++)
            {
                int width = board.Item1, height = board.Item2;
                var blocked = Blocked(width, height, mode);
                uint random = seed;
                var eruption = LavaEruptionGimmickRule.Plan(width, height, blocked,
                    new LavaEruptionGimmickSpec(3, 2, mode == 2 ? 2 : 1, 3, 3, 10, 200, 1), ref random);
                text.Append("E|").Append(width).Append(',').Append(height).Append('|').Append(mode).Append('|').Append(seed).Append('|');
                Cells(text, eruption);
                text.Append('|').Append(random).Append('\n');
                random = seed;
                var meteor = MeteorGimmickRule.Plan(width, height, blocked,
                    new MeteorGimmickSpec(4, 2, 2, 4, mode == 1 ? 1 : 3, 60, 3, 4), 4, ref random);
                text.Append("M|").Append(width).Append(',').Append(height).Append('|').Append(mode).Append('|').Append(seed).Append('|');
                foreach (var site in meteor)
                {
                    text.Append(site.Ordinal).Append('@').Append(site.ImpactBoundaryCount).Append(':');
                    Cells(text, site.Cells);
                    text.Append(';');
                }
                text.Append('|').Append(random).Append('\n');
            }
            foreach (var board in new[] { (4, 4), (5, 4), (8, 8), (12, 10) })
            for (uint seed = 0; seed < 24; seed++)
            {
                var spec = new HaboobGimmickSpec();
                var rule = new HaboobGimmickRule();
                var state = EmptyBoard(board.Item1, board.Item2);
                uint random = seed;
                var initial = (HaboobGimmickState)rule.Initialize(state, spec, Id, ref random);
                text.Append("H|").Append(board).Append('|').Append(seed).Append('|');
                Cells(text, initial.Cells);
                text.Append('|').Append(initial.NextBoundaryCount).Append('|').Append(random);
                var warned = new HaboobGimmickState(Id, HaboobGimmickPhase.RelocationWarning, 2, initial.Cells);
                state = state.With(gimmicks: new StageGimmickStateSet(new StageGimmickState[] { warned }),
                    environmentProgress: new EnvironmentProgressFacts(1, 1, random));
                var input = HaboobGimmickTests.At(HaboobGimmickTests.Input(spec, state), 2);
                var result = rule.TryAdvance(input, spec, Id, new StageGimmickBoundary(Owner.Enemy, 2));
                var after = (HaboobGimmickState)result.FinalState.Gimmicks.Get(Id);
                text.Append('>');
                Cells(text, after.Cells);
                text.Append('|').Append(after.NextBoundaryCount).Append('|').Append(result.FinalState.EnvironmentProgress.RandomState).Append('\n');
            }
            var source = LavaEruptionGimmickTests.World(CombatCommandTestData.Input());
            var centers = new[] { new CellCoord(2, 2), new CellCoord(5, 2), new CellCoord(3, 5) };
            var warnings = new LavaEruptionGimmickState(Id, 3, centers);
            foreach (var cancelled in new[] { Array.Empty<CellCoord>(), new[] { centers[0] }, centers })
            {
                text.Append("T|");
                Cells(text, cancelled);
                foreach (var target in LavaEruptionGimmickRule.CaptureTargets(source, warnings, cancelled))
                    text.Append('|').Append(target.RecipientId.Value).Append('@').Append(target.SourceCenter.X).Append(',').Append(target.SourceCenter.Y);
                text.Append('\n');
            }
            foreach (int radius in new[] { 1, 2, 3 })
            foreach (bool multiple in new[] { false, true })
            {
                var unit = source.Characters.Single(c => c.EntityId == source.ActorId);
                if (multiple) unit = unit.WithPlacement(unit.Area, unit.ReserveSlotIndex, unit.Anchor, unit.Rotation,
                    new[] { unit.Anchor.Value, unit.Anchor.Value + new CellCoord(1, 0) });
                var input = CombatCommandTestData.With(source, characters: source.Characters.Select(c => c.EntityId == unit.EntityId ? unit : c).ToArray());
                text.Append("L|").Append(radius).Append('|').Append(multiple).Append('|');
                Cells(text, LavaEruptionGimmickRule.LandingCandidates(input, unit, new CellCoord(3, 3), radius, new[] { new CellCoord(1, 1) }));
                text.Append('\n');
            }
            return text.ToString();
        }

        private static void Cells(StringBuilder text, IEnumerable<CellCoord> cells)
        {
            foreach (var cell in cells) text.Append(cell.X).Append(',').Append(cell.Y).Append('/');
        }

        private static HashSet<CellCoord> Blocked(int width, int height, int mode)
        {
            var cells = new HashSet<CellCoord>();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (mode == 1 && (x * 3 + y * 5) % 7 < 2 || mode == 2 && (x >= 6 || y >= 3))
                    cells.Add(new CellCoord(x, y));
            return cells;
        }

        private static CombatCommandState EmptyBoard(int width, int height) => new(width, height, CombatFlowPhase.PlayerInput,
            Array.Empty<StructureCombatFacts>(), new CombatTurnFacts(StagePhase.Combat, controllerPhase: CombatControllerPhase.Player, controllerTurnSequence: 1));

        private static Dictionary<string, Func<object>> Workloads()
        {
            var result = new Dictionary<string, Func<object>>();
            foreach (int size in new[] { 8, 32 })
            {
                var empty = new HashSet<CellCoord>();
                var blocked = Blocked(size, size, 1);
                var eruption = new LavaEruptionGimmickSpec(3, 2, 1, 3, 3, 10, 200, 1);
                var meteor = new MeteorGimmickSpec(4, 2, 2, 4, 3, 60, 3, 4);
                var board = EmptyBoard(size, size);
                var haboob = new HaboobGimmickSpec();
                var rule = new HaboobGimmickRule();
                result.Add("eruption-plan-" + size, () => { uint random = 123; return LavaEruptionGimmickRule.Plan(size, size, empty, eruption, ref random); });
                result.Add("meteor-plan-" + size, () => { uint random = 123; return MeteorGimmickRule.Plan(size, size, empty, meteor, 4, ref random); });
                result.Add("meteor-blocked-" + size, () => { uint random = 123; return MeteorGimmickRule.Plan(size, size, blocked, meteor, 4, ref random); });
                result.Add("haboob-initialize-" + size, () => { uint random = 123; return rule.Initialize(board, haboob, Id, ref random); });
            }
            var input = LavaEruptionGimmickTests.World(CombatCommandTestData.Input());
            var unit = input.Characters.Single(c => c.EntityId == input.ActorId);
            var warned = new LavaEruptionGimmickState(Id, 3, new[] { new CellCoord(2, 2), new CellCoord(5, 2), new CellCoord(3, 5) });
            result.Add("eruption-capture", () => LavaEruptionGimmickRule.CaptureTargets(input, warned, Array.Empty<CellCoord>()));
            result.Add("eruption-landing", () => LavaEruptionGimmickRule.LandingCandidates(input, unit, new CellCoord(3, 3), 3, Array.Empty<CellCoord>()));
            return result;
        }

    }
}
