using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Map;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.TraitGrowthView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Stage
{
    /// <summary>
    /// 챕터 맵에서 지금 진입할 수 있는 노드 목록(표시 전용)을 읽는 계약입니다. Core가 진입 판정으로 계산해 게시한 값만 돌려줍니다.
    /// 클릭 승인은 이 값을 쓰지 않고 진입 경로가 다시 판정합니다.
    /// </summary>
    public interface IStageEntryAvailabilityReadSink : IServiceModule
    {
        /// <summary>
        /// 그 맵의 게시값이 지금 원본(Run·성장 대기·현재 위치·맵/노드 클리어)과 같을 때만 true입니다.
        /// 게시 전이거나 원본이 바뀐 뒤면 false이며, 그때는 <see cref="IStageEntryAvailabilityRequestSink.RequestRefresh"/>로 재게시를 요청합니다.
        /// </summary>
        bool TryGetAvailable(int mapKey, out IReadOnlyList<int> nodeIds);
    }

    public interface IStageEntryAvailabilityRequestSink : IServiceModule
    {
        /// <summary>그 맵의 진입 가능 노드를 다음 Core Tick에 계산·게시해 달라고 요청합니다. 맵 하나만 기억합니다(마지막 요청).</summary>
        void RequestRefresh(int mapKey);
    }

    internal interface IStageEntryAvailabilityStore : IServiceModule
    {
        /// <summary>게시를 기다리는 맵입니다. 0이면 요청이 없습니다.</summary>
        int RequestedMap { get; }
        /// <summary>요청된 맵의 게시값이 지금 원본과 같은지입니다.</summary>
        bool HasCurrent { get; }
        StageEntryAvailabilitySource Capture(int mapKey);
        /// <summary>계산 중 원본이 바뀌었으면 false이고 다음 Tick에 다시 계산합니다.</summary>
        bool TryPublish(StageEntryAvailabilitySource source, IReadOnlyList<int> nodeIds);
    }

    /// <summary>
    /// 진입 가능 노드 게시가 기대는 원본입니다. Core 진입 판정(<c>ChapterProgressionCoordinator</c>의 진입 평가)이 읽는 Buffer 사실과 같습니다:
    /// Run·결과, 성장 진행(로스터 버전·전투·필드 캐릭터 수·걸린 제안·처리/확인 번호), 액티브 스킬 강화 기회, 현재 맵·선택 노드, 맵 클리어, 노드별 키·클리어.
    /// 스테이지 정의(DB)는 전투 중 바뀌지 않는 입력이라 넣지 않습니다.
    /// 진입 판정이 새 사실을 읽게 되면 여기에도 같은 칸을 더해야 합니다(빠지면 낡은 게시값이 남습니다).
    /// </summary>
    internal sealed class StageEntryAvailabilitySource
    {
        private readonly int _mapKey;
        private readonly RunId _run;
        private readonly RunOutcome _outcome;
        private readonly bool _battle;
        private readonly int _fieldCharacters;
        private readonly long _roster;
        private readonly TraitGrowthOffer _offer;
        private readonly int _handled;
        private readonly int _acknowledged;
        private readonly PlayerSkillUpgradeChance _upgradeChance;
        private readonly int _currentMap;
        private readonly int _currentNode;
        private readonly bool _mapClear;
        private readonly int[] _nodeIds;
        private readonly int[] _stageKeys;
        private readonly bool[] _cleared;

        internal int MapKey => _mapKey;

        private StageEntryAvailabilitySource(StageEntryAvailabilityBuffer.Sources s, int mapKey)
        {
            _mapKey = mapKey;
            _run = s.Run.RunId;
            _outcome = s.Run.Outcome;
            _battle = s.Combat.HasBattle;
            _fieldCharacters = s.Characters.Characters.Count;
            _roster = s.Characters.RosterRevision;
            _offer = s.GrowthState.ActiveOffer;
            _handled = s.GrowthResults.HandledCommandNumber;
            _acknowledged = s.GrowthView.AcknowledgedResultNumber;
            _upgradeChance = s.Run.PlayerSkillUpgradeChance;
            _currentMap = s.Current.CurrentMapKey;
            _currentNode = s.Current.HasSelection ? s.Current.CurrentStage.NodeId : 0;
            _mapClear = IsMapClear(s.Maps, mapKey);
            var stages = s.Stages.GetStages(mapKey);
            _nodeIds = new int[stages.Count];
            _stageKeys = new int[stages.Count];
            _cleared = new bool[stages.Count];
            for (int i = 0; i < stages.Count; i++)
            {
                _nodeIds[i] = stages[i].NodeId;
                _stageKeys[i] = stages[i].StageKey;
                _cleared[i] = stages[i].IsClear;
            }
        }

        internal static StageEntryAvailabilitySource Capture(StageEntryAvailabilityBuffer.Sources sources, int mapKey) =>
            new(sources, mapKey);

        /// <summary>지금 원본과 같은지 봅니다. 읽기 경로라 새 배열을 만들지 않습니다.</summary>
        internal bool Matches(StageEntryAvailabilityBuffer.Sources s)
        {
            if (_run != s.Run.RunId || _outcome != s.Run.Outcome || _battle != s.Combat.HasBattle ||
                _fieldCharacters != s.Characters.Characters.Count || _roster != s.Characters.RosterRevision ||
                !ReferenceEquals(_offer, s.GrowthState.ActiveOffer) || _handled != s.GrowthResults.HandledCommandNumber ||
                _acknowledged != s.GrowthView.AcknowledgedResultNumber || _upgradeChance != s.Run.PlayerSkillUpgradeChance ||
                _currentMap != s.Current.CurrentMapKey ||
                _currentNode != (s.Current.HasSelection ? s.Current.CurrentStage.NodeId : 0) ||
                _mapClear != IsMapClear(s.Maps, _mapKey))
                return false;
            var stages = s.Stages.GetStages(_mapKey);
            if (stages.Count != _nodeIds.Length) return false;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].NodeId != _nodeIds[i] || stages[i].StageKey != _stageKeys[i] || stages[i].IsClear != _cleared[i])
                    return false;
            }
            return true;
        }

        private static bool IsMapClear(IMapProgressBufferReadSink maps, int mapKey)
        {
            foreach (var map in maps.Maps)
            {
                if (map.MapKey == mapKey) return map.IsClear;
            }
            return false;
        }
    }

    /// <summary>
    /// 진입 가능 노드의 Buffer 저장소입니다. View는 게시값만 읽고 요청을 남기며, Core Tick 게시자가 요청된 맵을 계산해 게시합니다
    /// (보유 능력치 Buffer와 같은 꼴). 읽기 중 Core 호출이나 DB 계산을 하지 않습니다.
    /// </summary>
    internal sealed class StageEntryAvailabilityBuffer : IStageEntryAvailabilityReadSink, IStageEntryAvailabilityRequestSink,
        IStageEntryAvailabilityStore, IExportSystemServices
    {
        internal readonly struct Sources
        {
            internal IRunProgressBufferReadSink Run { get; }
            internal ICharacterBufferReadSink Characters { get; }
            internal ICombatStateBufferReadSink Combat { get; }
            internal ITraitGrowthStateReadSink GrowthState { get; }
            internal ITraitGrowthResultReadSink GrowthResults { get; }
            internal ITraitGrowthViewReadSink GrowthView { get; }
            internal ICurrentProgressBufferReadSink Current { get; }
            internal IMapProgressBufferReadSink Maps { get; }
            internal IStageProgressBufferReadSink Stages { get; }

            internal Sources(IRunProgressBufferReadSink run, ICharacterBufferReadSink characters, ICombatStateBufferReadSink combat,
                ITraitGrowthStateReadSink growthState, ITraitGrowthResultReadSink growthResults, ITraitGrowthViewReadSink growthView,
                ICurrentProgressBufferReadSink current, IMapProgressBufferReadSink maps, IStageProgressBufferReadSink stages)
            {
                Run = run ?? throw new ArgumentNullException(nameof(run));
                Characters = characters ?? throw new ArgumentNullException(nameof(characters));
                Combat = combat ?? throw new ArgumentNullException(nameof(combat));
                GrowthState = growthState ?? throw new ArgumentNullException(nameof(growthState));
                GrowthResults = growthResults ?? throw new ArgumentNullException(nameof(growthResults));
                GrowthView = growthView ?? throw new ArgumentNullException(nameof(growthView));
                Current = current ?? throw new ArgumentNullException(nameof(current));
                Maps = maps ?? throw new ArgumentNullException(nameof(maps));
                Stages = stages ?? throw new ArgumentNullException(nameof(stages));
            }
        }

        private Sources _sources;
        private bool _bound;
        private StageEntryAvailabilitySource _source;
        private IReadOnlyList<int> _current;

        public int RequestedMap { get; private set; }

        internal void BindSources(Sources sources)
        {
            _sources = sources;
            _bound = true;
            _source = null;
            _current = null;
            RequestedMap = 0;
        }

        public void RequestRefresh(int mapKey)
        {
            if (mapKey < 1) throw new ArgumentOutOfRangeException(nameof(mapKey));
            RequestedMap = mapKey;
        }

        public bool TryGetAvailable(int mapKey, out IReadOnlyList<int> nodeIds)
        {
            RequireBound();
            if (_source != null && _source.MapKey == mapKey && _source.Matches(_sources))
            {
                nodeIds = _current;
                return true;
            }
            nodeIds = null;
            return false;
        }

        public bool HasCurrent
        {
            get
            {
                RequireBound();
                return RequestedMap > 0 && _source != null && _source.MapKey == RequestedMap && _source.Matches(_sources);
            }
        }

        public StageEntryAvailabilitySource Capture(int mapKey)
        {
            RequireBound();
            if (mapKey < 1) throw new ArgumentOutOfRangeException(nameof(mapKey));
            return StageEntryAvailabilitySource.Capture(_sources, mapKey);
        }

        public bool TryPublish(StageEntryAvailabilitySource source, IReadOnlyList<int> nodeIds)
        {
            RequireBound();
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (nodeIds == null) throw new ArgumentNullException(nameof(nodeIds));
            // 계산 중 재진입으로 원본이 바뀌면 다음 Core Tick에서 다시 계산한다.
            if (!source.Matches(_sources)) return false;
            _source = source;
            _current = Array.AsReadOnly(System.Linq.Enumerable.ToArray(nodeIds));
            if (RequestedMap == source.MapKey) RequestedMap = 0;
            return true;
        }

        private void RequireBound()
        {
            if (!_bound) throw new InvalidOperationException("[StageEntryAvailabilityBuffer] 원본 Buffer 연결이 필요합니다.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            sink.AddService<IStageEntryAvailabilityReadSink>(this);
            sink.AddService<IStageEntryAvailabilityRequestSink>(this);
            sink.AddService<IStageEntryAvailabilityStore>(this);
        }
    }
}
