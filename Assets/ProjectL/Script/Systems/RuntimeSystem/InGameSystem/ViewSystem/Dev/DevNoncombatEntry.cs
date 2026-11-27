#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.BufferSystems.StageView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>
    /// 개발 비전투 직행 한 번의 요청입니다. 맵 표시가 준비되면 정상 노드 입력을 한 번 내고 대응 결과를 확인합니다.
    /// 착지·입력 정리·팝업 개방은 기존 StageMap 수명에 맡깁니다.
    /// </summary>
    internal sealed class DevNoncombatEntry
    {
        private readonly IDevelopmentTools _tools;
        private readonly IStageViewBufferReadSink _requests;
        private readonly IStageViewBufferWriteSink _writer;
        private readonly IStageCommandResultReadSink _results;
        private readonly RunId _run;
        private readonly int _chapter;
        private readonly StageNodeId _node;
        private int _requestNumber;

        internal DevNoncombatEntry(IDevelopmentTools tools, IStageViewBufferReadSink requests,
            IStageViewBufferWriteSink writer, IStageCommandResultReadSink results, RunId run,
            int chapter, int node, int stageKey, IReadOnlyList<StageProgressData> nodes)
        {
            _tools = tools ?? throw new ArgumentNullException(nameof(tools));
            _requests = requests ?? throw new ArgumentNullException(nameof(requests));
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _results = results ?? throw new ArgumentNullException(nameof(results));
            if (run.IsEmpty) throw new ArgumentException("준비한 Run이 필요합니다.", nameof(run));
            if (chapter < 1) throw new ArgumentOutOfRangeException(nameof(chapter));
            ValidateTarget(nodes, node, stageKey);
            _run = run;
            _chapter = chapter;
            _node = new StageNodeId(node);
        }

        /// <summary>대기 중이면 false, 진입 수락을 확인하면 true입니다. 거절은 다시 제출하지 않고 원인을 보고합니다.</summary>
        internal bool Tick()
        {
            if (_requestNumber == 0)
            {
                DevelopmentContext context = _tools.ReadContext();
                // 로딩·인트로·표시 갱신 중에는 개발 도구가 Unavailable을 돌려줍니다. 실제 맵 상태는 준비 뒤 대조합니다.
                if (!context.IsAvailable)
                {
                    if (context.AvailabilityReason == DevelopmentFailureReason.Unavailable ||
                        context.AvailabilityReason == DevelopmentFailureReason.Busy) return false;
                    throw new InvalidOperationException(
                        $"[DevNoncombatEntry] 비전투 직행 준비가 중단됐습니다: {context.AvailabilityReason}");
                }
                if (context.RunId != _run || context.ChapterKey != _chapter || context.HasSelection)
                    throw new InvalidOperationException("[DevNoncombatEntry] 비전투 직행 전에 Run·챕터·노드 선택이 바뀌었습니다.");
                if (_requests.Commands.Count != 0) return false;
                _requestNumber = _writer.Submit(StageViewCommandData.SelectStageNode(_chapter, _node));
                return false;
            }

            if (!_results.TryGetMapResult(out StageEntryCommandResult receipt) ||
                receipt.RequestNumber < _requestNumber) return false;
            if (receipt.RequestNumber != _requestNumber || receipt.ChapterKey != _chapter ||
                receipt.NodeId != _node || receipt.Kind != StageEntryCommandKind.Node || receipt.Result == null)
                throw new InvalidOperationException("[DevNoncombatEntry] 비전투 직행 요청과 처리 결과가 일치하지 않습니다.");
            if (!receipt.Result.Accepted)
                throw new InvalidOperationException(
                    $"[DevNoncombatEntry] 맵 {_chapter}, 노드 {_node.Value} 진입 거절: " +
                    $"{receipt.Result.FailureReason}, {receipt.Result.NavigationFailureReason}");
            return true;
        }

        private static void ValidateTarget(IReadOnlyList<StageProgressData> nodes, int nodeId, int stageKey)
        {
            if (nodes == null) throw new ArgumentNullException(nameof(nodes));
            bool matches = false;
            bool connected = false;
            foreach (StageProgressData node in nodes)
            {
                if (node.NodeId == nodeId)
                    matches = !node.IsStart && node.StageKey == stageKey && node.MapRole == StageMapRole.Regular &&
                        (node.StageType == StageType.Event || node.StageType == StageType.Shop);
                if (!node.IsStart) continue;
                foreach (int next in node.NextNodeIds)
                    if (next == nodeId) connected = true;
            }
            if (!matches || !connected)
                throw new InvalidOperationException(
                    $"[DevNoncombatEntry] Dev Node Id {nodeId}는 시작점과 이어져 있고 지정한 비전투 스테이지 {stageKey}가 배치된 노드여야 합니다.");
        }
    }
}
#endif
