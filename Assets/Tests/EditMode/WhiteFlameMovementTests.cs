using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.Core
{
    public sealed class WhiteFlameMovementTests
    {
        [Test]
        public void EverySubsetMatchesReferenceHeadingRandomStateAndProbeBudget()
        {
            var directions = new[] { CellCoord.Right, CellCoord.Up, CellCoord.Left, CellCoord.Down };
            for (int subset = 0; subset < 16; subset++)
            {
                var legal = directions.Where((d, i) => (subset & (1 << i)) != 0).ToArray();
                var cells = new HashSet<CellCoord>(legal.SelectMany(d => new[] { d, d + d }));
                for (uint seed = 0; seed < 32; seed++)
                {
                    uint expected = seed, actual = seed;
                    CellCoord? heading = legal.Length == 0 ? null :
                        legal[legal.Length == 1 ? 0 : EnvironmentRandomSequence.NextIndex(ref expected, legal.Length)];
                    int probes = 0;
                    var result = WhiteFlameMovement.ChooseHeading(CellCoord.Zero, c => { probes++; return cells.Contains(c); },
                        Array.Empty<CellCoord>(), ref actual);
                    Assert.That(result, Is.EqualTo(heading), $"subset={subset}, seed={seed}");
                    Assert.That(actual, Is.EqualTo(expected));
                    Assert.That(probes, Is.EqualTo(4 + legal.Length));
                }
            }
        }

        [Test]
        public void HeadingCandidatesUseNoManagedAllocations()
        {
            Func<CellCoord, bool> open = c => true;
            var reservations = Array.Empty<CellCoord>();
            uint random = 42;
            for (int i = 0; i < 10; i++) WhiteFlameMovement.ChooseHeading(CellCoord.Zero, open, reservations, ref random);
            long calibrationStart = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(new byte[4096]);
            if (GC.GetAllocatedBytesForCurrentThread() - calibrationStart < 4096) Assert.Ignore("할당 계측이 지원되지 않습니다.");
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) WhiteFlameMovement.ChooseHeading(CellCoord.Zero, open, reservations, ref random);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.That(bytes, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FirstWarningSeesChainHeadRegardlessOfDefinitionOrder(bool first)
        {
            var flame = new WhiteFlameGimmickSpec(1, new[] { CellCoord.Zero });
            var chain = new LavaChainGimmickSpec(CellCoord.Right, 3, 1, 1);
            var defs = first ? new StageGimmickSpec[] { flame, chain } : new StageGimmickSpec[] { chain, flame };
            var result = StageGimmickComposition.Initialize(Board(3, 1), defs);
            var member = result.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single().Flames.Single();
            Assert.That(member.Heading, Is.Null);
            Assert.That(member.IsBlack, Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RandomPlacementChecksCapacityBeforeDrawingAndReplaysWithStableIds(int available)
        {
            var walls = Enumerable.Range(available, 3 - available).Select(i => (MovementTileFact)new StaticTerrainFact(i + 1,
                new CellCoord(i, 0), StaticTerrainKind.Wall, true, Array.Empty<Owner>())).ToArray();
            var bindings = new EnvironmentSemanticBindings(walls.Select(t => t.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>());
            var state = Board(3, 1).With(environment: new MovementEnvironmentFacts(walls),
                environmentProgress: new EnvironmentProgressFacts(1, 4, 73));
            var defs = new StageGimmickSpec[] { new WhiteFlameGimmickSpec(3) };
            if (available < 3)
            {
                var error = Assert.Throws<InvalidOperationException>(() => StageGimmickComposition.Initialize(state, defs, bindings));
                Assert.That(error.Message, Does.Contain("3").And.Contain(available.ToString()));
                Assert.That(state.EnvironmentProgress.RandomState, Is.EqualTo(73u));
                Assert.That(state.Gimmicks.Entries, Is.Empty);
                return;
            }
            var prepared = StageGimmickComposition.Initialize(state, defs, bindings);
            var repeated = StageGimmickComposition.Initialize(state, defs, bindings);
            var members = ((WhiteFlameGimmickState)prepared.Gimmicks.Entries.Single()).Flames;
            Assert.That(members.Select(m => m.FlameId), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(members.Select(m => m.Cell).Distinct().Count(), Is.EqualTo(3));
            Assert.That(prepared.Gimmicks.SameValues(repeated.Gimmicks), Is.True);
            Assert.That(prepared.EnvironmentProgress.RandomState, Is.EqualTo(repeated.EnvironmentProgress.RandomState));
        }

        [Test]
        public void ExplicitPlacementReportsBadCoordinateAndReason()
        {
            var platform = new MovingPlatformFact(new MovingPlatformSpec(1, 1, PlatformAxis.Horizontal, CellCoord.Zero,
                CellCoord.Right, CellCoord.Zero, 1));
            var wall = new StaticTerrainFact(2, CellCoord.Right, StaticTerrainKind.Wall, true, Array.Empty<Owner>());
            var bindings = new EnvironmentSemanticBindings(new long[] { 1, 2 }, Array.Empty<long>(), Array.Empty<EntityId>());
            var board = Board(3, 1).With(environment: new MovementEnvironmentFacts(new MovementTileFact[] { platform, wall }),
                environmentProgress: new EnvironmentProgressFacts(1, 3, 42));
            foreach (var invalid in new[] { (CellCoord.Zero, "플랫폼"), (CellCoord.Right, "벽"), (new CellCoord(3, 0), "밖") })
            {
                var defs = new StageGimmickSpec[] { new WhiteFlameGimmickSpec(2, new[] { new CellCoord(2, 0), invalid.Item1 }) };
                var error = Assert.Throws<InvalidOperationException>(() => StageGimmickComposition.Initialize(board, defs, bindings));
                Assert.That(error.Message, Does.Contain($"({invalid.Item1.X}, {invalid.Item1.Y})").And.Contain(invalid.Item2));
                Assert.That(board.Gimmicks.Entries, Is.Empty);
            }
            var mismatch = Assert.Throws<ArgumentException>(() => new WhiteFlameGimmickSpec(3, new[] { CellCoord.Zero }));
            Assert.That(mismatch.Message, Does.Contain("3").And.Contain("1"));
            var duplicate = Assert.Throws<ArgumentException>(() => new WhiteFlameGimmickSpec(2, new[] { CellCoord.Right, CellCoord.Right }));
            Assert.That(duplicate.Message, Does.Contain("(1, 0)").And.Contain("중복"));
        }

        [Test]
        public void LaterFlameCanFollowVacatedCellButStaysWhenLeaderWasBlocked()
        {
            var defs = new StageGimmickSpec[] { new WhiteFlameGimmickSpec(2, new[] { new CellCoord(2, 0), CellCoord.Zero }) };
            var state = StageGimmickComposition.Initialize(Board(5, 1), defs);
            var flames = (WhiteFlameGimmickState)state.Gimmicks.Entries.Single();
            Assert.That(flames.Flames.Select(f => f.Heading), Is.EqualTo(new[] { CellCoord.Right, CellCoord.Right }));
            var source = CombatCommandTestData.With(CombatCommandTestData.Input(), state: state);
            Assert.That(WhiteFlameMovement.ResolveDestinations(source, flames), Is.EqualTo(new[] { new CellCoord(4, 0), new CellCoord(2, 0) }));
            var head = new LavaChainGimmickState(new StageGimmickId(2), new CellCoord(3, 0), 2);
            var blocked = CombatCommandTestData.With(source, state: state.With(gimmicks: new StageGimmickStateSet(new StageGimmickState[] { flames, head })));
            Assert.That(WhiteFlameMovement.ResolveDestinations(blocked, flames), Is.EqualTo(new[] { new CellCoord(2, 0), CellCoord.Zero }));
        }

        [Test]
        public void SharedIntermediateCellDoesNotReserveEitherDestination()
        {
            var board = Board(3, 3);
            var flames = new WhiteFlameGimmickState(new StageGimmickId(1), 1, new[] {
                new WhiteFlameMember(1, new CellCoord(0, 1), heading: CellCoord.Right),
                new WhiteFlameMember(2, new CellCoord(1, 0), heading: CellCoord.Up) });
            var input = CombatCommandTestData.With(CombatCommandTestData.Input(), state: board);
            Assert.That(WhiteFlameMovement.ResolveDestinations(input, flames), Is.EqualTo(new[] { new CellCoord(2, 1), new CellCoord(1, 2) }));
        }

        private static CombatCommandState Board(int width, int height) => new(width, height,
            CombatFlowPhase.PlayerInput, Array.Empty<StructureCombatFacts>(), new CombatTurnFacts(StagePhase.Combat,
                controllerPhase: CombatControllerPhase.Player, controllerTurnSequence: 1));
    }
}
