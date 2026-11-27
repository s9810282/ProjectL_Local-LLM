using ProjectL.Systems.ServiceKeys.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Map.Item;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Map;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Chapter;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.StageSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
#endif

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem
{
    public interface IChapterProgressionCoordinator : IServiceModule
    {
        RunOutcome Outcome { get; }
        RunCompletionReceipt Completion { get; }
        ChapterContinuationResult CompleteChapter(int chapterKey, StageNodeId bossNodeId);
        ChapterProgressionResult EnterChapter(int chapterKey);
        /// <summary>
        /// pin이 있으면 새로 만드는 그래프의 노드 하나에 스테이지를 놓는다. 그래프가 이미 있거나 이어가기 갈래면 예외다.
        /// pin이 null이면 <see cref="EnterChapter(int)"/>와 같다.
        /// </summary>
        ChapterProgressionResult EnterChapter(int chapterKey, ChapterStagePin pin);
        /// <summary>
        /// 진입 규칙과 데이터를 확인한다. 현재 위치는 기록하지 않는다.
        /// 위치 기록은 전투·상점·회복 진입 서비스가 이 판단을 받아 각자의 준비→설치 거래로 한다.
        /// </summary>
        ChapterProgressionResult PrepareStageEntry(int chapterKey, StageNodeId targetNodeId);
        /// <summary>전투의 합동 게시에 사용할 진행 판단만 반환한다.</summary>
        ChapterProgressionResult PlanStageResolution(int chapterKey, StageOutcome outcome);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>개발용 새 Run에서 이전 보스 클리어 직후의 다음 챕터를 시작합니다.</summary>
    internal interface IDevelopmentChapterStart
    {
        ChapterProgressionResult EnterDevelopmentChapterAfterBoss(int clearedChapterKey, int chapterKey);
    }
#endif

    internal sealed class ChapterProgressionCoordinator :
        IChapterProgressionCoordinator, ISystemPostBindService, IExportSystemServices
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        , IDevelopmentChapterStart
#endif
    {
        private readonly IStageGeneratorSystem _generator;
        private readonly StageServiceManager _stageService;
        private readonly IChapterContinuationSource _continuationSource;
        private readonly ITraitGrowthAvailabilityRead _traitGrowth;
        private readonly IPlayerSkillUpgradeAvailabilityRead _playerSkillUpgrade;
        private ICurrentProgressBufferReadSink _currentRead;
        private IStageProgressBufferReadSink _stageRead;
        private IMapProgressBufferReadSink _mapRead;
        private IRunProgressBufferReadSink _runRead;
        private IBufferQuery _buffers;
        public RunOutcome Outcome { get { EnsureBound(); return _runRead.Outcome; } }
        public RunCompletionReceipt Completion { get { EnsureBound(); return _runRead.Completion; } }

        internal ChapterProgressionCoordinator(
            IStageGeneratorSystem generator,
            StageServiceManager stageService, ITraitGrowthAvailabilityRead traitGrowth,
            IPlayerSkillUpgradeAvailabilityRead playerSkillUpgrade, IChapterContinuationSource continuationSource = null)
        {
            _generator = generator ?? throw new ArgumentNullException(nameof(generator));
            _stageService = stageService ?? throw new ArgumentNullException(nameof(stageService));
            _traitGrowth = traitGrowth ?? throw new ArgumentNullException(nameof(traitGrowth));
            _playerSkillUpgrade = playerSkillUpgrade ?? throw new ArgumentNullException(nameof(playerSkillUpgrade));
            // 기본 원본은 챕터(맵) 데이터의 다음 챕터 키다. 개발·시험은 원본을 직접 넘긴다.
            _continuationSource = continuationSource ?? new StageMapChapterContinuationSource(stageService);
        }

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            IBufferQuery buffers = resolver.GetService(BufferSystemKey.Buffer);
            _buffers = buffers;
            _runRead = buffers.RunProgressReadSink;
            _currentRead = buffers.CurrentProgressReadSink;
            _stageRead = buffers.StageProgressReadSink;
            _mapRead = buffers.MapProgressReadSink;
        }

        public ChapterContinuationResult CompleteChapter(int chapterKey, StageNodeId bossNodeId)
            => ContinueChapter(chapterKey, bossNodeId, 0);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public ChapterProgressionResult EnterDevelopmentChapterAfterBoss(int clearedChapterKey, int chapterKey)
        {
            if (clearedChapterKey < 1) throw new ArgumentOutOfRangeException(nameof(clearedChapterKey));
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            EnsureBound();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            var runId = _runRead.RunId;
            if (runId.IsEmpty || _currentRead.HasMap || _buffers.CombatStateReadSink.HasBattle)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ContinuationRejected);

            var link = _continuationSource.Read(clearedChapterKey);
            if (link == null || link.ChapterKey != clearedChapterKey || link.Kind != ChapterContinuationDefinitionKind.NextChapter ||
                link.NextChapterKey != chapterKey)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ChapterMismatch);
            if (_mapRead.GetMap(clearedChapterKey).IsClear || _mapRead.GetMap(chapterKey).IsClear ||
                _stageRead.GetStages(chapterKey).Count != 0)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ContinuationRejected);

            var graphFailure = PrepareTargetGraph(chapterKey, Array.Empty<StageProgressData>(), out var generated);
            if (graphFailure == ChapterContinuationFailureReason.RunEnded) return RunEnded();
            if (graphFailure != ChapterContinuationFailureReason.None)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ContinuationRejected);
            var grant = PrepareUpgradeChanceGrant(clearedChapterKey);
            if (!(_buffers is IDevelopmentBufferProvider provider) || provider.DevelopmentWriteSink == null)
                throw new InvalidOperationException("개발용 보스 클리어 직후 시작에는 개발 Buffer 거래가 필요합니다.");
            bool installed = provider.DevelopmentWriteSink.TryPublishStartAfterBoss(
                runId, clearedChapterKey, chapterKey, generated, grant);
            return installed ? ChapterProgressionResult.EnterChapter(chapterKey)
                : ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ContinuationRejected);
        }

        internal DevelopmentChapterResult GoToNextDevelopmentChapter(DevelopmentContext expected,
            Func<DevelopmentContext, DevelopmentFailureReason> checkAdmission, IDevelopmentBufferWriteSink transactions)
        {
            EnsureBound();
            int source = expected.ChapterKey;
            if (source < 1) return DevelopmentChapterResult.Refused(DevelopmentFailureReason.InvalidTarget);

            var selection = _currentRead.CurrentStage;
            var maps = _mapRead.Maps.ToDictionary(map => map.MapKey, map => map.IsClear);
            if (!maps.TryGetValue(source, out bool sourceClear))
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.DefinitionUnavailable);
            // 연결 조회 전에 아직 모르는 대상 챕터의 그래프도 함께 포착한다.
            var graphs = maps.Keys.ToDictionary(key => key, key => _stageRead.GetStages(key).ToArray());
            var sourceGraph = graphs[source];

            ChapterContinuationDefinition definition;
            try { definition = _continuationSource.Read(source); }
            catch (NotSupportedException) { definition = null; }
            var reason = RecheckSource();
            if (reason != DevelopmentFailureReason.None) return DevelopmentChapterResult.Refused(reason);
            if (definition == null)
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.DefinitionUnavailable);
            if (definition.ChapterKey != source)
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.InvalidDefinition);
            if (definition.Kind == ChapterContinuationDefinitionKind.FinalChapter)
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.NoNextChapter);

            int target = definition.NextChapterKey;
            if (!maps.TryGetValue(target, out bool targetClear))
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.TargetNotRegistered);
            if (targetClear)
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.TargetAlreadyCleared);

            var targetGraph = graphs[target];
            IReadOnlyList<StageProgressData> generated = Array.Empty<StageProgressData>();
            ChapterContinuationFailureReason graphFailure;
            try { graphFailure = PrepareTargetGraph(target, targetGraph, out generated); }
            catch (KeyNotFoundException) { graphFailure = ChapterContinuationFailureReason.InvalidDefinition; }
            reason = RecheckSource();
            if (reason != DevelopmentFailureReason.None) return DevelopmentChapterResult.Refused(reason);
            if (graphFailure != ChapterContinuationFailureReason.None)
                return DevelopmentChapterResult.Refused(graphFailure == ChapterContinuationFailureReason.RunEnded
                    ? DevelopmentFailureReason.RunEnded : DevelopmentFailureReason.InvalidDefinition);

            var nodes = SnapshotNodes(targetGraph.Length == 0 ? generated : targetGraph);
            var start = nodes.Single(node => node.StageKey.IsEmpty);
            if (!start.NextNodeIds.Any(node => ChapterProgressionCommands.ClickNode(
                target, target, target, StageNodeId.Empty, targetClear, nodes, node).Accepted))
                return DevelopmentChapterResult.Refused(DevelopmentFailureReason.NoSelectableEntry);

            var entry = new ChapterEntryPreparation(source, sourceClear, target, targetClear, targetGraph, generated);
            reason = transactions.TryPublishChapter(expected, selection, sourceGraph, entry);
            return reason == DevelopmentFailureReason.None
                ? DevelopmentChapterResult.Success(target) : DevelopmentChapterResult.Refused(reason);

            DevelopmentFailureReason RecheckSource()
            {
                var admission = checkAdmission(expected);
                if (admission != DevelopmentFailureReason.None) return admission;
                return _currentRead.CurrentStage.Equals(selection) &&
                    _mapRead.Maps.Any(map => map.MapKey == source && map.IsClear == sourceClear) &&
                    ChapterContinuationPreparation.SameGraph(sourceGraph, _stageRead.GetStages(source))
                    ? DevelopmentFailureReason.None : DevelopmentFailureReason.StaleContext;
            }
        }
