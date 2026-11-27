using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.StageMap;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;

namespace ProjectL.Tests.Core
{
    public sealed class ChapterStagePlacementTests
    {
        private static ChapterStagePool Pool(ChapterStageKind kind, int weight, int minimum, params int[] keys)
            => new(new ChapterStageDistributionRule(kind, weight, minimum, 1), keys);

        private static ChapterGraphSpec Spec(int seed, ChapterStagePool[] pools, int depth = 4, int width = 2,
            int minWidth = 2, ChapterStagePin pin = null, int first = 0)
            => new(depth, width, minWidth, true, seed, ChapterGraphConnection.Nearest, 1, 1, 0, pools, 951, pin, first);

        [Test]
        public void DistinctShopKeysCanShareAColumnAndReturnAtTheNextDepth()
        {
            var pools = new[] { Pool(ChapterStageKind.Shop, 1, 0, 71, 73) };
            for (int seed = 0; seed < 32; seed++)
            {
                var graph = ChapterGraphGenerator.Generate(Spec(seed, pools, depth: 5));
                foreach (int depth in new[] { 2, 3 })
                    Assert.That(graph.Where(n => n.Depth == depth).Select(n => n.StageKey),
                        Is.EquivalentTo(new[] { 71, 73 }), $"seed {seed}, depth {depth}");
            }
        }

        [Test]
        public void ExhaustedShopFallsBackToRepeatableCombat()
        {
            var pools = new[] { Pool(ChapterStageKind.Shop, 10000, 1, 71), Pool(ChapterStageKind.Combat, 1, 0, 51) };
            var graph = ChapterGraphGenerator.Generate(Spec(0, pools, width: 3, minWidth: 3));
            Assert.That(graph.Where(n => n.Depth == 2).Select(n => n.StageKey), Is.EquivalentTo(new[] { 71, 51, 51 }));
        }

        [Test]
        public void RecoveryMinimumMustLeaveTheSingleColumnForShop()
        {
            var pools = new[] { Pool(ChapterStageKind.Shop, 1, 0, 71), Pool(ChapterStageKind.Recovery, 0, 1, 83) };
            for (int seed = 0; seed < 128; seed++)
            {
                var graph = ChapterGraphGenerator.Generate(Spec(seed, pools));
                Assert.That(graph.Single(n => n.Depth == 1).StageKey, Is.EqualTo(71), $"seed {seed}");
                Assert.That(graph.Where(n => n.Depth == 2).Select(n => n.StageKey),
                    Is.EquivalentTo(new[] { 71, 83 }), $"seed {seed}");
            }
        }

        [Test]
        public void ValidationRejectsTheWiderColumnEvenWhenMinimumWidthFits()
        {
            var pools = new[] { Pool(ChapterStageKind.Shop, 1, 0, 71) };
            var error = Assert.Throws<ArgumentException>(() => Spec(0, pools, minWidth: 1));
            Assert.That(error.Message, Does.Contain("깊이 2"));
        }

        [Test]
        public void MinimumCannotReuseASingleFacilityKeyInOneEligibleColumn()
        {
            var pools = new[] { Pool(ChapterStageKind.Combat, 1, 0, 51),
                new ChapterStagePool(new ChapterStageDistributionRule(ChapterStageKind.Shop, 0, 2, 2), new[] { 71 }) };
            var error = Assert.Throws<ArgumentException>(() => Spec(0, pools));
            Assert.That(error.Message, Does.Contain("Shop"));
        }

