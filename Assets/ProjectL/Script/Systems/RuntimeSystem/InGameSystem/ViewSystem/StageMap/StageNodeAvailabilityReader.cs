using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap
{
    /// <summary>
    /// 기본·호버 표시 전용 진입 가능 노드 읽기입니다. Core가 진입 판정으로 계산해 Buffer에 게시한 값만 읽고,
    /// 게시 전이거나 원본이 바뀌었으면 재게시를 요청한 뒤 이번 프레임은 비워 둡니다.
    /// 클릭 승인에는 쓰지 않습니다(진입 경로가 다시 판정).
    /// </summary>
    /// <remarks>
    /// 2026-11-21: 옛 판(2026-11-05 사용자 승인 예외)은 호버 Tick에서 Core 진입 준비를 노드마다 직접 불렀습니다.
    /// 지금은 Core Tick 게시자(<c>StageEntryAvailabilityPublisher</c>)가 같은 판정으로 게시합니다.
    /// </remarks>
    internal sealed class StageNodeAvailabilityReader
    {
        private readonly IStageEntryAvailabilityReadSink _availability;
        private readonly IStageEntryAvailabilityRequestSink _requests;
        private readonly ICurrentProgressBufferReadSink _current;

        internal StageNodeAvailabilityReader(IStageEntryAvailabilityReadSink availability,
            IStageEntryAvailabilityRequestSink requests, ICurrentProgressBufferReadSink current)
        {
            _availability = availability ?? throw new ArgumentNullException(nameof(availability));
            _requests = requests ?? throw new ArgumentNullException(nameof(requests));
            _current = current ?? throw new ArgumentNullException(nameof(current));
        }

        /// <summary>표시용 목록에 가능한 노드만 담습니다. 지금 진행 중인 챕터 맵만 봅니다.</summary>
        internal void FillAvailable(int chapterKey, IReadOnlyList<int> visibleNodes, HashSet<int> available)
        {
            available.Clear();
            if (chapterKey < 1 || !_current.HasMap || _current.CurrentMapKey != chapterKey) return;
            if (!_availability.TryGetAvailable(chapterKey, out IReadOnlyList<int> nodes))
            {
                // 게시 대기는 정상 상태다. 다음 Core Tick이 게시하면 그다음 프레임부터 외곽선이 나온다.
                _requests.RequestRefresh(chapterKey);
                return;
            }
            for (int i = 0; i < visibleNodes.Count; i++)
            {
                int nodeId = visibleNodes[i];
                for (int j = 0; j < nodes.Count; j++)
                {
                    if (nodes[j] != nodeId) continue;
                    available.Add(nodeId);
                    break;
                }
            }
        }
    }
}
