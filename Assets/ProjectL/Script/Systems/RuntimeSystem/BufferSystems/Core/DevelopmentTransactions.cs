#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Map;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Core
{
    internal interface IDevelopmentBufferWriteSink : IServiceModule
    {
        DevelopmentFailureReason TryGrantGold(DevelopmentContext expected, int expectedBalance, int finalBalance,
            CurrentShopData expectedVisit);
        DevelopmentFailureReason TryPublishProgress(DevelopmentProgressPreparation preparation);
        DevelopmentFailureReason TryPublishChapter(DevelopmentContext expected, StageSelectionData expectedSelection,
            IReadOnlyList<StageProgressData> expectedSourceStages, ChapterEntryPreparation entry);
        bool TryPublishStartAfterBoss(RunId runId, int clearedChapterKey, int chapterKey,
            IReadOnlyList<StageProgressData> generatedStages, PlayerSkillUpgradeChanceGrant grant);
    }

    internal interface IDevelopmentBufferProvider
    {
        IDevelopmentBufferWriteSink DevelopmentWriteSink { get; }
    }

    /// <summary>Core가 계산한 증가분을 원본 비교 후 설치한다. 지출 누계는 기존 재화 저장소가 유지한다.</summary>
    internal sealed class DevelopmentTransactions : IDevelopmentBufferWriteSink
    {
        private readonly IRunProgressBufferReadSink _run;
        private readonly ICurrentProgressBufferReadSink _current;
        private readonly ICombatStateBufferReadSink _combat;
        private readonly ICurrencyBufferReadSink _currency;
        private readonly ICurrencyBufferStore _store;
        private readonly IMapProgressBufferReadSink _maps;
        private readonly IMapProgressBufferStore _mapStore;
        private readonly IStageProgressBufferReadSink _stages;
        private readonly IStageProgressBufferStore _stageStore;
        private readonly ICurrentProgressBufferStore _currentStore;
        private readonly ICharacterBufferReadSink _characters;
        private readonly ProgressTransactions _progress;

        internal DevelopmentTransactions(IRunProgressBufferReadSink run, ICurrentProgressBufferReadSink current,
            ICombatStateBufferReadSink combat, ICurrencyBufferReadSink currency, ICurrencyBufferStore store,
            IMapProgressBufferReadSink maps, IMapProgressBufferStore mapStore, IStageProgressBufferReadSink stages,
            IStageProgressBufferStore stageStore, ICurrentProgressBufferStore currentStore, ProgressTransactions progress,
            ICharacterBufferReadSink characters)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));
            _currency = currency ?? throw new ArgumentNullException(nameof(currency));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _maps = maps ?? throw new ArgumentNullException(nameof(maps));
            _mapStore = mapStore ?? throw new ArgumentNullException(nameof(mapStore));
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
            _stageStore = stageStore ?? throw new ArgumentNullException(nameof(stageStore));
            _currentStore = currentStore ?? throw new ArgumentNullException(nameof(currentStore));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        }

        public DevelopmentFailureReason TryGrantGold(DevelopmentContext expected, int expectedBalance, int finalBalance,
            CurrentShopData expectedVisit)
        {
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            if (_run.RunId.IsEmpty) return DevelopmentFailureReason.NoActiveRun;
            var selection = _current.CurrentStage;
            if (_run.RunId != expected.RunId || _current.CurrentMapKey != expected.ChapterKey ||
                _current.HasSelection != expected.HasSelection ||
                (expected.HasSelection && (selection.NodeId != expected.NodeId.Value || selection.StageKey != expected.StageKey.Value)) ||
                _currency.Amount != expectedBalance)
                return DevelopmentFailureReason.StaleContext;
            if (_run.Outcome != RunOutcome.InProgress) return DevelopmentFailureReason.RunEnded;
            if (_combat.HasBattle) return DevelopmentFailureReason.BattleRetained;
            if (expectedBalance < 0 || finalBalance <= expectedBalance)
                return DevelopmentFailureReason.InvalidAmount;

            if (expectedVisit != null && (!ReferenceEquals(expectedVisit, _current.Shop) ||
                !BufferGuards.IsOpenTarget(_maps, _stages, expected.ChapterKey, expected.NodeId, expected.StageKey,
                    StageType.Shop, StageMapRole.Regular)))
                return DevelopmentFailureReason.StaleContext;

            CurrentShopData training = null;
            if (expectedVisit?.VisitKind == ShopVisitKind.Training)
            {
                if (expectedVisit.TrainingRosterRevision != _characters.RosterRevision)
                    return DevelopmentFailureReason.StaleContext;
                training = expectedVisit.WithTrainingBalance(_characters.Owned, finalBalance);
            }

            // 골드와 같은 방문의 구매 가능 상태를 모두 준비한 뒤 함께 설치합니다.
            int prepared = _store.PrepareAmount(expectedBalance, finalBalance);
            _store.InstallAmount(prepared);
            if (training != null) _currentStore.InstallPurchase(training);
            return DevelopmentFailureReason.None;
        }

        public DevelopmentFailureReason TryPublishProgress(DevelopmentProgressPreparation preparation)
        {
            if (preparation == null) throw new ArgumentNullException(nameof(preparation));
            var reason = CheckProgress(preparation);
            if (reason != DevelopmentFailureReason.None) return reason;
            if (preparation.BypassedNodes.Count == 0) return DevelopmentFailureReason.None;

            var clears = new List<PreparedStageClear>();
            foreach (var id in preparation.BypassedNodes)
                clears.Add(_stageStore.PrepareClear(preparation.Expected.ChapterKey, id.Value, true));
            var selection = _currentStore.PrepareDevelopmentSelection(preparation.Expected.ChapterKey,
                preparation.Expected.HasSelection, preparation.ExpectedSelection,
                preparation.FinalSelectedNodeId.Value, preparation.FinalSelectedStageKey, preparation.FinalSelectedStageName);

            // 모든 준비가 성공한 뒤 콜백·계산 없이 확정한다. 마지막 준비 실패도 앞선 통과 표시를 남기지 않는다.
            foreach (var clear in clears) _stageStore.InstallClear(clear);
            _currentStore.InstallSelection(selection);
            return DevelopmentFailureReason.None;
        }

        public DevelopmentFailureReason TryPublishChapter(DevelopmentContext expected, StageSelectionData expectedSelection,
            IReadOnlyList<StageProgressData> expectedSourceStages, ChapterEntryPreparation entry)
        {
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            if (expectedSourceStages == null) throw new ArgumentNullException(nameof(expectedSourceStages));
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (entry.ExpectedCurrentChapterKey != expected.ChapterKey || entry.ExpectedTargetChapterClear ||
                entry.TargetChapterKey == expected.ChapterKey)
                throw new ArgumentException("개발 챕터 이동에는 현재 챕터와 다른 미완료 대상이 필요합니다.", nameof(entry));

            var reason = CheckMapOrigin(expected, expectedSelection, expectedSourceStages, entry.ExpectedCurrentChapterClear);
            if (reason != DevelopmentFailureReason.None) return reason;
            if (!_maps.Maps.Any(map => map.MapKey == entry.TargetChapterKey && map.IsClear == entry.ExpectedTargetChapterClear) ||
                !ChapterContinuationPreparation.SameGraph(entry.ExpectedTargetStages, _stages.GetStages(entry.TargetChapterKey)))
                return DevelopmentFailureReason.StaleContext;

            _progress.InstallChapter(entry.TargetChapterKey, entry.GeneratedTargetStages);
            return DevelopmentFailureReason.None;
        }

        /// <summary>새 Run에서 이전 맵 클리어·다음 맵 진입·선택 가능한 보상을 함께 설치한다.</summary>
        public bool TryPublishStartAfterBoss(RunId runId, int clearedChapterKey, int chapterKey,
            IReadOnlyList<StageProgressData> generatedStages, PlayerSkillUpgradeChanceGrant grant)
        {
            if (generatedStages == null) throw new ArgumentNullException(nameof(generatedStages));
            if (generatedStages.Count == 0 || clearedChapterKey == chapterKey ||
                grant != null && grant.Grant.SourceChapterKey != clearedChapterKey)
                throw new ArgumentException("이전 챕터와 연결된 다음 챕터의 새 그래프 및 보상이 필요합니다.");
            if (runId.IsEmpty || _run.RunId != runId || _run.Outcome != RunOutcome.InProgress ||
                _current.HasMap || _current.HasSelection || _combat.HasBattle || _combat.Completion != null ||
                !_run.PlayerSkillUpgradeChance.IsEmpty || _maps.GetMap(clearedChapterKey).IsClear ||
                _maps.GetMap(chapterKey).IsClear || _stages.GetStages(chapterKey).Count != 0)
                return false;

            var clearedMap = _mapStore.PrepareClear(clearedChapterKey, true);
            _progress.InstallChapter(chapterKey, generatedStages, grant);
            _mapStore.InstallClear(clearedMap);
            return true;
        }

        private DevelopmentFailureReason CheckMapOrigin(DevelopmentContext expected, StageSelectionData expectedSelection,
            IReadOnlyList<StageProgressData> expectedStages, bool expectedMapClear)
        {
            if (_run.RunId.IsEmpty) return DevelopmentFailureReason.NoActiveRun;
            var selection = _current.CurrentStage;
            if (_run.RunId != expected.RunId || _current.CurrentMapKey != expected.ChapterKey ||
                _current.HasSelection != expected.HasSelection ||
                !selection.Equals(expectedSelection) ||
                (expected.HasSelection && (selection.NodeId != expected.NodeId.Value || selection.StageKey != expected.StageKey.Value)))
                return DevelopmentFailureReason.StaleContext;
            if (_run.Outcome != RunOutcome.InProgress) return DevelopmentFailureReason.RunEnded;
            if (_combat.HasBattle) return DevelopmentFailureReason.BattleRetained;
            if (!_maps.Maps.Any(map => map.MapKey == expected.ChapterKey && map.IsClear == expectedMapClear) ||
                !ChapterContinuationPreparation.SameGraph(expectedStages, _stages.GetStages(expected.ChapterKey)))
                return DevelopmentFailureReason.StaleContext;
            return DevelopmentFailureReason.None;
        }

        private DevelopmentFailureReason CheckProgress(DevelopmentProgressPreparation preparation)
        {
            var reason = CheckMapOrigin(preparation.Expected, preparation.ExpectedSelection,
                preparation.ExpectedStages, preparation.ExpectedMapClear);
            if (reason != DevelopmentFailureReason.None) return reason;

            var graph = preparation.ExpectedStages;
            if (!graph.Any(n => n.NodeId == preparation.TargetNodeId.Value && n.StageKey == preparation.TargetStageKey.Value))
                return DevelopmentFailureReason.StaleContext;
            var ids = preparation.BypassedNodes;
            if (ids.Distinct().Count() != ids.Count || ids.Any(id => id.IsEmpty || !graph.Any(n => n.NodeId == id.Value && !n.IsClear)))
                return DevelopmentFailureReason.StaleContext;
            if (ids.Count == 0)
                return preparation.FinalSelectedNodeId == null && preparation.FinalSelectedStageKey.IsEmpty && preparation.FinalSelectedStageName == null
                    ? DevelopmentFailureReason.None : DevelopmentFailureReason.StaleContext;
            if (preparation.FinalSelectedNodeId != ids[ids.Count - 1] ||
                !graph.Any(n => n.NodeId == preparation.FinalSelectedNodeId.Value.Value && n.StageKey == preparation.FinalSelectedStageKey.Value))
                return DevelopmentFailureReason.StaleContext;
            return DevelopmentFailureReason.None;
        }
    }
}
#endif
