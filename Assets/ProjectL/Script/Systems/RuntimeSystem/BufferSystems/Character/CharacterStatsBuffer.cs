using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Character
{
    /// <summary>
    /// 보유 능력치 게시가 기대는 원본이다. 영혼·메인 지속 상태·보유 값은 로스터 버전이 덮는다.
    /// 전투 진입·종료 자체는 보유 능력치를 바꾸지 않으므로 원본에 넣지 않는다(전투에 들어가도 게시값이 그대로 유효하다).
    /// </summary>
    internal readonly struct CharacterStatsSource : IEquatable<CharacterStatsSource>
    {
        private readonly RunId _run;
        private readonly long _roster;
        internal RunOutcome Outcome { get; }

        internal CharacterStatsSource(IRunProgressBufferReadSink run, ICharacterBufferReadSink characters)
        {
            _run = run.RunId;
            _roster = characters.RosterRevision;
            Outcome = run.Outcome;
        }

        public bool Equals(CharacterStatsSource other) => _run == other._run && _roster == other._roster &&
            Outcome == other.Outcome;
    }

    internal interface ICharacterStatsStore : IServiceModule
    {
        CharacterStatsSource Source { get; }
        bool HasCurrent { get; }
        bool PublicationRequested { get; }
        bool TryPublish(CharacterStatsSource source, CharacterStatsQueryResult result);
    }

    public interface ICharacterStatsRequestSink : IServiceModule
    {
        void RequestRefresh();
    }

    /// <summary>Core가 게시한 불변 표시값만 반환한다. 읽기 중 Core 호출이나 DB 계산을 하지 않는다.</summary>
    internal sealed class CharacterStatsBuffer : ICharacterStatsReadSink, ICharacterStatsRequestSink,
        ICharacterStatsStore, IExportSystemServices
    {
        private IRunProgressBufferReadSink _run;
        private ICharacterBufferReadSink _characters;
        private CharacterStatsSource _source;
        private CharacterStatsQueryResult _current;
        private CharacterStatsQueryResult _pending;
        public bool PublicationRequested { get; private set; }
        public void RequestRefresh() => PublicationRequested = true;

        internal void BindSources(IRunProgressBufferReadSink run, ICharacterBufferReadSink characters)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            if (characters == null) throw new ArgumentNullException(nameof(characters));
            _run = run;
            _characters = characters;
            _current = null;
        }

        public CharacterStatsSource Source => _run != null
            ? new CharacterStatsSource(_run, _characters)
            : throw new InvalidOperationException("[CharacterStatsBuffer] 원본 Buffer 연결이 필요합니다.");
        public bool HasCurrent => _current != null && _source.Equals(Source);

        public CharacterStatsQueryResult ReadOwned()
        {
            if (HasCurrent) return _current;
            // 첫 Core Tick 전 또는 원본 변경 뒤 재게시를 기다리는 정상 상태다. 낡은 수치를 반환하지 않는다.
            RunOutcome outcome = Source.Outcome;
            if (_pending == null || _pending.RunOutcome != outcome)
                _pending = new CharacterStatsQueryResult(CharacterStatsQueryStatus.Pending, outcome,
                    Array.Empty<OwnedCharacterStatsSnapshot>());
            return _pending;
        }

        public bool TryPublish(CharacterStatsSource source, CharacterStatsQueryResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (result.Status == CharacterStatsQueryStatus.Pending || result.RunOutcome != source.Outcome)
                throw new ArgumentException("[CharacterStatsBuffer] 원본과 일치하는 완료 결과가 필요합니다.", nameof(result));
            // 계산 중 재진입으로 원본이 교체되면 다음 Core Tick에서 다시 계산한다.
            if (!source.Equals(Source)) return false;
            _source = source;
            _current = result;
            PublicationRequested = false;
            return true;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            sink.AddService<ICharacterStatsReadSink>(this);
            sink.AddService<ICharacterStatsRequestSink>(this);
            sink.AddService<ICharacterStatsStore>(this);
        }
    }
}