#endif

        private ChapterContinuationResult ContinueChapter(int chapterKey, StageNodeId bossNodeId, int expectedTarget)
        {
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            if (bossNodeId.IsEmpty) throw new ArgumentException("완료할 보스 노드가 필요합니다.", nameof(bossNodeId));
            EnsureBound();
            var admission = ContinuationAdmission(chapterKey, bossNodeId);
            if (admission != ChapterContinuationFailureReason.None) return ChapterContinuationResult.Reject(admission);

            var selected = _currentRead.CurrentStage;
            var completion = _buffers.CombatStateReadSink.Completion;
            // 경로 조회가 아직 모르는 대상 챕터를 바꿔도 감지할 수 있도록 값만 복사한다.
            var maps = _mapRead.Maps.ToDictionary(map => map.MapKey, map => map.IsClear);
            var graphs = maps.Keys.ToDictionary(key => key, key => _stageRead.GetStages(key).ToArray());
            var source = graphs[chapterKey];
            var bossFailure = ValidateBossDefinition(chapterKey, bossNodeId, selected, source);
            if (bossFailure != ChapterContinuationFailureReason.None) return ChapterContinuationResult.Reject(bossFailure);
            var liveFailure = ValidateContinuationOrigin(chapterKey, bossNodeId, selected, completion, source);
            if (liveFailure != ChapterContinuationFailureReason.None) return ChapterContinuationResult.Reject(liveFailure);

            ChapterContinuationDefinition definition;
            try { definition = _continuationSource.Read(chapterKey); }
            catch (NotSupportedException) { definition = null; }
            liveFailure = ValidateContinuationOrigin(chapterKey, bossNodeId, selected, completion, source);
            if (liveFailure != ChapterContinuationFailureReason.None) return ChapterContinuationResult.Reject(liveFailure);
            bool next = definition?.Kind == ChapterContinuationDefinitionKind.NextChapter;
            var decision = EvaluateContinuation(chapterKey, bossNodeId, definition, maps);
            if (!decision.Accepted) return decision;
            if (expectedTarget > 0 && (!next || decision.NextChapterKey != expectedTarget))
                return ChapterContinuationResult.Reject(next ? ChapterContinuationFailureReason.ChapterMismatch : ChapterContinuationFailureReason.InvalidDefinition);

            IReadOnlyList<StageProgressData> expectedGraph = Array.Empty<StageProgressData>();
            IReadOnlyList<StageProgressData> generated = Array.Empty<StageProgressData>();
            if (next)
            {
                expectedGraph = graphs[decision.NextChapterKey];
                var targetFailure = PrepareTargetGraph(decision.NextChapterKey, expectedGraph, out generated);
                if (targetFailure != ChapterContinuationFailureReason.None) return ChapterContinuationResult.Reject(targetFailure);
            }
            // 보스를 깨고 다음 챕터로 갈 때만 강화 기회를 판단한다. 챕터 선택과 같은 거래에서 설치된다.
            var upgradeChanceGrant = next ? PrepareUpgradeChanceGrant(chapterKey) : null;

            liveFailure = ValidateContinuationOrigin(chapterKey, bossNodeId, selected, completion, source);
            if (liveFailure != ChapterContinuationFailureReason.None) return ChapterContinuationResult.Reject(liveFailure);
            bool targetClear = false;
            if (next)
            {
                var target = _mapRead.Maps.FirstOrDefault(map => map.MapKey == decision.NextChapterKey);
                if (target.MapKey == 0) return ChapterContinuationResult.Reject(ChapterContinuationFailureReason.TargetNotRegistered);
                if (target.IsClear) return ChapterContinuationResult.Reject(ChapterContinuationFailureReason.TargetAlreadyCleared);
                if (!ChapterContinuationPreparation.SameGraph(expectedGraph, _stageRead.GetStages(decision.NextChapterKey)))
                    return ChapterContinuationResult.Reject(ChapterContinuationFailureReason.InvalidDefinition);
                targetClear = target.IsClear;
            }
            // 판정에 쓴 챕터 완료 상태를 함께 넘겨 Buffer가 규칙 없이 원본 일치만 확인하게 한다.
            _buffers.ChapterContinuationWriteSink.PublishContinuation(new ChapterContinuationPreparation(decision, selected,
                completion, source, expectedGraph, generated, _mapRead.GetMap(chapterKey).IsClear, targetClear,
                upgradeChanceGrant));
            return decision;
        }

        /// <summary>
        /// 보스 클리어로 줄 강화 기회다. 메인에 스킬이 있고, 아직 강화하지 않았고, 기회가 없을 때만 준다(쓸 수 없는 기회는 만들지 않음).
        /// 판단과 Buffer가 비교할 원본(기회·로스터 판 번호)은 같은 가용성 결과 하나에서 가져온다.
        /// </summary>
        private PlayerSkillUpgradeChanceGrant PrepareUpgradeChanceGrant(int chapterKey)
        {
            var availability = _playerSkillUpgrade.ReadPlayerSkillUpgradeAvailability();
            return PlayerSkillUpgradeChanceRules.ShouldGrant(availability.FailureReason)
                ? new PlayerSkillUpgradeChanceGrant(PlayerSkillUpgradeChance.For(chapterKey), availability.Chance, availability.RosterRevision)
                : null;
        }

        private ChapterContinuationFailureReason ValidateBossDefinition(int chapterKey, StageNodeId bossNodeId,
            StageSelectionData selected, IReadOnlyList<StageProgressData> source)
        {
            var sourceNode = source.Single(node => node.NodeId == bossNodeId.Value && node.StageKey == selected.StageKey);
            var root = _stageService.GetStage(selected.StageKey);
            if (root == null || root.StageKey != selected.StageKey || root.MapKey != chapterKey)
                return ChapterContinuationFailureReason.InvalidDefinition;
            if (root.StageData is not CombatStageDetail || root.MapRole != StageMapRole.Boss || sourceNode.NextNodeIds.Count != 0)
                return ChapterContinuationFailureReason.InvalidBoss;
            return ChapterContinuationFailureReason.None;
        }

        private ChapterContinuationResult EvaluateContinuation(int chapterKey, StageNodeId bossNodeId,
            ChapterContinuationDefinition definition, IReadOnlyDictionary<int, bool> maps)
        {
            bool next = definition?.Kind == ChapterContinuationDefinitionKind.NextChapter;
            // 지금 Buffer 사실과 조회 전 대상 맵 상태로 순수 판단을 만든다. 진입 조건도 같은 규칙이 다시 본다.
            var facts = ReadContinuationFacts(chapterKey, bossNodeId,
                targetRegistered: next && maps.ContainsKey(definition.NextChapterKey),
                targetClear: next && maps.TryGetValue(definition.NextChapterKey, out bool clear) && clear);
            return ChapterContinuationCommands.Complete(facts, definition);
        }

        /// <summary>
        /// 챕터 이어가기 규칙(<see cref="ChapterContinuationCommands"/>)이 판단할 사실을 Buffer에서 읽는다. 판단은 하지 않는다.
        /// 현재 챕터에서 요청한 보스 노드가 선택되지 않았으면 맵·노드 사실은 읽지 않고 거짓으로 둔다(규칙이 앞 조건에서 이미 거절한다).
        /// </summary>
        private ChapterContinuationFacts ReadContinuationFacts(int chapterKey, StageNodeId bossNodeId,
            bool targetRegistered = false, bool targetClear = false)
        {
            bool hasSelection = _currentRead.HasSelection;
            var selected = hasSelection ? _currentRead.CurrentStage : default;
            // 규칙이 앞 조건(챕터·선택·보스 노드)에서 거절하는 경우에는 맵·노드 원본을 읽지 않는다. 읽던 순서와 같다.
            bool reachesNode = _currentRead.CurrentMapKey == chapterKey && hasSelection && selected.NodeId == bossNodeId.Value;
            bool found = false;
            StageProgressData node = default;
            if (reachesNode)
                foreach (var candidate in _stageRead.GetStages(chapterKey))
                    if (candidate.NodeId == selected.NodeId && candidate.StageKey == selected.StageKey)
                    {
                        node = candidate;
                        found = true;
                        break;
                    }
            return new ChapterContinuationFacts(
                outcome: Outcome,
                requestedChapterKey: chapterKey,
                currentChapterKey: _currentRead.CurrentMapKey,
                requestedBossNodeId: bossNodeId,
                selectedNodeId: hasSelection && selected.NodeId > 0 ? new StageNodeId(selected.NodeId) : StageNodeId.Empty,
                selectedStageKey: hasSelection && selected.StageKey > 0 ? new StageKey(selected.StageKey) : StageKey.Empty,
                hasSelection: hasSelection,
                hasBattle: _buffers.CombatStateReadSink.HasBattle,
                sourceMapClear: reachesNode && _mapRead.GetMap(chapterKey).IsClear,
                sourceNodeClear: found && node.IsClear,
                isCombatBoss: found && StageNodeRoutes.IsBossCombat(node) && node.NextNodeIds.Count == 0,
                matchingVictory: hasSelection && ChapterContinuationCommands.IsMatchingVictory(
                    _buffers.CombatStateReadSink.Completion, chapterKey, selected.NodeId, selected.StageKey),
                targetRegistered: targetRegistered,
                targetClear: targetClear);
        }

        private ChapterContinuationFailureReason PrepareTargetGraph(int targetChapterKey,
            IReadOnlyList<StageProgressData> expectedGraph, out IReadOnlyList<StageProgressData> generated)
        {
            generated = Array.Empty<StageProgressData>();
            var map = _stageService.GetStageMap(targetChapterKey);
            if (map == null || map.MapKey != targetChapterKey)
                return ChapterContinuationFailureReason.InvalidDefinition;
            map.Validate();
            if (expectedGraph.Count == 0)
            {
                try { generated = _generator.PrepareGraph(targetChapterKey); }
                catch (InvalidOperationException) when (Outcome != RunOutcome.InProgress)
                { return ChapterContinuationFailureReason.RunEnded; }
            }
            var targetGraph = expectedGraph.Count == 0 ? generated : expectedGraph;
            return ValidateTargetGraph(map, targetGraph)
                ? ChapterContinuationFailureReason.None : ChapterContinuationFailureReason.InvalidDefinition;
        }

        // 진입 조건과 실패 사유의 원본은 순수 규칙이다. 여기서는 사실만 읽는다(설계 C1).
        private ChapterContinuationFailureReason ContinuationAdmission(int chapterKey, StageNodeId bossNodeId)
            => ChapterContinuationCommands.Admit(ReadContinuationFacts(chapterKey, bossNodeId));

        private ChapterContinuationFailureReason ValidateContinuationOrigin(int chapterKey, StageNodeId bossNodeId,
            StageSelectionData selected, ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.BattleCompletionChanges completion,
            IReadOnlyList<StageProgressData> source)
        {
            var admission = ContinuationAdmission(chapterKey, bossNodeId);
            if (admission != ChapterContinuationFailureReason.None) return admission;
            if (_currentRead.CurrentStage.StageKey != selected.StageKey || _currentRead.CurrentStage.StageName != selected.StageName)
                return ChapterContinuationFailureReason.StageMismatch;
            if (!ReferenceEquals(completion, _buffers.CombatStateReadSink.Completion)) return ChapterContinuationFailureReason.CompletionMismatch;
            if (!ChapterContinuationPreparation.SameGraph(source, _stageRead.GetStages(chapterKey))) return ChapterContinuationFailureReason.InvalidDefinition;
            return ChapterContinuationFailureReason.None;
        }

        private bool ValidateTargetGraph(StageMapData map, IReadOnlyList<StageProgressData> nodes)
        {
            if (nodes.Count == 0 || nodes.Select(n => n.NodeId).Distinct().Count() != nodes.Count) return false;
            var starts = nodes.Where(n => n.Depth == 0).ToArray();
            if (starts.Length != 1 || starts[0].StageKey != 0 || starts[0].WidthIndex != 0) return false;
            var bosses = nodes.Where(n => n.MapRole == StageMapRole.Boss && n.StageKey != 0).ToArray();
            if (bosses.Length != 1 || bosses[0].Depth != map.DepthCount - 1 || bosses[0].NextNodeIds.Count != 0 || !StageNodeRoutes.IsBossCombat(bosses[0]))
                return false;
            var byId = nodes.ToDictionary(n => n.NodeId);
            var incoming = new HashSet<int>();
            foreach (var node in nodes)
            {
                if (node.Depth < 0 || node.Depth >= map.DepthCount || node.WidthIndex >= map.WidthMax ||
                    (node.Depth < map.DepthCount - 1 && node.NextNodeIds.Count == 0)) return false;
                foreach (int id in node.NextNodeIds)
                {
                    if (!byId.TryGetValue(id, out var target) || target.Depth != node.Depth + 1) return false;
                    incoming.Add(id);
                }
                if (node.StageKey == 0) { if (node.Depth != 0) return false; continue; }
                var root = _stageService.GetStage(node.StageKey);
                if (root == null || root.StageKey != node.StageKey || root.MapKey != map.MapKey || root.StageType != node.StageType ||
                    root.MapRole != node.MapRole || root.StageData.StageType != root.StageType ||
                    (node.Depth == map.DepthCount - 1 ? root.MapRole != StageMapRole.Boss || root.StageData is not CombatStageDetail
                        : root.MapRole != StageMapRole.Regular)) return false;
                root.StageData.Validate();
            }
            return nodes.All(n => n.Depth == 0 || incoming.Contains(n.NodeId));
        }

        public ChapterProgressionResult EnterChapter(int chapterKey) => EnterChapter(chapterKey, null);

        public ChapterProgressionResult EnterChapter(int chapterKey, ChapterStagePin pin)
        {
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            EnsureBound();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            if (_currentRead.HasMap && _currentRead.CurrentMapKey != chapterKey)
            {
                if (pin != null)
                    throw new InvalidOperationException($"다음 챕터 이어가기에는 스테이지 고정을 쓸 수 없습니다. 챕터 {chapterKey}");
                if (!_currentRead.HasSelection) return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ContinuationRejected);
                var continuation = ContinueChapter(_currentRead.CurrentMapKey, new StageNodeId(_currentRead.CurrentStage.NodeId), chapterKey);
                if (continuation.Accepted) return ChapterProgressionResult.EnterChapter(chapterKey);
                return ChapterProgressionResult.Reject(continuation.FailureReason == ChapterContinuationFailureReason.RunEnded
                    ? ChapterProgressionFailureReason.RunEnded : continuation.FailureReason == ChapterContinuationFailureReason.ChapterMismatch
                    ? ChapterProgressionFailureReason.ChapterMismatch : ChapterProgressionFailureReason.ContinuationRejected);
            }
            MapProgressData requestedMap = _mapRead.GetMap(chapterKey);
            int currentChapterKey = _currentRead.CurrentMapKey;
            bool currentChapterClear = currentChapterKey > 0 &&
                _mapRead.GetMap(currentChapterKey).IsClear;
            var stages = _stageRead.GetStages(chapterKey).ToArray();
            IReadOnlyList<StageProgressData> generated = Array.Empty<StageProgressData>();
            ChapterProgressionResult decision = ChapterProgressionCommands.EnterChapter(
                chapterKey, currentChapterKey, currentChapterClear,
                requestedMap.IsClear, stages.Length > 0);

            if (decision.FailureReason == ChapterProgressionFailureReason.StageNotFound)
            {
                // 그래프는 만들기만 하고, 진입이 승인될 때 맵 선택과 같은 제안으로 등록한다.
                generated = _generator.PrepareGraph(chapterKey, pin);
                decision = ChapterProgressionCommands.EnterChapter(
                    chapterKey, currentChapterKey, currentChapterClear,
                    requestedMap.IsClear, generated.Count > 0);
            }
            if (pin != null && generated.Count == 0)
                throw new InvalidOperationException($"스테이지 고정은 새로 만드는 그래프에만 쓸 수 있습니다. 챕터 {chapterKey}");

            if (Outcome != RunOutcome.InProgress) return RunEnded();
            if (decision.Accepted)
                _buffers.ChapterProgressWriteSink.PublishChapterEntry(new ChapterEntryPreparation(
                    currentChapterKey, currentChapterClear, chapterKey, requestedMap.IsClear, stages, generated));
            return decision;
        }

        public ChapterProgressionResult PrepareStageEntry(int chapterKey, StageNodeId targetNodeId)
        {
            ChapterProgressionResult decision = EvaluateStageEntry(chapterKey, targetNodeId);
            if (decision.Accepted)
            {
                var stage = _stageService.ValidateEntry(decision.StageKey.Value);
                if (stage.StageData is ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Enhancement.EnhancementStageDetail { OpensTraining: false })
                    decision = ChapterProgressionResult.Reject(ChapterProgressionFailureReason.EnhancementShopUnavailable);
            }
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            if (decision.Accepted)
            {
                var fresh = EvaluateStageEntry(chapterKey, targetNodeId);
                if (!fresh.Accepted) return fresh;
                if (fresh.StageKey != decision.StageKey)
                    return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.StageMismatch);
            }
            return decision;
        }

        private ChapterProgressionResult EvaluateStageEntry(int chapterKey, StageNodeId targetNodeId)
        {
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            if (targetNodeId.IsEmpty) throw new ArgumentException("진입할 노드 ID가 필요합니다.", nameof(targetNodeId));
            EnsureBound();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            var growth = _traitGrowth.ReadTraitGrowthProgress();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            if (growth.Status == TraitGrowthProgressStatus.ChoiceRequired || growth.Status == TraitGrowthProgressStatus.AwaitingAcknowledgement)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.PendingTraitGrowth);
            // 진입 전 대기 선택의 조건과 순서(증강 → 스킬 강화)는 이 함수가 원본이다. View는 각 가용성 결과만 읽는다.
            // 여기서 읽는 사실은 진입 가능 노드 게시의 원본 도장(StageEntryAvailabilitySource)에도 있어야 한다.
            if (_playerSkillUpgrade.ReadPlayerSkillUpgradeAvailability().CanApply)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.PendingPlayerSkillUpgrade);
            bool isChapterClear = _mapRead.GetMap(chapterKey).IsClear;
            ChapterNodeProgress[] nodes = SnapshotNodes(chapterKey);
            StageNodeId fromNodeId = _currentRead.HasSelection
                ? new StageNodeId(_currentRead.CurrentStage.NodeId)
                : StageNodeId.Empty;
            return ChapterProgressionCommands.ClickNode(
                chapterKey, _currentRead.CurrentMapKey, chapterKey,
                fromNodeId, isChapterClear, nodes, targetNodeId);
        }

        /// <summary>외부 정의 조회가 끝난 뒤 성장 진행을 포함한 최신 진입 규칙을 다시 확인한다.</summary>
        internal ChapterProgressionResult RevalidateStageEntry(int chapterKey, StageNodeId targetNodeId)
            => EvaluateStageEntry(chapterKey, targetNodeId);

        public ChapterProgressionResult PlanStageResolution(int chapterKey, StageOutcome outcome)
        {
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            EnsureBound();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            MapProgressData map = _mapRead.GetMap(chapterKey);
            ChapterNodeProgress[] nodes = SnapshotNodes(chapterKey);
            bool hasEnteredStage = _currentRead.HasSelection;
            StageNodeId nodeId = hasEnteredStage
                ? new StageNodeId(_currentRead.CurrentStage.NodeId)
                : StageNodeId.Empty;
            StageKey stageKey = hasEnteredStage
                ? new StageKey(_currentRead.CurrentStage.StageKey)
                : StageKey.Empty;
            bool isBossStage = hasEnteredStage && _stageService.IsBossStage(stageKey.Value);
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            ChapterProgressionResult decision = ChapterProgressionCommands.ResolveStage(
                chapterKey, _currentRead.CurrentMapKey, chapterKey,
                hasEnteredStage, nodeId, stageKey, map.IsClear, nodes,
                outcome, isBossStage);
            return decision;
        }

        /// <summary>회복 서비스가 준비와 종류를 검증한 뒤 호출하며 현재 식별자를 다시 확인한다.</summary>
        internal ChapterProgressionResult CompleteRecoveryStage(
            int chapterKey, StageNodeId expectedNodeId, StageKey expectedStageKey)
        {
            var decision = PrepareRecoveryCompletion(chapterKey, expectedNodeId, expectedStageKey);
            if (decision.Accepted) _buffers.ChapterProgressWriteSink.PublishStageClear(chapterKey, expectedNodeId, expectedStageKey);
            return decision;
        }

        internal ChapterProgressionResult PrepareRecoveryCompletion(
            int chapterKey, StageNodeId expectedNodeId, StageKey expectedStageKey)
        {
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            if (expectedNodeId.IsEmpty || expectedStageKey.IsEmpty)
                throw new ArgumentException("완료할 회복 노드와 스테이지 키가 필요합니다.");
            EnsureBound();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            if (_currentRead.CurrentMapKey != chapterKey)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ChapterMismatch);
            if (!_currentRead.HasSelection)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.StageNotFound);
            var selected = _currentRead.CurrentStage;
            if (selected.NodeId != expectedNodeId.Value || selected.StageKey != expectedStageKey.Value)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.StageMismatch);

            ChapterProgressionResult decision = ChapterProgressionCommands.CompleteRecoveryStage(
                chapterKey, _currentRead.CurrentMapKey, chapterKey, true,
                expectedNodeId, expectedStageKey, _mapRead.GetMap(chapterKey).IsClear, SnapshotNodes(chapterKey));
            return decision;
        }

        /// <summary>상점 서비스가 준비와 종류를 검증한 뒤 호출하며 현재 식별자를 다시 확인한다.</summary>
        internal ChapterProgressionResult CompleteShopStage(int chapterKey, StageNodeId expectedNodeId, StageKey expectedStageKey)
        {
            if (chapterKey < 1) throw new ArgumentOutOfRangeException(nameof(chapterKey));
            if (expectedNodeId.IsEmpty || expectedStageKey.IsEmpty)
                throw new ArgumentException("완료할 상점 노드와 스테이지 키가 필요합니다.");
            EnsureBound();
            if (Outcome != RunOutcome.InProgress) return RunEnded();
            if (_currentRead.CurrentMapKey != chapterKey)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.ChapterMismatch);
            if (!_currentRead.HasSelection)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.StageNotFound);
            var selected = _currentRead.CurrentStage;
            if (selected.NodeId != expectedNodeId.Value || selected.StageKey != expectedStageKey.Value)
                return ChapterProgressionResult.Reject(ChapterProgressionFailureReason.StageMismatch);
            ChapterProgressionResult decision = ChapterProgressionCommands.CompleteShopStage(
                chapterKey, _currentRead.CurrentMapKey, chapterKey, true,
                expectedNodeId, expectedStageKey, _mapRead.GetMap(chapterKey).IsClear, SnapshotNodes(chapterKey));
            if (decision.Accepted) _buffers.ChapterProgressWriteSink.PublishStageClear(chapterKey, expectedNodeId, expectedStageKey);
            return decision;
        }

        private ChapterNodeProgress[] SnapshotNodes(int chapterKey) => SnapshotNodes(_stageRead.GetStages(chapterKey));

        private static ChapterNodeProgress[] SnapshotNodes(IReadOnlyList<StageProgressData> stages)
        {
            var nodes = new ChapterNodeProgress[stages.Count];
            for (int i = 0; i < stages.Count; i++)
            {
                StageProgressData stage = stages[i];
                var next = new StageNodeId[stage.NextNodeIds.Count];
                for (int j = 0; j < next.Length; j++)
                    next[j] = new StageNodeId(stage.NextNodeIds[j]);
                nodes[i] = new ChapterNodeProgress(
                    new StageNodeId(stage.NodeId),
                    stage.StageKey == 0 ? StageKey.Empty : new StageKey(stage.StageKey),
                    stage.Depth, stage.IsClear, next);
            }
            return nodes;
        }

        private void EnsureBound()
        {
            if (_currentRead == null || _stageRead == null || _mapRead == null || _runRead == null)
                throw new InvalidOperationException("Chapter progression requires Buffer binding.");
        }

        private static ChapterProgressionResult RunEnded()
            => ChapterProgressionResult.Reject(ChapterProgressionFailureReason.RunEnded);

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IChapterProgressionCoordinator>(this);
            sink.AddModule<ISystemModule>(this);
        }
    }
}
