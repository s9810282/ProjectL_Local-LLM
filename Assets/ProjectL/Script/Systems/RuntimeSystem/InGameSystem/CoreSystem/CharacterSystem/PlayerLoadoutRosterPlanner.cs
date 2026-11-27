using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Loadout.Item;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase.InGameTable;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem
{
    /// <summary>작성된 grant 순서와 같은 정의를 포착해 시작 로스터·초기 선택 판정에 함께 전달한다.</summary>
    internal static class PlayerLoadoutRosterPlanner
    {
        internal static CharacterAcquisitionDecision Plan(IPlayerLoadoutTableQuery loadouts, IUnitTableQuery units,
            int loadoutKey, bool rosterIsEmpty, out PlayerLoadoutData loadout) =>
            Plan(loadouts, units, loadoutKey, rosterIsEmpty, mainCharacterOverride: null, out loadout, out _, out _);

        internal static CharacterAcquisitionDecision Plan(IPlayerLoadoutTableQuery loadouts, IUnitTableQuery units,
            int loadoutKey, bool rosterIsEmpty, out PlayerLoadoutData loadout,
            out IReadOnlyDictionary<EntityKey, CharacterDefinitionFacts> definitions) =>
            Plan(loadouts, units, loadoutKey, rosterIsEmpty, mainCharacterOverride: null, out loadout, out definitions, out _);

        internal static CharacterAcquisitionDecision Plan(IPlayerLoadoutTableQuery loadouts, IUnitTableQuery units,
            int loadoutKey, bool rosterIsEmpty, EntityKey? mainCharacterOverride, out PlayerLoadoutData loadout,
            out IReadOnlyDictionary<EntityKey, CharacterDefinitionFacts> definitions, out PlayerStarterDeck deck)
        {
            deck = null;
            if (loadouts == null) throw new ArgumentNullException(nameof(loadouts));
            if (units == null) throw new ArgumentNullException(nameof(units));
            var byKey = new Dictionary<EntityKey, CharacterDefinitionFacts>();
            definitions = byKey;
            if (!loadouts.TryGetPlayerLoadout(loadoutKey, out loadout))
                return CharacterAcquisitionDecision.Failure(RosterAcquireFailureReason.InvalidDefinition);
            loadout.Validate();
            var mainKey = mainCharacterOverride ?? loadout.MainCharacterKey;
            if (mainCharacterOverride.HasValue &&
                (mainKey == EntityKey.None || !Enum.IsDefined(typeof(EntityKey), mainKey)))
                return CharacterAcquisitionDecision.Failure(RosterAcquireFailureReason.InvalidDefinition);

            var main = CharacterDefinitionAdapter.Read(units, mainKey);
            // 명시한 키가 시작 서브와 겹치면 보유 한도보다 메인 정의 오류를 먼저 돌려준다.
            if (main == null || (mainCharacterOverride.HasValue && main.Role != UnitRole.MainCharacter))
                return CharacterAcquisitionDecision.Failure(RosterAcquireFailureReason.InvalidDefinition);

            // 시작 서브와 초기 덱 번호는 고른 메인의 덱(없으면 기본 덱)에서 읽는다(PlayerLoadoutData.DeckFor 한 곳).
            deck = loadout.DeckFor(main.Key);
            byKey.Add(main.Key, main);
            var resulting = new List<CharacterDefinitionFacts> { main };
            var subs = new List<CharacterDefinitionFacts>();
            foreach (var entry in deck.Entries)
            {
                var definition = CharacterDefinitionAdapter.Read(units, entry.UnitKey);
                if (definition == null) return CharacterAcquisitionDecision.Failure(RosterAcquireFailureReason.InvalidDefinition);
                if (!byKey.ContainsKey(definition.Key)) byKey.Add(definition.Key, definition);
                for (int i = 0; i < entry.Count; i++)
                {
                    resulting.Add(definition);
                    // 같은 정책으로 상한 도달 즉시 거절하여 잘못된 큰 수량을 배열로 펼치지 않는다.
                    var reason = CharacterRosterRules.ValidateOwnership(resulting);
                    if (reason != RosterAcquireFailureReason.None) return CharacterAcquisitionDecision.Failure(reason);
                    subs.Add(definition);
                }
            }
            return CharacterRosterRules.PlanInitialRoster(main, subs, rosterIsEmpty);
        }
    }
}
