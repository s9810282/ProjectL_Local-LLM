#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Map;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.StageSystem;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.Development
{
    /// <summary>현재 진행을 순수 계산 입력으로 바꾸고 선택한 경로의 정의만 검증한다.</summary>
    internal sealed class DevelopmentNavigationActions
    {
        private readonly StageServiceManager _definitions;
        private readonly IRunProgressBufferReadSink _run;
        private readonly ICurrentProgressBufferReadSink _current;
        private readonly IMapProgressBufferReadSink _maps;
        private readonly IStageProgressBufferReadSink _stages;
        private readonly IDevelopmentBufferWriteSink _transactions;
        private readonly Func<DevelopmentContext, DevelopmentFailureReason> _checkAdmission;

        internal DevelopmentNavigationActions(StageServiceManager definitions, IRunProgressBufferReadSink run,
            ICurrentProgressBufferReadSink current, IMapProgressBufferReadSink maps,
            IStageProgressBufferReadSink stages, IDevelopmentBufferWriteSink transactions,
            Func<DevelopmentContext, DevelopmentFailureReason> checkAdmission)
        {
            _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _maps = maps ?? throw new ArgumentNullException(nameof(maps));
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
            _transactions = transactions ?? throw new ArgumentNullException(nameof(transactions));
            _checkAdmission = checkAdmission ?? throw new ArgumentNullException(nameof(checkAdmission));
        }

        /// <param name="bossEntry">
        /// 보스 바로 진입용 건너뛰기입니다(개발 단축키 F8·F9, 2026-11-26 사용자 지시 — 개발 보스 진입 설계). 대상은 보스 전투 노드여야 하고,
        /// 일반 전투만이 아니라 보스가 아닌 모든 노드(상점·회복·강화 포함)를 통과한 것으로 표시합니다. 들르지 않은 비전투 노드도 깬 것으로 남습니다(개발 전용).
        /// 기본 건너뛰기(<paramref name="jump"/>만)·한 칸 넘기기의 일반 전투 전용 규칙은 그대로입니다.
        /// </param>
        internal DevelopmentNavigationResult Execute(DevelopmentContext expected, StageNodeId targetNodeId, bool jump,
            bool bossEntry = false)
        {
            if (expected.ChapterKey < 1 || (bossEntry && !jump))
                return Refused(DevelopmentFailureReason.InvalidTarget, targetNodeId);
            var selection = _current.CurrentStage;
            var graph = _stages.GetStages(expected.ChapterKey).ToArray();
            if (bossEntry && !graph.Any(node => node.NodeId == targetNodeId.Value && StageNodeRoutes.IsBossCombat(node)))
                return Refused(DevelopmentFailureReason.InvalidTarget, targetNodeId);
            bool mapClear = _maps.GetMap(expected.ChapterKey).IsClear;
            var input = new DevelopmentNavigationInput(expected, mapClear, graph.Select(node =>
                new DevelopmentNode(new ChapterNodeProgress(new StageNodeId(node.NodeId),
                    node.StageKey == 0 ? default : new StageKey(node.StageKey), node.Depth, node.IsClear,
                    node.NextNodeIds.Select(id => new StageNodeId(id))),
                    CanBypass(node, bossEntry))).ToArray());
            var plan = jump ? DevelopmentNavigationPlanner.PlanJump(input, targetNodeId)
                : DevelopmentNavigationPlanner.PlanSkip(input, targetNodeId);
            if (plan.Reason != DevelopmentFailureReason.None)
                return Refused(plan.Reason, targetNodeId, plan.NavigationFailureReason);

            bool SameProgress()
            {
                var actual = _current.CurrentStage;
                return _run.RunId == expected.RunId && _current.CurrentMapKey == expected.ChapterKey &&
                    _current.HasSelection == expected.HasSelection &&
                    actual.NodeId == selection.NodeId && actual.StageKey == selection.StageKey &&
                    actual.StageName == selection.StageName &&
                    _maps.Maps.Any(map => map.MapKey == expected.ChapterKey && map.IsClear == mapClear) &&
                    ChapterContinuationPreparation.SameGraph(graph, _stages.GetStages(expected.ChapterKey));
            }

            DevelopmentFailureReason Recheck()
            {
                var reason = _checkAdmission(expected);
                if (reason != DevelopmentFailureReason.None) return reason;
                return SameProgress() ? DevelopmentFailureReason.None : DevelopmentFailureReason.StaleContext;
            }

            StageKey finalKey = default;
            string finalName = null;
            foreach (var id in plan.BypassedNodes.Concat(new[] { targetNodeId }).Distinct())
            {
                var node = graph.Single(n => n.NodeId == id.Value);
                StageRootData definition;
                try
                {
                    definition = _definitions.GetStage(node.StageKey);
                }
                catch when (!SameProgress())
                {
                    return Refused(DevelopmentFailureReason.StaleContext, targetNodeId);
                }
                var reason = Recheck();
                if (reason != DevelopmentFailureReason.None) return Refused(reason, targetNodeId);
                if (definition == null)
                    throw new InvalidOperationException("개발 경로의 스테이지 정의가 필요합니다.");
                definition.Validate();
                if (definition.StageKey != node.StageKey || definition.MapKey != expected.ChapterKey ||
                    definition.StageType != node.StageType || definition.MapRole != node.MapRole)
                    throw new InvalidOperationException("개발 경로의 DB 정의와 생성된 노드 바인딩이 다릅니다.");
                bool bypassed = plan.BypassedNodes.Contains(id);
                if (bypassed && bossEntry && definition.MapRole != StageMapRole.Regular)
                    throw new InvalidOperationException("보스 진입이 통과할 노드에는 보스가 아닌 정의가 필요합니다.");
                if (bypassed && !bossEntry &&
                    (!StageNodeRoutes.IsRegularCombat(definition.StageType, definition.MapRole) ||
                     !(definition.StageData is CombatStageDetail)))
                    throw new InvalidOperationException("통과할 노드에는 일반 전투 정의가 필요합니다.");
                try
                {
                    // 보스 진입이 들르지 않고 통과만 하는 비전투 노드는 진입 데이터를 묻지 않는다(진입 처리기가 없는 종류도 있어서).
                    if (!bypassed || !bossEntry) _definitions.ValidateEntry(node.StageKey);
                }
                catch when (!SameProgress())
                {
                    // DB 조회 예외만 원본 변경과 구분한다. 외부 시점 거절로 설정 오류를 가리지 않는다.
                    return Refused(DevelopmentFailureReason.StaleContext, targetNodeId);
                }
                reason = Recheck();
                if (reason != DevelopmentFailureReason.None) return Refused(reason, targetNodeId);
                if (plan.FinalSelectedNodeId == id)
                {
                    finalKey = new StageKey(definition.StageKey);
                    finalName = $"Stage {definition.StageKey}";
                }
            }

            var admission = Recheck();
            if (admission != DevelopmentFailureReason.None) return Refused(admission, targetNodeId);
            var preparation = new DevelopmentProgressPreparation(expected, selection, graph, mapClear,
                plan.BypassedNodes, targetNodeId, plan.TargetStageKey, plan.FinalSelectedNodeId, finalKey, finalName);
            var outcome = _transactions.TryPublishProgress(preparation);
            if (outcome != DevelopmentFailureReason.None) return Refused(outcome, targetNodeId);
            // 게시 뒤에는 정의나 외부 시점 공급자를 다시 호출하지 않는다.
            return new DevelopmentNavigationResult(DevelopmentFailureReason.None, targetNodeId,
                plan.TargetStageKey, plan.BypassedNodes, CaptureCurrent(DevelopmentFailureReason.None));
        }

        // 통과로 표시할 수 있는 노드입니다. 기본은 일반 전투만, 보스 진입은 보스가 아닌 모든 노드입니다. 다음 노드가 없으면 통과할 수 없습니다.
        private static bool CanBypass(StageProgressData node, bool bossEntry) =>
            node.NextNodeIds.Count > 0 && (bossEntry
                ? node.StageKey != 0 && node.MapRole == StageMapRole.Regular
                : StageNodeRoutes.IsRegularCombat(node));

        private DevelopmentNavigationResult Refused(DevelopmentFailureReason reason, StageNodeId target,
            CoreCaculator.Contracts.Results.ChapterSelectionFailureReason? normalReason = null) =>
            new DevelopmentNavigationResult(reason, target, default, Array.Empty<StageNodeId>(),
                CaptureCurrent(reason == DevelopmentFailureReason.InvalidTarget || reason == DevelopmentFailureReason.AlreadyPassed ||
                    reason == DevelopmentFailureReason.UnsupportedNode || reason == DevelopmentFailureReason.NoSupportedPath
                    ? DevelopmentFailureReason.None : reason), normalReason);

        private DevelopmentContext CaptureCurrent(DevelopmentFailureReason reason)
        {
            var selection = _current.CurrentStage;
            return new DevelopmentContext(_run.RunId, _current.CurrentMapKey, _current.HasSelection,
                _current.HasSelection ? new StageNodeId(selection.NodeId) : default,
                _current.HasSelection ? new StageKey(selection.StageKey) : default, reason);
        }
    }
}
#endif
