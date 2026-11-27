using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat
{
    /// <summary>
    /// 한 번 그릴 때 넘기는 표시 값 묶음입니다. <c>CombatDisplayValueReader</c>가 조회하고 표시는 값만 받습니다(설계 §4, ISP·DIP).
    /// 호출 중에만 쓰고 보관하지 않습니다.
    /// </summary>
    internal readonly struct CombatDisplayValues
    {
        internal CombatDisplayValues(CombatStateData state, IReadOnlyList<CharacterData> characters,
            int runGold, SoulFieldSnapshot soulField, int stageKey = 0,
            IReadOnlyList<OwnedCharacterRecord> owned = null, ItemInventorySnapshot itemInventory = null,
            IReadOnlyList<OwnedCharacterStatsSnapshot> ownedStats = null, int mapKey = 0, int? introStageKey = null,
            TailBossPresentation tailBoss = null)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Characters = characters ?? throw new ArgumentNullException(nameof(characters));
            StageKey = stageKey;
            IntroStageKey = introStageKey ?? stageKey;
            MapKey = mapKey;
            RunGold = runGold;
            SoulField = soulField ?? throw new ArgumentNullException(nameof(soulField));
            Owned = owned ?? Array.Empty<OwnedCharacterRecord>();
            OwnedStats = ownedStats ?? Array.Empty<OwnedCharacterStatsSnapshot>();
            ItemInventory = itemInventory ?? ItemInventorySnapshot.Empty;
            TailBoss = tailBoss;
        }

        /// <summary>배경과 같은 필드 외형 스테이지 키입니다. 0이면 Object/Terrain 외형 회전은 R0입니다.</summary>
        internal int StageKey { get; }

        /// <summary>인트로를 고를 전투 정의의 스테이지 키입니다. 개발 대체 전투에서는 진입 노드와 다를 수 있습니다.</summary>
        internal int IntroStageKey { get; }

        /// <summary>현재 챕터의 맵 키입니다(Current Buffer). 0이면 맵이 없고 챕터별 소환 이펙트를 내지 않습니다.</summary>
        internal int MapKey { get; }

        internal CombatStateData State { get; }

        internal IReadOnlyList<CharacterData> Characters { get; }

        /// <summary>아군 레벨 표시의 원본인 Character Buffer의 보유 기록입니다.</summary>
        internal IReadOnlyList<OwnedCharacterRecord> Owned { get; }

        /// <summary>보유 특성 등급을 조회한 덱 스냅샷의 능력치입니다.</summary>
        internal IReadOnlyList<OwnedCharacterStatsSnapshot> OwnedStats { get; }

        /// <summary>이번 표시에서 읽은 Run 골드다. 원본은 CurrencyBuffer에 있다.</summary>
        internal int RunGold { get; }

        /// <summary>이번 표시에 해당하는 필드 영혼 목록입니다.</summary>
        internal SoulFieldSnapshot SoulField { get; }

        /// <summary>이번 표시에서 읽은 Run 재고(장착하지 않은 아이템)입니다. 원본은 ItemInventoryBuffer에 있고, 없으면 빈 재고입니다(가방 설계 P1).</summary>
        internal ItemInventorySnapshot ItemInventory { get; }

        /// <summary>
        /// 챕터 2 꼬리 보스 패턴의 표시 사실입니다(Core 계약 <c>ReadTailBossPresentation</c>, 같은 게시의 캐릭터 조회로 읽음 — 꼬리 보스 View 계획 TP-7).
        /// 꼬리 보스 패턴이 없는 전투면 null입니다. 경고·꼬리·휩쓸기 범위 표시와 꼬리 칸 → 보스 찾기가 이것만 읽습니다.
        /// </summary>
        internal TailBossPresentation TailBoss { get; }
    }
}
