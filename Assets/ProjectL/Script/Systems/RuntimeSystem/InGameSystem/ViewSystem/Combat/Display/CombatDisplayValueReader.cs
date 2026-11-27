using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display
{
    /// <summary>
    /// 그릴 값과 Core가 게시한 보유 능력치(Buffer)를 읽습니다.
    /// </summary>
    /// <remarks>
    /// 조정자(CombatViewSystem)는 서비스를 받을 때 이것을 한 번 만들고, 첫 그리기·결과 그리기·배경 세우기·가방 드래그 재고가 이것을 읽습니다.
    /// 조정자는 재화·재고·현재 진행 조회를 직접 갖지 않습니다.
    /// </remarks>
    internal sealed class CombatDisplayValueReader
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private readonly Dev.IDevBattleStageSelection _devBattleStage;
#endif
        private readonly ICombatStateBufferReadSink _state;
        private readonly ICharacterBufferReadSink _characters;
        private readonly ICurrencyBufferReadSink _currency;
        private readonly ICurrentProgressBufferReadSink _current;
        // 재고는 가방 표시와 가방 드래그가 쓴다(가방 설계 P1·P4).
        private readonly IItemInventoryReadSink _items;
        private readonly ICharacterStatsReadSink _stats;
        private readonly ICharacterStatsRequestSink _statsRequests;

        internal CombatDisplayValueReader(ICombatStateBufferReadSink state, ICharacterBufferReadSink characters,
            ICurrencyBufferReadSink currency, ICurrentProgressBufferReadSink current,
            IItemInventoryReadSink items, ICharacterStatsReadSink stats, ICharacterStatsRequestSink statsRequests
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            , Dev.IDevBattleStageSelection devBattleStage = null
#endif
            )
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _devBattleStage = devBattleStage;
#endif
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _currency = currency ?? throw new ArgumentNullException(nameof(currency));
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _items = items ?? throw new ArgumentNullException(nameof(items));
            _stats = stats ?? throw new ArgumentNullException(nameof(stats));
            _statsRequests = statsRequests ?? throw new ArgumentNullException(nameof(statsRequests));
        }

        /// <summary>현재 전투의 Buffer 값과 대응하는 보유 능력치를 읽습니다.</summary>
        internal CombatDisplayValues Read(CombatResult pending = null)
        {
            // 오브젝트·지형 외형 회전도 배경(씬 로드 때 세움)과 같은 스테이지 키로 고른다.
            int mapKey = CurrentMapKey;
            int stageKey = GetFieldStageKey(mapKey);
            int introStageKey = stageKey;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            introStageKey = _devBattleStage?.LoadedStageKey ?? stageKey;
#endif
            // 골드는 기존 Currency 읽기 싱크에서 받아 표시하며 View에 별도 잔액을 두지 않는다.
            // 재고도 같은 시점에 한 번 읽는다. 전투 안 재고 변화는 모두 명령 결과라 설치·결과 후처리 그리기로 충분하다(가방 설계 P1).
            CombatStateData state = _state.Current;
            // 재연결 시 아직 재생하지 않은 결과가 있으면 첫 영혼 사건 직전의 필드부터 그린다.
            SoulFieldSnapshot soulField = _state.SoulField;
            if (pending != null)
                foreach (CombatEvent fact in pending.Events)
                    if (fact is CombatSoulEvent soul)
                    {
                        soulField = soul.Field.Expected;
                        break;
                    }
            return new CombatDisplayValues(state, _characters.Characters, _currency.Amount, soulField, stageKey,
                _characters.Owned, _items.Current, ReadOwnedStats(state.Membership), mapKey, introStageKey,
                // 꼬리 보스 표시 사실은 같은 캐릭터 조회로 한 번 읽습니다(Core 계약 "같은 게시에서 두 조회", 꼬리 보스 View 계획 TP-7).
                state.ReadTailBossPresentation(_characters));
        }

        private IReadOnlyList<OwnedCharacterStatsSnapshot> ReadOwnedStats(RunDeckSnapshot membership)
        {
            // 확정 덱이 없는 개발 전투에서는 보유 등급 스냅샷도 사용하지 않습니다.
            if (membership == null) return Array.Empty<OwnedCharacterStatsSnapshot>();

            // Core가 게시한 보유 능력치만 읽습니다(읽기 중 Core 계산 없음). 게시값은 Run·로스터 버전이 같을 때만 돌아옵니다.
            // 게시 대기 중이면 요청만 남기고 빈 목록을 쓰며, 다음 결과 그리기에서 게시된 값을 읽습니다.
            CharacterStatsQueryResult result = _stats.ReadOwned();
            if (result.Status == CharacterStatsQueryStatus.Pending) _statsRequests.RequestRefresh();
            return result.Status == CharacterStatsQueryStatus.Ready ? result.Items : Array.Empty<OwnedCharacterStatsSnapshot>();
        }

        /// <summary>
        /// 배경 프랍·바닥 타일과 필드 외형에 함께 쓸 스테이지 키입니다. 기본값은 진행 노드의 키이고,
        /// 1장 보스 직행에서는 전투 준비가 실제로 읽은 보스 스테이지의 키를 씁니다.
        /// </summary>
        internal int GetFieldStageKey(int mapKey)
        {
            if (!_current.HasSelection)
                return 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_devBattleStage?.GetFieldStageOverride(mapKey) is int fieldStageKey)
                return fieldStageKey;
#endif
            return _current.CurrentStage.StageKey;
        }

        /// <summary>
        /// 이 전투의 챕터(맵 키)입니다. Core가 게시한 현재 진행에서 읽고(P6), 맵이 없으면 0입니다.
        /// 표시 값(<see cref="CombatDisplayValues.MapKey"/>)과 배경 세우기의 바닥 타일 세트 대조(타일 맞춤 설계 TA6)가 같은 값을 씁니다.
        /// </summary>
        internal int CurrentMapKey => _current.HasMap ? _current.CurrentMapKey : 0;

        /// <summary>
        /// 이 전투의 보드 크기(가로·세로 칸 수)입니다. 전투가 없으면 false입니다.
        /// 전투 준비가 씬 전환보다 먼저 상태를 설치하므로 씬 바인딩(<see cref="SceneNodeOrder.BindViewScene"/>)에서 보드 크기를 읽을 수 있습니다.
        /// </summary>
        internal bool TryReadBoardSize(out Vector2Int size)
        {
            if (!_state.HasBattle)
            {
                size = default;
                return false;
            }
            CombatStateData state = _state.Current;
            size = new Vector2Int(state.BoardWidth, state.BoardHeight);
            return true;
        }

        /// <summary>가방 드래그가 읽는 지금 재고 수입니다(가방 설계 P4). 키가 0 이하면 0입니다.</summary>
        internal int ItemStock(int itemKey) => itemKey > 0 ? _items.Current.GetCount(itemKey) : 0;
    }
}
