using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Map.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase.InGameTable;
using ProjectL.Systems.DataBaseSystem.Queries.RenderDataBase;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase;
using ProjectL.Systems.Factory.Runtime.Buffer;
using ProjectL.Systems.Factory.Runtime.InGame.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;
using ProjectL.Systems.ServiceKeys.Runtime;
using ProjectL.Systems.ServiceKeys.Runtime.InGame;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.Development;
#endif

namespace ProjectL.Tests.CoreIntegration
{
    /// <summary>보스 클리어 → 액티브 스킬 강화 기회(설계 2026-11-22 BS1~BS6)를 실제 런타임 경로로 확인한다.</summary>
    public sealed class PlayerSkillUpgradeChanceTests
    {
        private static readonly StageNodeId BossNode = new(2);

        [Test]
        public void BossClearIntoNextChapter_GrantsChanceWithTheChapterSwitch()
        {
            using var game = new Game(nextChapterKey: 2);
            game.ClearBoss();

            var decision = game.Core.ChapterProgression.CompleteChapter(1, BossNode);

            Assert.That(decision.Accepted, Is.True, decision.FailureReason.ToString());
            Assert.That(decision.Kind, Is.EqualTo(ChapterContinuationKind.NextChapterSelected));
            Assert.That(game.Buffers.CurrentProgressReadSink.CurrentMapKey, Is.EqualTo(2));
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.For(1)));
            var availability = game.Core.Characters.ReadPlayerSkillUpgradeAvailability();
            Assert.That(availability.CanApply, Is.True, availability.FailureReason.ToString());
            Assert.That(availability.Chance, Is.EqualTo(PlayerSkillUpgradeChance.For(1)));
        }

        [Test]
        public void FinalBossClear_EndsTheRunWithoutAChance()
        {
            using var game = new Game(nextChapterKey: 0);
            game.ClearBoss();

            var decision = game.Core.ChapterProgression.CompleteChapter(1, BossNode);

            Assert.That(decision.Accepted, Is.True, decision.FailureReason.ToString());
            Assert.That(game.Core.ChapterProgression.Outcome, Is.EqualTo(RunOutcome.Victory));
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.None));
        }

        [Test]
        public void MainWithoutSkill_GetsNoChance()
        {
            using var game = new Game(nextChapterKey: 2, withSkill: false);
            game.ClearBoss();

            Assert.That(game.Core.ChapterProgression.CompleteChapter(1, BossNode).Accepted, Is.True);
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.None));
            var first = game.FirstNodeOf(2);
            Assert.That(game.Core.ChapterProgression.PrepareStageEntry(2, first).Accepted, Is.True);
        }

        [Test]
        public void AlreadyUpgradedMain_GetsNoChance()
        {
            using var game = new Game(nextChapterKey: 2);
            CoreIntegrationTestData.GrantPlayerSkillUpgradeChance(game.Buffers, 9);
            Assert.That(game.Apply(PlayerSkillUpgradeKey.Bloom).Succeeded, Is.True);
            game.ClearBoss();

            Assert.That(game.Core.ChapterProgression.CompleteChapter(1, BossNode).Accepted, Is.True);
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.None));
            Assert.That(game.Core.Characters.ReadPlayerSkillUpgradeAvailability().FailureReason,
                Is.EqualTo(PlayerSkillUpgradeFailureReason.AlreadyUpgraded));
        }

        [Test]
        public void HeldChance_IsNotReplacedByTheBossReward()
        {
            using var game = new Game(nextChapterKey: 2);
            game.ClearBoss();
            // 전투 밖에서 이미 기회를 들고 있는 경우다(운영에서는 진입 막기 때문에 생기지 않는다).
            CoreIntegrationTestData.GrantPlayerSkillUpgradeChance(game.Buffers, 7);

            Assert.That(game.Core.ChapterProgression.CompleteChapter(1, BossNode).Accepted, Is.True);
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.For(7)));
        }

        [Test]
        public void PendingChance_BlocksNodeEntryUntilTheUpgradeConsumesIt()
        {
            using var game = new Game(nextChapterKey: 2);
            game.ClearBoss();
            Assert.That(game.Core.ChapterProgression.CompleteChapter(1, BossNode).Accepted, Is.True);
            var first = game.FirstNodeOf(2);

            Assert.That(game.Core.ChapterProgression.PrepareStageEntry(2, first).FailureReason,
                Is.EqualTo(ChapterProgressionFailureReason.PendingPlayerSkillUpgrade));

            long before = game.Buffers.CharacterReadSink.RosterRevision;
            var applied = game.Apply(PlayerSkillUpgradeKey.Condemnation);

            Assert.That(applied.Succeeded, Is.True, applied.FailureReason.ToString());
            Assert.That(applied.RosterRevision, Is.EqualTo(before + 1));
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.None));
            Assert.That(game.Core.Characters.ReadPlayerSkillUpgradeAvailability().CurrentBranch,
                Is.EqualTo(PlayerSkillUpgradeKey.Condemnation));
            Assert.That(game.Core.ChapterProgression.PrepareStageEntry(2, first).Accepted, Is.True);
        }

        [Test]
        public void ApplyWithoutChance_IsRefusedAndChangesNothing()
        {
            using var game = new Game(nextChapterKey: 2);
            var availability = game.Core.Characters.ReadPlayerSkillUpgradeAvailability();
            Assert.That(availability.FailureReason, Is.EqualTo(PlayerSkillUpgradeFailureReason.NoUpgradeChance));
            Assert.That(availability.CanApply, Is.False);
            long before = game.Buffers.CharacterReadSink.RosterRevision;

            var applied = game.Apply(PlayerSkillUpgradeKey.Bloom);

            Assert.That(applied.FailureReason, Is.EqualTo(PlayerSkillUpgradeFailureReason.NoUpgradeChance));
            Assert.That(game.Buffers.CharacterReadSink.RosterRevision, Is.EqualTo(before));
            Assert.That(game.Core.Characters.ReadPlayerSkillUpgradeAvailability().CurrentBranch, Is.EqualTo(PlayerSkillUpgradeKey.None));
        }

        [Test]
        public void NewRun_DropsAnUnusedChance()
        {
            using var game = new Game(nextChapterKey: 2);
            CoreIntegrationTestData.GrantPlayerSkillUpgradeChance(game.Buffers);

            Assert.That(game.Core.RunStart.StartNewRun(1).Succeeded, Is.True);

            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.None));
        }

        [Test]
        public void EntryAvailabilityPublication_IsStaleOnceTheChanceChanges()
        {
            using var game = new Game(nextChapterKey: 2);
            var store = game.Buffers.StageEntryAvailabilityStore;
            Assert.That(store.TryPublish(store.Capture(1), new[] { BossNode.Value }), Is.True);
            Assert.That(game.Buffers.StageEntryAvailabilityReadSink.TryGetAvailable(1, out _), Is.True);

            CoreIntegrationTestData.GrantPlayerSkillUpgradeChance(game.Buffers);

            Assert.That(game.Buffers.StageEntryAvailabilityReadSink.TryGetAvailable(1, out _), Is.False);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Test]
        public void DevelopmentChapterJump_GivesNoChance()
        {
            using var game = new Game(nextChapterKey: 2, regularBeforeBoss: true, developmentTools: true);
            var regular = new StageNodeId(2);
            CoreIntegrationTestData.SelectStageForTest(game.Core.ChapterProgression, game.Buffers, 1, regular);
            game.Buffers.StageProgressWriteSink.SetClear(1, regular.Value, true);
            var tools = ((IDevelopmentStateProvider)game.Core).DevelopmentState;

            var result = tools.GoToNextChapter(tools.ReadContext());

            Assert.That(result.Applied, Is.True, result.Reason.ToString());
            Assert.That(game.Buffers.RunProgressReadSink.PlayerSkillUpgradeChance, Is.EqualTo(PlayerSkillUpgradeChance.None));
            Assert.That(game.Core.ChapterProgression.PrepareStageEntry(2, game.FirstNodeOf(2)).Accepted, Is.True);
        }
