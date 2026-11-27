using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.ServiceKeys.Runtime;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem
{
    /// <summary>
    /// Core Tick에서 요청된 챕터 맵의 진입 가능 노드를 계산해 Buffer에 게시한다(표시 전용).
    /// 판정은 클릭 진입과 같은 <see cref="IChapterProgressionCoordinator.PrepareStageEntry"/> 하나이며, 이 게시자는 노드마다 부르기만 한다.
    /// 원본이 바뀌지 않은 동안에는 다시 계산하지 않는다(보유 능력치 게시와 같은 꼴).
    /// </summary>
    internal sealed class StageEntryAvailabilityPublisher : ISystemPostBindService, ISystemTick, IExportSystemServices
    {
        private readonly IChapterProgressionCoordinator _progression;
        private readonly List<int> _available = new();
        private IStageEntryAvailabilityStore _store;
        private IStageProgressBufferReadSink _stages;

        internal StageEntryAvailabilityPublisher(IChapterProgressionCoordinator progression)
        {
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        }

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            IBufferQuery buffers = resolver.GetService(BufferSystemKey.Buffer);
            _store = buffers.StageEntryAvailabilityStore;
            _stages = buffers.StageProgressReadSink;
        }

        public void Tick(float deltaTime)
        {
            if (_store == null || _stages == null)
                throw new InvalidOperationException("[StageEntryAvailabilityPublisher] Buffer 바인딩 후 Tick해야 합니다.");
            int mapKey = _store.RequestedMap;
            if (mapKey < 1 || _store.HasCurrent) return;

            // 원본을 먼저 잡고 계산한 뒤, 게시할 때 원본이 그대로인지 Buffer가 다시 본다(바뀌었으면 다음 Tick에 다시).
            StageEntryAvailabilitySource source = _store.Capture(mapKey);
            _available.Clear();
            var stages = _stages.GetStages(mapKey);
            for (int i = 0; i < stages.Count; i++)
            {
                var stage = stages[i];
                if (stage.IsStart) continue;
                if (_progression.PrepareStageEntry(mapKey, new StageNodeId(stage.NodeId)).Accepted)
                    _available.Add(stage.NodeId);
            }
            _store.TryPublish(source, _available);
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            sink.AddModule<ISystemModule>(this);
        }
    }
}
