using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// 이번 실행에서 실제 플레이한 메인을 로비 복귀의 초기 선택으로 기억합니다.
    /// 여정 포기가 Run·덱·로스터를 비워도 키는 유지하며, 현재 로비에서 편집 중인 선택은 바꾸지 않습니다.
    /// </summary>
    internal sealed class LobbyReturnMain
    {
        private readonly IRunProgressBufferReadSink _run;
        private readonly IRunDeckReadSink _deck;
        private readonly ICharacterBufferReadSink _characters;
        private RunDeckSnapshot _observedDeck;
        private long _observedRosterRevision = -1;
        private EntityKey? _lastMain;

        internal LobbyReturnMain(IRunProgressBufferReadSink run, IRunDeckReadSink deck,
            ICharacterBufferReadSink characters)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
        }

        /// <summary>로비가 닫혀 있는 동안에도 기존 System Tick에서 호출합니다. 같은 덱·로스터이면 보유 기록을 다시 읽지 않습니다.</summary>
        internal void Observe()
        {
            RunId runId = _run.RunId;
            if (!_deck.TryGetCurrent(out RunDeckSnapshot current) || current == null)
            {
                if (!runId.IsEmpty)
                    throw new InvalidOperationException($"[LobbyReturnMain] Run {runId}의 확정 덱이 없습니다.");
                // 최초 시작과 포기 후 리셋은 정상입니다. 관찰 캐시만 비우고 복귀할 메인 키는 남깁니다.
                _observedDeck = null;
                _observedRosterRevision = -1;
                return;
            }
            if (runId.IsEmpty || current.RunId != runId)
                throw new InvalidOperationException($"[LobbyReturnMain] 현재 Run {runId}과 덱의 Run {current.RunId}가 다릅니다.");

            long revision = _characters.RosterRevision;
            if (ReferenceEquals(_observedDeck, current) && _observedRosterRevision == revision) return;
            if (!_characters.TryGetOwned(current.MainId, out OwnedCharacterRecord main) || main == null)
                throw new InvalidOperationException($"[LobbyReturnMain] Run {runId}의 메인 {current.MainId} 보유 기록이 없습니다.");
            if (main.Role != CharacterOwnershipRole.Main)
                throw new InvalidOperationException($"[LobbyReturnMain] Run {runId}의 메인 {current.MainId} 역할이 Main이 아닙니다: {main.Role}");

            _lastMain = main.CharacterKey;
            _observedDeck = current;
            _observedRosterRevision = revision;
        }

        /// <summary>연결 전에 최신 Run을 한 번 더 반영합니다. 아직 플레이한 Run이 없으면 null로 Core 기본값을 사용합니다.</summary>
        internal EntityKey? Read()
        {
            Observe();
            return _lastMain;
        }
    }
}