#endif

        private sealed class Game : IDisposable, IDeckEditAvailabilityRead
        {
            private readonly FrameworkRuntime _runtime;
            internal IInGameCoreSystemGroupService Core { get; }
            internal IBufferQuery Buffers { get; }

            internal Game(int nextChapterKey, bool withSkill = true, bool regularBeforeBoss = false, bool developmentTools = false)
            {
                var database = new TwoChapterData(nextChapterKey,
                    withSkill ? new PlayerSkillEndToEndTests.SkillTable(PlayerSkillKey.PowderBlossom) : null);
                var builder = new SystemBuilderHelper();
                BufferSystemFactory.Create().ExportServices(builder);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                InGameCoreSystemFactory.Create(deckEditAvailability: this, includeDevelopmentTools: developmentTools).ExportServices(builder);
#else
                InGameCoreSystemFactory.Create(deckEditAvailability: this).ExportServices(builder);
#endif
                _runtime = new FrameworkRuntime(builder.BuildSystemReader());
                try
                {
                    _runtime.InitData(database);
                    _runtime.PostBindService();
                    Core = _runtime.GetService(InGameSystemGroupServiceKey.Core);
                    Buffers = _runtime.GetService(BufferSystemKey.Buffer);
                    Assert.That(Core.RunStart.StartNewRun(1).Succeeded, Is.True);
                    Buffers.StageProgressWriteSink.Clear();
                    Buffers.StageProgressWriteSink.RegisterStages(1, regularBeforeBoss
                        ? new[] {
                            new StageProgressData(1, 0, 0, 0, new[] { 2 }),
                            new StageProgressData(2, TwoChapterData.Regular(1), 1, 0, new[] { 3 }, stageType: StageType.Combat, mapRole: StageMapRole.Regular),
                            new StageProgressData(3, TwoChapterData.Boss(1), 2, 0, Array.Empty<int>(), stageType: StageType.Combat, mapRole: StageMapRole.Boss) }
                        : new[] {
                            new StageProgressData(1, 0, 0, 0, new[] { BossNode.Value }),
                            new StageProgressData(BossNode.Value, TwoChapterData.Boss(1), 1, 0, Array.Empty<int>(), stageType: StageType.Combat, mapRole: StageMapRole.Boss) });
                    Assert.That(Core.ChapterProgression.EnterChapter(1).Accepted, Is.True);
                }
                catch
                {
                    _runtime.Shutdown();
                    throw;
                }
            }

            /// <summary>1장 보스 전투에 들어가 승리를 기록하고 전투를 정리한다. 경로 정책이 아니라 챕터 이어가기 입력을 만드는 준비다.</summary>
            internal void ClearBoss()
            {
                Assert.That(Core.BattleEntry.EnterBattle(1, BossNode).Accepted, Is.True);
                var completion = new BattleCompletionChanges(new CharacterChanges(Array.Empty<CharacterStateChange>(), Array.Empty<SoulCountChange>()),
                    new StageOutcomeSnapshot(StageOutcome.Victory, StageOutcomeReason.EnemyHeadquartersDestroyed),
                    ChapterProgressionResult.FinishStage(1, BossNode, new StageKey(TwoChapterData.Boss(1)), true));
                Assert.That(Buffers.BattleWriteSink.CompleteBattle(completion), Is.True);
                Buffers.BattleWriteSink.EndBattle();
            }

            internal PlayerSkillUpgradeApplyResult Apply(PlayerSkillUpgradeKey branch)
            {
                var availability = Core.Characters.ReadPlayerSkillUpgradeAvailability();
                return Core.Characters.TryApplyPlayerSkillUpgrade(availability.RunId, availability.RosterRevision, availability.MainId, branch);
            }

            internal StageNodeId FirstNodeOf(int chapterKey)
                => new(Buffers.StageProgressReadSink.GetStages(chapterKey).Single(node => node.IsStart).NextNodeIds.Single());

            public DeckEditAvailability ReadDeckEditAvailability() => new(DeckUnavailableReason.None);
            public void Dispose() => _runtime.Shutdown();
        }

        /// <summary>
        /// 두 챕터(1 → <c>nextChapterKey</c>)의 맵·스테이지와 액티브 스킬 표만 이 시험이 소유한다. 나머지 조회는 공용 시험 데이터에 맡긴다.
        /// 맵 모양은 개발용 <c>TemporaryCoreDatabase</c>와 같다(깊이 5·폭 1, 전투·상점·회복 각 하나와 보스).
        /// </summary>
        private sealed class TwoChapterData : IDataBaseQueryContext, IInGameQuery, IStageTableQuery, IStageMapTableQuery, IHasPlayerActiveSkillTable
        {
            private readonly CoreIntegrationTestData _inner = new(ConfiguredMovementBattle.Config);
            private readonly Dictionary<int, StageMapData> _maps = new();
            private readonly Dictionary<int, StageRootData> _stages = new();

            internal static int Regular(int chapter) => chapter * 100 + 1;
            internal static int Boss(int chapter) => chapter * 100 + 2;
            private static int Recovery(int chapter) => chapter * 100 + 20;
            private static int Shop(int chapter) => chapter * 100 + 30;

            internal TwoChapterData(int nextChapterKey, IPlayerActiveSkillTableQuery skills)
            {
                PlayerActiveSkills = skills;
                AddChapter(1, nextChapterKey);
                if (nextChapterKey > 0) AddChapter(nextChapterKey, 0);
            }

            private void AddChapter(int chapter, int next)
            {
                _maps[chapter] = new StageMapData(chapter, 5, 1, 1, false, 0, 0, 0, StageConnectionAlgorithm.Nearest, 1, 1, 42, false, next,
                    ChapterDistributionTestData.Rules((1, 0), (0, 1), (0, 1), (0, 0)));
                var combat = _inner.GetStage(1101).StageData;
                Add(new StageRootData(Regular(chapter), chapter, StageMapRole.Regular, combat));
                Add(new StageRootData(Boss(chapter), chapter, StageMapRole.Boss, combat));
                Add(ChapterDistributionTestData.RecoveryStage(Recovery(chapter), chapter));
                Add(ChapterDistributionTestData.ShopStage(Shop(chapter), chapter));
            }

            private void Add(StageRootData stage) => _stages[stage.StageKey] = stage;

            public IPlayerActiveSkillTableQuery PlayerActiveSkills { get; }
            public IInGameQuery InGameQuery => this;
            public IRenderQuery RenderQuery => _inner.RenderQuery;
            public IViewQuery ViewQuery => _inner.ViewQuery;
            public IStageMapTableQuery StageMapTableQuery => this;
            public IStageTableQuery StageTableQuery => this;
            public IFieldTableQuery FieldTableQuery => _inner.FieldTableQuery;
            public IUnitTableQuery UnitTableQuery => _inner.UnitTableQuery;
            public ITargetingMethodTableQuery TargetingMethodTableQuery => _inner.TargetingMethodTableQuery;
            public IStructureTableQuery StructureTableQuery => _inner.StructureTableQuery;
            public IEnemyLoadoutTableQuery EnemyLoadoutTableQuery => _inner.EnemyLoadoutTableQuery;
            public IPlayerLoadoutTableQuery PlayerLoadoutTableQuery => _inner.PlayerLoadoutTableQuery;
            public IUnitRosterTableQuery UnitRosterTableQuery => _inner.UnitRosterTableQuery;
            public IArtifactDefinitionTableQuery ArtifactDefinitionTableQuery => _inner.ArtifactDefinitionTableQuery;
            public ICategoryConfigTableQuery CategoryConfigTableQuery => _inner.CategoryConfigTableQuery;
            public IStageEconomyTableQuery StageEconomyTableQuery => _inner.StageEconomyTableQuery;
            public IRecoveryOptionTableQuery RecoveryOptionTableQuery => _inner.RecoveryOptionTableQuery;

            public StageRootData GetStage(int stageKey) => _stages[stageKey];
            public IReadOnlyList<StageRootData> GetStages(int mapKey)
                => _stages.Values.Where(s => s.MapKey == mapKey).OrderBy(s => s.StageKey).ToArray();
            public StageMapData GetStageMap(int mapKey) => _maps[mapKey];
            public IReadOnlyCollection<StageMapData> GetAllStageMaps() => _maps.Values.ToArray();
        }
    }
}
