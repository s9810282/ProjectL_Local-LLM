using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Loadout.Item
{
    /// <summary>플레이어 시작 덱의 유닛 하나와 수량입니다.</summary>
    public readonly struct PlayerLoadoutEntry
    {
        public EntityKey UnitKey { get; }
        public int Count { get; }

        public PlayerLoadoutEntry(EntityKey unitKey, int count)
        {
            UnitKey = unitKey;
            Count = count;
        }
    }

    /// <summary>
    /// 메인 하나와 함께 받는 시작 서브 목록과 초기 덱 선택 번호입니다.
    /// 번호는 펼친 지급 순서(메인 먼저, 그다음 항목을 Count만큼)를 가리킵니다.
    /// </summary>
    public sealed class PlayerStarterDeck
    {
        public IReadOnlyList<PlayerLoadoutEntry> Entries { get; }
        public IReadOnlyList<int> InitialDeckGrantIndices { get; }

        public PlayerStarterDeck(PlayerLoadoutEntry[] entries, int[] initialDeckGrantIndices)
        {
            Entries = Array.AsReadOnly((PlayerLoadoutEntry[])(entries?.Clone() ?? Array.Empty<PlayerLoadoutEntry>()));
            InitialDeckGrantIndices = Array.AsReadOnly((int[])(initialDeckGrantIndices?.Clone() ?? Array.Empty<int>()));
        }

        internal void Validate(string owner)
        {
            var keys = new HashSet<EntityKey>();
            foreach (PlayerLoadoutEntry entry in Entries)
            {
                if (entry.UnitKey == EntityKey.None)
                    throw new InvalidOperationException($"[PlayerLoadoutData] Entry unit is missing. {owner}");
                if (entry.Count < 1)
                    throw new InvalidOperationException($"[PlayerLoadoutData] Entry count must be at least 1. {owner}");
                // Core RunCharacterDeckSpec과 같이 같은 유닛은 한 줄로 적습니다.
                if (!keys.Add(entry.UnitKey))
                    throw new InvalidOperationException($"[PlayerLoadoutData] Duplicate entry unit {entry.UnitKey}. {owner}");
            }
        }

        internal void ValidateInitialDeckIndices(string owner)
        {
            if (InitialDeckGrantIndices.Count == 0)
                throw new InvalidOperationException($"[PlayerLoadoutData] InitialDeckGrantIndices must not be empty. {owner}");

            int grantCount = 1;
            foreach (PlayerLoadoutEntry entry in Entries)
                grantCount += entry.Count;

            var seen = new HashSet<int>();
            foreach (int index in InitialDeckGrantIndices)
            {
                if (index < 0 || index >= grantCount)
                    throw new InvalidOperationException(
                        $"[PlayerLoadoutData] Initial deck index {index} is outside the expanded grant range [0, {grantCount}). {owner}");
                if (!seen.Add(index))
                    throw new InvalidOperationException($"[PlayerLoadoutData] Duplicate initial deck index {index}. {owner}");
            }
        }
    }

    /// <summary>특정 메인을 골랐을 때 기본 덱 대신 쓰는 시작 덱입니다.</summary>
    public readonly struct PlayerMainStarterDeck
    {
        public EntityKey MainCharacterKey { get; }
        public PlayerStarterDeck Deck { get; }

        public PlayerMainStarterDeck(EntityKey mainCharacterKey, PlayerStarterDeck deck)
        {
            MainCharacterKey = mainCharacterKey;
            Deck = deck;
        }
    }

    /// <summary>
    /// 플레이어 시작 구성입니다. Core가 받는 순수 C# 데이터이며 PlayerLoadoutDataSO가 생성합니다.
    /// </summary>
    /// <remarks>
    /// 새 Run 시작(StartNewRun)이 메인 캐릭터와 그 메인의 시작 덱으로 로스터를 만들고, 시작 Run 재화를 지급하고, 첫 손패 수를 Run에 기록합니다.
    /// 시작 덱은 고른 메인의 <see cref="MainDecks"/> 줄이 있으면 그것, 없으면 <see cref="DefaultDeck"/>입니다(<see cref="DeckFor"/> 한 곳).
    /// 셔플 시드는 스테이지마다 다르게 섞이도록 스테이지 TimelineSeed를 쓰므로 여기에 두지 않습니다.
    /// </remarks>
    public sealed class PlayerLoadoutData : IData
    {
        public int LoadoutKey { get; }
        /// <summary>메인을 고르지 않은 새 Run의 메인입니다. 이 메인은 늘 <see cref="DefaultDeck"/>을 씁니다.</summary>
        public EntityKey MainCharacterKey { get; }
        /// <summary>기본 메인과, 자기 덱이 없는 메인이 쓰는 시작 덱입니다.</summary>
        public PlayerStarterDeck DefaultDeck { get; }
        /// <summary>메인마다 따로 지정한 시작 덱입니다. 기본 메인은 여기에 적지 않습니다.</summary>
        public IReadOnlyList<PlayerMainStarterDeck> MainDecks { get; }
        /// <summary>기본 덱의 시작 서브입니다(<see cref="DefaultDeck"/>.Entries).</summary>
        public IReadOnlyList<PlayerLoadoutEntry> Entries => DefaultDeck.Entries;
        /// <summary>기본 덱의 초기 덱 선택 번호입니다(<see cref="DefaultDeck"/>.InitialDeckGrantIndices).</summary>
        public IReadOnlyList<int> InitialDeckGrantIndices => DefaultDeck.InitialDeckGrantIndices;
        /// <summary>각 스테이지 첫 손패 수(메인 포함). 첫 손패에만 적용되며 덱에서 뽑는 서브 수는 이 값 - 1입니다.</summary>
        public int StartingHandSize { get; }
        /// <summary>새 Run 시작 때 지급하는 Run 재화(상점·회복용)입니다. 전투의 스테이지 골드와 별개입니다.</summary>
        public int StartingRunCurrency { get; }

        public PlayerLoadoutData(
            int loadoutKey,
            EntityKey mainCharacterKey,
            PlayerLoadoutEntry[] entries,
            int startingHandSize,
            int startingRunCurrency = 0, int[] initialDeckGrantIndices = null,
            PlayerMainStarterDeck[] mainDecks = null)
        {
            LoadoutKey = loadoutKey;
            MainCharacterKey = mainCharacterKey;
            DefaultDeck = new PlayerStarterDeck(entries, initialDeckGrantIndices);
            MainDecks = Array.AsReadOnly((PlayerMainStarterDeck[])(mainDecks?.Clone() ?? Array.Empty<PlayerMainStarterDeck>()));
            StartingHandSize = startingHandSize;
            StartingRunCurrency = startingRunCurrency;
        }

        /// <summary>그 메인으로 새 Run을 시작할 때 쓰는 시작 덱입니다. 자기 덱이 없으면 기본 덱입니다.</summary>
        public PlayerStarterDeck DeckFor(EntityKey mainCharacterKey)
        {
            foreach (PlayerMainStarterDeck mainDeck in MainDecks)
            {
                if (mainDeck.MainCharacterKey == mainCharacterKey)
                    return mainDeck.Deck;
            }
            return DefaultDeck;
        }

        public void Validate()
        {
            if (LoadoutKey < 1)
                throw new InvalidOperationException("[PlayerLoadoutData] LoadoutKey must be positive.");
            if (MainCharacterKey == EntityKey.None)
                throw new InvalidOperationException($"[PlayerLoadoutData] Main character is missing. LoadoutKey: {LoadoutKey}");
            if (StartingHandSize < 1)
                throw new InvalidOperationException($"[PlayerLoadoutData] StartingHandSize must be at least 1 (main character). LoadoutKey: {LoadoutKey}");
            if (StartingRunCurrency < 0)
                throw new InvalidOperationException($"[PlayerLoadoutData] StartingRunCurrency must not be negative. LoadoutKey: {LoadoutKey}");

            DefaultDeck.Validate(DefaultOwner);

            var mains = new HashSet<EntityKey>();
            foreach (PlayerMainStarterDeck mainDeck in MainDecks)
            {
                if (mainDeck.MainCharacterKey == EntityKey.None)
                    throw new InvalidOperationException($"[PlayerLoadoutData] Main deck main character is missing. LoadoutKey: {LoadoutKey}");
                // 기본 메인의 덱은 DefaultDeck 하나뿐입니다. 두 곳에 적으면 어느 쪽이 원본인지 헷갈립니다.
                if (mainDeck.MainCharacterKey == MainCharacterKey)
                    throw new InvalidOperationException(
                        $"[PlayerLoadoutData] Main deck for the default main {MainCharacterKey} must be written as the default deck. LoadoutKey: {LoadoutKey}");
                if (!mains.Add(mainDeck.MainCharacterKey))
                    throw new InvalidOperationException(
                        $"[PlayerLoadoutData] Duplicate main deck for {mainDeck.MainCharacterKey}. LoadoutKey: {LoadoutKey}");
                if (mainDeck.Deck == null)
                    throw new InvalidOperationException(
                        $"[PlayerLoadoutData] Main deck for {mainDeck.MainCharacterKey} is missing. LoadoutKey: {LoadoutKey}");
                mainDeck.Deck.Validate(MainOwner(mainDeck.MainCharacterKey));
            }
        }

        /// <summary>
        /// 모든 시작 덱의 초기 덱 선택 번호 모양만 검사합니다(E2 인계 §3).
        /// DB 표 생성 때만 부릅니다. 새 Run 시작의 <see cref="Validate"/>에 넣으면 Core가 돌려주는 구체 덱 사유보다 예외가 먼저 납니다.
        /// 덱 규칙(메인 하나·최대 장수·메인 0번)은 Core <c>DeckRules</c>가 원본이라 여기서 다시 검사하지 않습니다.
        /// </summary>
        public void ValidateInitialDeckIndices()
        {
            DefaultDeck.ValidateInitialDeckIndices(DefaultOwner);
            foreach (PlayerMainStarterDeck mainDeck in MainDecks)
                mainDeck.Deck?.ValidateInitialDeckIndices(MainOwner(mainDeck.MainCharacterKey));
        }

        private string DefaultOwner => $"LoadoutKey: {LoadoutKey}";

        private string MainOwner(EntityKey main) => $"LoadoutKey: {LoadoutKey}, Main deck: {main}";
    }
}
