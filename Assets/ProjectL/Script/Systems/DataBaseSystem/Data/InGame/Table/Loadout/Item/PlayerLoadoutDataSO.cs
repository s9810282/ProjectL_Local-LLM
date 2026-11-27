using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Loadout.Item
{
    /// <summary>PlayerLoadoutData의 입력 SO입니다. 유닛은 UnitDataSO를 끌어다 놓고, GetData에서 EntityKey로 바꿉니다.</summary>
    [CreateAssetMenu(fileName = "NewPlayerLoadoutData", menuName = "ProjectL/Database/InGame/PlayerLoadoutData")]
    internal sealed class PlayerLoadoutDataSO : DatabaseItem
    {
        [Serializable]
        private struct Entry
        {
            [SerializeField] private UnitDataSO unitDefinition;
            [SerializeField, Min(1)] private int count;

            public PlayerLoadoutEntry ToData()
            {
                EntityKey unitKey = unitDefinition != null ? unitDefinition.Key : EntityKey.None;
                return new PlayerLoadoutEntry(unitKey, count);
            }
        }

        [Serializable]
        private struct MainDeck
        {
            [Tooltip("이 덱을 쓰는 메인입니다. Role이 MainCharacter인 유닛이어야 하며 기본 메인(Main Character)은 적지 않습니다.")]
            [SerializeField] private UnitDataSO mainCharacter;
            [SerializeField] private Entry[] entries;
            [Tooltip("이 메인 다음 Entries의 수량 순서로 펼친 grant의 초기 선택 인덱스입니다(0 = 메인).")]
            [SerializeField] private int[] initialDeckGrantIndices;

            public PlayerMainStarterDeck ToData()
            {
                EntityKey mainKey = mainCharacter != null ? mainCharacter.Key : EntityKey.None;
                return new PlayerMainStarterDeck(mainKey, new PlayerStarterDeck(ToEntries(entries), initialDeckGrantIndices));
            }
        }

        [SerializeField, Min(1)] private int loadoutKey = 1;
        [Header("기본 메인 · 기본 덱")]
        [Tooltip("메인을 고르지 않은 새 Run의 메인입니다. Role이 MainCharacter인 유닛이어야 합니다.")]
        [SerializeField] private UnitDataSO mainCharacter;
        [Tooltip("기본 메인과, 아래 Main Decks에 줄이 없는 메인이 받는 시작 서브입니다.")]
        [SerializeField] private Entry[] entries = new Entry[0];
        [Tooltip("메인 다음 Entries의 수량 순서로 펼친 grant의 초기 선택 인덱스입니다(0 = 메인).")]
        [SerializeField] private int[] initialDeckGrantIndices = Array.Empty<int>();
        [Header("메인별 시작 덱")]
        [Tooltip("메인마다 다른 시작 덱입니다. 로비에서 고른 메인의 줄이 있으면 기본 덱 대신 그 줄을 씁니다.")]
        [SerializeField] private MainDeck[] mainDecks = new MainDeck[0];
        [Header("공통")]
        [Tooltip("각 스테이지 첫 손패 수(메인 포함)입니다. 서브는 이 값 - 1과 보유 수 중 작은 만큼 뽑습니다. 기본 5 = 메인 1 + 서브 최대 4.")]
        [SerializeField, Min(1)] private int startingHandSize = InitialDrawPlan.DefaultStartingHandSize;
        // 셔플 시드는 스테이지마다 다르게 섞이도록 스테이지 TimelineSeed를 쓰므로 입력 항목이 없다.
        [Tooltip("새 Run 시작 때 지급하는 Run 재화(상점·회복용)입니다. 임시 값이며 Excel DT가 들어오면 그쪽으로 옮깁니다.")]
        [SerializeField, Min(0)] private int startingRunCurrency;

        /// <summary>다른 SO가 이 구성을 참조할 때 쓰는 키입니다.</summary>
        internal int LoadoutKey => loadoutKey;

        public override IData GetData()
        {
            var decks = new PlayerMainStarterDeck[mainDecks?.Length ?? 0];
            for (int i = 0; i < decks.Length; i++)
                decks[i] = mainDecks[i].ToData();
            EntityKey mainCharacterKey = mainCharacter != null ? mainCharacter.Key : EntityKey.None;
            return new PlayerLoadoutData(loadoutKey, mainCharacterKey, ToEntries(entries), startingHandSize, startingRunCurrency,
                initialDeckGrantIndices, decks);
        }

        private static PlayerLoadoutEntry[] ToEntries(Entry[] source)
        {
            var data = new PlayerLoadoutEntry[source?.Length ?? 0];
            for (int i = 0; i < data.Length; i++)
                data[i] = source[i].ToData();
            return data;
        }
    }
}
