#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.Factory.Runtime.Buffer;
using ProjectL.Systems.Factory.Runtime.Development;
using ProjectL.Systems.Factory.Runtime.InGame.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.StageSystem;
using ProjectL.Systems.ServiceKeys.Runtime;
using ProjectL.Systems.ServiceKeys.Runtime.InGame;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class DevelopmentChapterNavigationTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void AuthoredLinkInstallsTargetAtStartWithoutSettlingSource(bool retained)
        {
            using var game = new Game();
            var b = game.Buffers;
            var sourceNodes = b.StageProgressReadSink.GetStages(1).ToArray();
            var run = b.RunProgressReadSink.RunId;
            var roster = b.CharacterReadSink.Owned.ToArray();
            var inventory = b.ItemInventoryReadSink.Current;
            int gold = b.CurrencyReadSink.Amount;
            int fame = b.FameReadSink.Amount;
            var growth = game.Core.Characters.ReadTraitGrowthProgress();
            var completion = b.CombatStateReadSink.Completion;
            if (retained)
                b.StageProgressWriteSink.RegisterStages(2, game.Core.StageGeneratorSystem.PrepareGraph(2));
            var targetNodes = b.StageProgressReadSink.GetStages(2).ToArray();
            var origin = game.Tools.ReadContext();
            Assert.That(game.Core.ChapterProgression.EnterChapter(2).Accepted, Is.False);

            var result = game.Tools.GoToNextChapter(origin);

            Assert.That(result.Applied, Is.True, result.Reason.ToString());
            Assert.That(result.TargetChapterKey, Is.EqualTo(2));
            Assert.That(b.CurrentProgressReadSink.CurrentMapKey, Is.EqualTo(2));
            Assert.That(b.CurrentProgressReadSink.HasSelection, Is.False);
            Assert.That(b.MapProgressReadSink.GetMap(1).IsClear, Is.False);
            Assert.That(b.StageProgressReadSink.GetStages(1), Is.EqualTo(sourceNodes));
            var target = b.StageProgressReadSink.GetStages(2);
            if (retained) Assert.That(target, Is.EqualTo(targetNodes));
            var first = new StageNodeId(target.Single(node => node.IsStart).NextNodeIds.Single());
            Assert.That(game.Core.ChapterProgression.PrepareStageEntry(2, first).Accepted, Is.True);
            Assert.That(b.RunProgressReadSink.RunId, Is.EqualTo(run));
            Assert.That(b.RunProgressReadSink.Outcome, Is.EqualTo(RunOutcome.InProgress));
            Assert.That(b.RunProgressReadSink.Completion, Is.Null);
            Assert.That(b.CharacterReadSink.Owned, Is.EqualTo(roster));
            Assert.That(b.ItemInventoryReadSink.Current, Is.SameAs(inventory));
            Assert.That(b.CurrencyReadSink.Amount, Is.EqualTo(gold));
            Assert.That(b.FameReadSink.Amount, Is.EqualTo(fame));
            Assert.That(game.Core.Characters.ReadTraitGrowthProgress().Status, Is.EqualTo(growth.Status));
            Assert.That(b.CombatStateReadSink.Completion, Is.SameAs(completion));
            var after = new CoreIntegrationSnapshot(b);
            Assert.That(game.Tools.GoToNextChapter(origin).Reason, Is.EqualTo(DevelopmentFailureReason.StaleContext));
            after.AssertUnchanged(b);
        }

        [TestCase(false, 1)]
        [TestCase(true, 2)]
        public void AuthoredFinalLinkLeavesActiveRunAndSelectedMapIntact(bool linked, int startChapter)
        {
            using var game = new Game(linked, startChapter);
            AssertRefused(game, game.Tools, game.Tools.ReadContext(), DevelopmentFailureReason.NoNextChapter);
        }

        [Test]
        public void RetainedGraphWithAllFirstChoicesClearedDoesNotInstall()
        {
            using var game = new Game();
            var graph = game.Core.StageGeneratorSystem.PrepareGraph(2);
            game.Buffers.StageProgressWriteSink.RegisterStages(2, graph);
            foreach (int node in graph.Single(row => row.IsStart).NextNodeIds)
                game.Buffers.StageProgressWriteSink.SetClear(2, node, true);

            AssertRefused(game, game.Tools, game.Tools.ReadContext(), DevelopmentFailureReason.NoSelectableEntry);
        }

        [Test]
        public void ClearedTargetAndStaleSelectionAreRefused()
        {
            using var game = new Game();
            var original = game.Tools.ReadContext();
            game.Buffers.CurrentProgressWriteSink.SelectMap(2);
            game.Buffers.CurrentProgressWriteSink.SelectMap(1);
            AssertRefused(game, game.Tools, original, DevelopmentFailureReason.StaleContext);
            game.Buffers.MapProgressWriteSink.SetClear(2, true);
            AssertRefused(game, game.Tools, game.Tools.ReadContext(), DevelopmentFailureReason.TargetAlreadyCleared);
        }

        [TestCase(false, DevelopmentFailureReason.StaleContext)]
        [TestCase(true, DevelopmentFailureReason.Busy)]
        public void RunChangeOrFacilityDuringGraphPreparationPreventsInstall(bool busy, DevelopmentFailureReason reason)
        {
            using var game = new Game();
            var before = game.Tools.ReadContext();
            CoreIntegrationSnapshot afterInterruption = null;
            var tools = game.WithGraphHook(() =>
            {
                if (busy) game.Window = DeckUnavailableReason.InteractionOpen;
                else Assert.That(game.Core.RunStart.StartNewRun(1).Succeeded, Is.True);
                afterInterruption = new CoreIntegrationSnapshot(game.Buffers);
            });

            Assert.That(tools.GoToNextChapter(before).Reason, Is.EqualTo(reason));
            Assert.That(afterInterruption, Is.Not.Null);
            afterInterruption.AssertUnchanged(game.Buffers);
        }

        [Test]
        public void MalformedRetainedGraphIsRefusedBeforeInstall()
        {
            using var game = new Game();
            game.Buffers.StageProgressWriteSink.RegisterStages(2,
                new[] { new StageProgressData(1, 0, 0, 0, Array.Empty<int>()) });
            AssertRefused(game, game.Tools, game.Tools.ReadContext(), DevelopmentFailureReason.InvalidDefinition);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GraphOrClearFlagChangedDuringPreparationIsPreserved(bool registerTargetGraph)
        {
            using var game = new Game();
            var b = game.Buffers;
            var context = game.Tools.ReadContext();
            CoreIntegrationSnapshot afterChange = null;
            var tools = game.WithGraphHook(() =>
            {
                if (registerTargetGraph)
                    b.StageProgressWriteSink.RegisterStages(2, game.Core.StageGeneratorSystem.PrepareGraph(2));
                else
                    b.MapProgressWriteSink.SetClear(2, true);
                afterChange = new CoreIntegrationSnapshot(b);
            });

            Assert.That(tools.GoToNextChapter(context).Reason, Is.EqualTo(DevelopmentFailureReason.StaleContext));
            Assert.That(afterChange, Is.Not.Null);
            afterChange.AssertUnchanged(b);
        }

        [TestCase(0, DevelopmentFailureReason.DefinitionUnavailable)]
        [TestCase(1, DevelopmentFailureReason.InvalidDefinition)]
        [TestCase(2, DevelopmentFailureReason.TargetNotRegistered)]
        public void MissingInconsistentAndUnregisteredLinksHaveDistinctRefusals(int definitionKind, DevelopmentFailureReason reason)
        {
            using var game = new Game();
            var definition = definitionKind switch
            {
                0 => null,
                1 => ChapterContinuationDefinition.Final(2),
                _ => ChapterContinuationDefinition.Next(1, 3)
            };
            var tools = game.WithGraphHook(() => Assert.Fail("거절된 연결은 그래프를 준비하지 않습니다."),
                new FixedContinuation(definition));
            AssertRefused(game, tools, game.Tools.ReadContext(), reason);
        }

        private static void AssertRefused(Game game, IDevelopmentStateCommands tools, DevelopmentContext context,
            DevelopmentFailureReason reason)
        {
            var before = new CoreIntegrationSnapshot(game.Buffers);
            var result = tools.GoToNextChapter(context);
            Assert.That(result.Applied, Is.False);
            Assert.That(result.Reason, Is.EqualTo(reason));
            Assert.That(result.TargetChapterKey, Is.Null);
            before.AssertUnchanged(game.Buffers);
        }

        private sealed class Game : IDisposable, IDeckEditAvailabilityRead
        {
            private readonly FrameworkRuntime _runtime;
            private readonly ISystemServiceStoreReader _reader;
            internal IBufferQuery Buffers { get; }
            internal IInGameCoreSystemGroupService Core { get; }
            internal IDevelopmentStateCommands Tools { get; }
            internal DeckUnavailableReason Window { get; set; }

            internal Game(bool linked = true, int startChapter = 1)
            {
                var builder = new SystemBuilderHelper();
                BufferSystemFactory.Create().ExportServices(builder);
                InGameCoreSystemFactory.Create(deckEditAvailability: this, includeDevelopmentTools: true)
                    .ExportServices(builder);
                var services = builder.BuildSystemReader();
                _reader = services.ServiceStoreReader;
                _runtime = new FrameworkRuntime(services);
                try
                {
                    _runtime.InitData(new TemporaryCoreDatabase(linked));
                    _runtime.PostBindService();
                    Buffers = _runtime.GetService(BufferSystemKey.Buffer);
                    Core = _runtime.GetService(InGameSystemGroupServiceKey.Core);
                    Tools = ((IDevelopmentStateProvider)Core).DevelopmentState;
                    Assert.That(Core.RunStart.StartNewRun(1).Succeeded, Is.True);
                    Assert.That(Core.ChapterProgression.EnterChapter(startChapter).Accepted, Is.True);
                    int first = Buffers.StageProgressReadSink.GetStages(startChapter)
                        .Single(node => node.IsStart).NextNodeIds.Single();
                    CoreIntegrationTestData.SelectStageForTest(Core.ChapterProgression, Buffers, startChapter, new StageNodeId(first));
                    Buffers.StageProgressWriteSink.SetClear(startChapter, first, true);
                }
                catch
                {
                    _runtime.Shutdown();
                    throw;
                }
            }

            internal IDevelopmentStateCommands WithGraphHook(Action hook, IChapterContinuationSource continuationSource = null)
            {
                var definitions = (StageServiceManager)Core.StageServiceManager;
                var coordinator = new ChapterProgressionCoordinator(new HookedGenerator(Core.StageGeneratorSystem, hook),
                    definitions, Core.Characters, Core.Characters, continuationSource);
                coordinator.PostBindService(_reader);
                var tools = new DevelopmentStateService(Core.Characters, this, definitions, coordinator);
                tools.PostBindService(_reader);
                return tools;
            }

            public DeckEditAvailability ReadDeckEditAvailability() => new(Window);
            public void Dispose() => _runtime.Shutdown();
        }

        private sealed class FixedContinuation : IChapterContinuationSource
        {
            private readonly ChapterContinuationDefinition _definition;
            internal FixedContinuation(ChapterContinuationDefinition definition) => _definition = definition;
            public ChapterContinuationDefinition Read(int chapterKey) => _definition;
        }

        private sealed class HookedGenerator : IStageGeneratorSystem
        {
            private readonly IStageGeneratorSystem _inner;
            private readonly Action _hook;
            internal HookedGenerator(IStageGeneratorSystem inner, Action hook) { _inner = inner; _hook = hook; }

            public IReadOnlyList<StageProgressData> PrepareGraph(int mapKey, ChapterStagePin pin = null)
            {
                var graph = _inner.PrepareGraph(mapKey, pin);
                _hook();
                return graph;
            }
        }
    }
}
#endif