        [TestCase(3, 71)]
        [TestCase(4, 71)]
        [TestCase(2, 51)]
        public void PinAndFirstStageExcludeOnlyTheirActualKeys(int nodeId, int pinKey)
        {
            var pin = new ChapterStagePin(new StageNodeId(nodeId), new StageKey(pinKey));
            var pools = new[] { Pool(ChapterStageKind.Shop, 10000, 0, 71, 73), Pool(ChapterStageKind.Combat, 1, 0, 51) };
            var graph = ChapterGraphGenerator.Generate(Spec(0, pools, pin: pin, first: 71));
            Assert.That(graph.Single(n => n.Depth == 1).StageKey, Is.EqualTo(nodeId == 2 ? 51 : 71));
            Assert.That(graph.Single(n => n.NodeId == nodeId).StageKey, Is.EqualTo(pinKey));
            Assert.That(graph.Where(n => n.Depth == 2).Select(n => n.StageKey),
                Is.EquivalentTo(new[] { 73, nodeId == 2 ? 51 : 71 }));
        }

        [Test]
        public void PinUsesTheSeededWidthsWhenAWiderColumnWouldNeedItsRecoveryReservation()
        {
            var pools = new[] { Pool(ChapterStageKind.Shop, 1, 1, 71),
                new ChapterStagePool(new ChapterStageDistributionRule(ChapterStageKind.Recovery, 0, 1, 2), new[] { 83 }),
                new ChapterStagePool(new ChapterStageDistributionRule(ChapterStageKind.Enhancement, 1, 0, 3), new[] { 87 }) };
            var pin = new ChapterStagePin(new StageNodeId(5), new StageKey(83));
            var graph = ChapterGraphGenerator.Generate(Spec(1, pools, depth: 6, minWidth: 1, pin: pin));
            Assert.That(graph.Single(n => n.Depth == 2).StageKey, Is.EqualTo(71));
            Assert.That(graph.Single(n => n.NodeId == 5).StageKey, Is.EqualTo(83));
            var error = Assert.Throws<ArgumentException>(() =>
                ChapterGraphGenerator.Generate(Spec(0, pools, depth: 6, minWidth: 1, pin: pin)));
            Assert.That(error.Message, Does.Contain("깊이 2"));
        }

        [Test]
        public void RepeatReductionKeepsDistinctShopCapacityAndAcceptsLegalImprovements()
        {
            int improved = 0;
            for (int seed = 0; seed < 64; seed++)
            {
                ChapterGraphSpec Create(bool reduce) => Spec(seed, new[] { Pool(ChapterStageKind.Combat, 1, 0, 51),
                    new ChapterStagePool(new ChapterStageDistributionRule(ChapterStageKind.Shop, 0, 4, 2, reduce),
                        new[] { 71 }) }, depth: 8, pin: new ChapterStagePin(new StageNodeId(2), new StageKey(51)));
                var before = ChapterGraphGenerator.Generate(Create(false));
                var after = ChapterGraphGenerator.Generate(Create(true));
                var shops = after.Where(n => n.StageKey == 71).ToArray();
                Assert.That(shops.Length, Is.EqualTo(4));
                Assert.That(shops.Select(n => n.Depth), Is.Unique);
                Assert.That(shops.All(n => n.Depth >= 2), Is.True);
                Assert.That(after.Single(n => n.NodeId == 2).StageKey, Is.EqualTo(51));
                Assert.That(after.Select(n => (n.NodeId, n.Depth, n.WidthIndex, string.Join(",", n.NextNodeIds))),
                    Is.EqualTo(before.Select(n => (n.NodeId, n.Depth, n.WidthIndex, string.Join(",", n.NextNodeIds)))));
                int Score(System.Collections.Generic.IReadOnlyList<ChapterGraphNode> nodes)
                {
                    var ids = nodes.Where(n => n.StageKey == 71).ToDictionary(n => n.NodeId);
                    return ids.Values.Sum(n => n.NextNodeIds.Where(ids.ContainsKey)
                        .Sum(next => 1 + ids[next].NextNodeIds.Count(ids.ContainsKey)));
                }
                Assert.That(Score(after), Is.LessThanOrEqualTo(Score(before)));
                if (Score(after) < Score(before)) improved++;
            }
            Assert.That(improved, Is.Positive);
        }
    }
}
