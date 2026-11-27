using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Trait.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Descriptions.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>훈련소의 유닛·특성 선택과 비교 표시를 만듭니다. 구매 판정은 기존 Core 선택지만 사용합니다.</summary>
    /// <remarks>
    /// 한 방문에서 (유닛, 특성) 칸마다 한 번씩 훈련합니다. 등급·가격·다음 명령의 기대 등급은 늘 최신
    /// <see cref="CurrentShopData.TrainingChoices"/>(이번 방문에 훈련한 칸은 빠짐)에서, 훈련한 칸의 완료 표시는
    /// <see cref="CurrentShopData.IsTrained"/>에서 읽습니다. 마지막 영수증(<see cref="CurrentShopData.TrainingPurchase"/>)은
    /// 끝까지 올린 칸의 오른 등급 표시에만 씁니다(2026-11-27).
    /// </remarks>
    internal sealed class TrainingPopupModelBuilder : IShopPopupModelBuilder
    {
        private readonly ICurrentProgressBufferReadSink _current;
        private readonly ICharacterBufferReadSink _characters;
        private readonly ICurrencyBufferReadSink _currency;
        private readonly IRunDeckReadSink _deck;
        private readonly ICharacterStatsReadSink _stats;
        private readonly ICharacterStatsRequestSink _statsRequests;
        private readonly IUnitVisualTableQuery _units;
        private readonly ITraitVisualTableQuery _traits;
        private readonly IStageOfferTextTableQuery _texts;
        private readonly TrainingScreenModel _model = new();
        private readonly List<OwnedCharacterRecord> _ordered = new();
        private readonly List<TraitKey> _keys = new();
        private readonly HashSet<CharacterInstanceId> _seen = new();
        private CharacterInstanceId _selectedUnit;
        private TraitKey _selectedTrait;
        private StageEntryId _entry;
        private CharacterStatsQueryResult _lastStats;
        private RunDeckSnapshot _lastDeck;
        private long _lastRoster = -1;
        private TrainingChoiceSnapshot _selectedOffer;

        internal TrainingPopupModelBuilder(ICurrentProgressBufferReadSink current, ICharacterBufferReadSink characters,
            ICurrencyBufferReadSink currency, IRunDeckReadSink deck, ICharacterStatsReadSink stats,
            IUnitVisualTableQuery units, ITraitVisualTableQuery traits, IStageOfferTextTableQuery texts,
            ICharacterStatsRequestSink statsRequests)
        {
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _currency = currency ?? throw new ArgumentNullException(nameof(currency));
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _stats = stats ?? throw new ArgumentNullException(nameof(stats));
            _statsRequests = statsRequests ?? throw new ArgumentNullException(nameof(statsRequests));
            _units = units ?? throw new ArgumentNullException(nameof(units));
            _traits = traits ?? throw new ArgumentNullException(nameof(traits));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        }

        public ShopVisitContext Context { get; private set; }
        public bool NeedsRefresh => !ReferenceEquals(_lastStats, _stats.ReadOwned()) ||
            _lastRoster != _characters.RosterRevision ||
            _deck.TryGetCurrent(out RunDeckSnapshot deck) && !ReferenceEquals(deck, _lastDeck);

        public bool TrySelectCard(int index)
        {
            if (_current.Shop == null) return false;
            if (index >= 0 && index < _ordered.Count)
            {
                _selectedUnit = _ordered[index].Id;
                _selectedTrait = TraitKey.None;
                return true;
            }
            int traitIndex = index - TrainingScreenModel.TraitSlotStart;
            if (traitIndex < 0 || traitIndex >= _keys.Count || !_model.Traits[traitIndex].CanSelect) return false;
            _selectedTrait = _keys[traitIndex];
            return true;
        }

        public bool TryBack() => false;

        public bool TryGetCommand(int index, out ShopViewCommandData command)
        {
            command = default;
            if (index != TrainingScreenModel.UpgradeSlot || !_model.CanUpgrade || _selectedOffer == null) return false;
            command = ShopViewCommandData.PurchaseTraining(Context, _selectedOffer.OwnedId, _selectedOffer.TraitKey,
                _selectedOffer.CurrentRank);
            return true;
        }

        public StageOfferPopupModel Build()
        {
            CurrentShopData shop = _current.Shop;
            if (shop == null || shop.VisitKind != ShopVisitKind.Training || !_current.HasSelection)
                throw new InvalidOperationException("[TrainingPopup] 현재 훈련 방문이 필요합니다.");
            if (!_deck.TryGetCurrent(out _lastDeck))
                throw new InvalidOperationException("[TrainingPopup] 확정 Run 덱이 필요합니다.");
            _lastStats = _stats.ReadOwned();
            if (_lastStats.Status == CharacterStatsQueryStatus.Pending) _statsRequests.RequestRefresh();
            _lastRoster = _characters.RosterRevision;
            if (_entry != shop.EntryId)
            {
                _entry = shop.EntryId;
                _selectedUnit = default;
                _selectedTrait = TraitKey.None;
            }
            Context = new ShopVisitContext(_current.CurrentMapKey, new StageNodeId(_current.CurrentStage.NodeId),
                new StageKey(_current.CurrentStage.StageKey), shop.EntryId);
            StageOfferTextData text = _texts.GetForStage(_current.CurrentStage.StageKey);
            _model.Reset(text.EventName, text.FormatLine(StageOfferLineKind.TrainingPrompt),
                text.FormatGold(_currency.Amount), true, true, text.ExitButtonText);
            _model.RosterHeader = text.FormatLine(StageOfferLineKind.TrainingRosterHeader);
            _model.TraitHeader = text.FormatLine(StageOfferLineKind.TrainingSelectTraitHeader);
            _model.CurrentHeader = text.FormatLine(StageOfferLineKind.TrainingCurrentHeader);
            _model.NextHeader = text.FormatLine(StageOfferLineKind.TrainingNextHeader);
            OrderUnits();
            if (_ordered.Count == 0 || _ordered.Count > TrainingScreenModel.UnitCapacity)
                throw new InvalidOperationException($"[TrainingPopup] 유닛 행 수가 구성과 맞지 않습니다: {_ordered.Count}.");
            // 구매 뒤에도 플레이어가 고른 유닛·특성을 유지합니다. 산 칸은 산 순간 이미 고른 칸입니다.
            if (!_seen.Contains(_selectedUnit)) _selectedUnit = _ordered[0].Id;
            _model.Units.Clear();
            OwnedCharacterRecord selected = null;
            foreach (OwnedCharacterRecord unit in _ordered)
            {
                UnitVisualData visual = _units.GetUnitVisual(unit.CharacterKey);
                bool isSelected = unit.Id == _selectedUnit;
                _model.Units.Add(new TrainingSelectionContent(visual.InfoIcon, visual.DisplayName,
                    text.FormatLine(StageOfferLineKind.TrainingUnitLevel, unit.Level), string.Empty, isSelected, true, unit.Id));
                if (isSelected) selected = unit;
            }
            UnitVisualData selectedVisual = _units.GetUnitVisual(selected.CharacterKey);
            _model.SelectedUnitName = selectedVisual.DisplayName;
            _model.SelectedUnitIcon = selectedVisual.InfoIcon;
            BuildTraits(shop, selected, text);
            return _model;
        }

        private void OrderUnits()
        {
            _ordered.Clear();
            _seen.Clear();
            foreach (CharacterInstanceId id in _lastDeck.OrderedIds)
            {
                if (!_characters.TryGetOwned(id, out OwnedCharacterRecord unit))
                    throw new InvalidOperationException($"[TrainingPopup] 출전 유닛 {id}가 보유 목록에 없습니다.");
                if (_seen.Add(id)) _ordered.Add(unit);
            }
            foreach (OwnedCharacterRecord unit in _characters.Owned)
                if (_seen.Add(unit.Id)) _ordered.Add(unit);
        }

        private void BuildTraits(CurrentShopData shop, OwnedCharacterRecord unit, StageOfferTextData text)
        {
            _keys.Clear();
            // 획득 이력의 칸을 유지하므로 최대 단계 등으로 후보에서 빠진 특성도 사라지지 않습니다.
            foreach (var selection in unit.Growth.Selections)
                if (!_keys.Contains(selection.TraitKey)) _keys.Add(selection.TraitKey);
            foreach (TrainingChoiceSnapshot choice in shop.TrainingChoices)
                if (choice.OwnedId == unit.Id && !_keys.Contains(choice.TraitKey)) _keys.Add(choice.TraitKey);
            if (shop.TrainingPurchase != null && shop.TrainingPurchase.OwnedId == unit.Id &&
                !_keys.Contains(shop.TrainingPurchase.TraitKey))
                _keys.Add(shop.TrainingPurchase.TraitKey);
            if (_keys.Count > TrainingScreenModel.TraitCapacity)
                throw new InvalidOperationException($"[TrainingPopup] 특성 {_keys.Count}개가 두 칸 구성을 넘습니다.");
            if (!_keys.Contains(_selectedTrait)) _selectedTrait = TraitKey.None;
            if (_selectedTrait == TraitKey.None)
                foreach (TraitKey key in _keys)
                    if (FindOffer(shop, key) != null) { _selectedTrait = key; break; }

            _model.Traits.Clear();
            foreach (TraitKey key in _keys)
            {
                TraitVisualData visual = TraitVisual(key);
                // Core 선택지에는 이번 방문에 훈련한 칸이 없습니다. 훈련 여부는 Core의 IsTrained가 말합니다(2026-11-27).
                TrainingChoiceSnapshot offer = FindOffer(shop, key);
                bool trained = shop.IsTrained(unit.Id, key);
                // 살 수 있으면 최신 선택지의 "지금 → 다음"을, 마지막으로 훈련한 칸이면 영수증의 오른 등급을 씁니다.
                string rank = offer != null ? Rank(offer.CurrentRank) + " → " + Rank(offer.NextRank)
                    : IsLastPurchase(shop, unit.Id, key) ? Rank(shop.TrainingPurchase.NextRank) : ReadRank(unit.Id, key);
                // 후보 없음은 최대 단계·미지원 등 원인을 구분할 공개 값이 아직 없습니다. 최대 단계로 추측하지 않습니다.
                string status = offer != null ? string.Empty : trained ? text.CompletedButtonText : text.UnavailableButtonText;
                string name = offer == null ? visual.DisplayName : visual.GrowthName ?? offer.Name;
                _model.Traits.Add(new TrainingSelectionContent(visual.Icon, name,
                    status, rank, key == _selectedTrait, offer != null));
            }
            while (_model.Traits.Count < TrainingScreenModel.TraitCapacity)
                _model.Traits.Add(new TrainingSelectionContent(null, text.FormatLine(StageOfferLineKind.TrainingEmptySlot),
                    string.Empty, string.Empty, false, false));

            _selectedOffer = FindOffer(shop, _selectedTrait);
            // 골드 부족은 Core 선택지의 CanPurchase가 말합니다. 이번 방문에 훈련한 칸과 마지막 단계에 닿은 특성은 선택지가 없어 잠깁니다.
            _model.CanUpgrade = _selectedOffer != null && _selectedOffer.CanPurchase &&
                _lastStats.Status == CharacterStatsQueryStatus.Ready;
            _model.UpgradeLabel = _selectedOffer == null && shop.IsTrained(unit.Id, _selectedTrait)
                ? text.CompletedButtonText : text.FormatLine(StageOfferLineKind.TrainingUpgradeLabel);
            _model.Price = _selectedOffer != null ? text.FormatPrice(_selectedOffer.Price) : string.Empty;
            TraitVisualData selected = _selectedOffer == null ? null : TraitVisual(_selectedOffer.TraitKey);
            _model.DetailTitle = selected?.GrowthName ?? _selectedOffer?.Name ?? text.FormatLine(StageOfferLineKind.TrainingChooseTrait);
            _model.CurrentDescription = string.Empty;
            _model.NextDescription = string.Empty;
            _model.CurrentRank = string.Empty;
            _model.NextRank = string.Empty;
            if (_selectedOffer == null || _lastStats.Status == CharacterStatsQueryStatus.Pending) return;
            _model.CurrentRank = Rank(_selectedOffer.CurrentRank);
            _model.NextRank = Rank(_selectedOffer.NextRank);
            TraitSpec settings = ReadSettings(unit.Id, _selectedOffer.TraitKey);
            _model.CurrentDescription = TrainingRankDescription.Format(selected, _selectedOffer.CurrentValues, settings, text);
            _model.NextDescription = TrainingRankDescription.Format(selected, _selectedOffer.NextValues, settings, text,
                _selectedOffer.CurrentValues);
        }

        // 다음 명령의 등급·가격 원본은 최신 선택지 하나입니다. 영수증(TrainingPurchase)은 이전 거래라 여기서 읽지 않습니다.
        private TrainingChoiceSnapshot FindOffer(CurrentShopData shop, TraitKey key)
        {
            if (key == TraitKey.None) return null;
            foreach (TrainingChoiceSnapshot offer in shop.TrainingChoices)
                if (offer.OwnedId == _selectedUnit && offer.TraitKey == key) return offer;
            return null;
        }

        // 마지막 단계에 닿아 선택지가 사라진 칸의 오른 등급은 마지막 영수증에서만 읽을 수 있습니다.
        private static bool IsLastPurchase(CurrentShopData shop, CharacterInstanceId unit, TraitKey key) =>
            key != TraitKey.None && shop.TrainingPurchase != null &&
            shop.TrainingPurchase.OwnedId == unit && shop.TrainingPurchase.TraitKey == key;

        private TraitVisualData TraitVisual(TraitKey key) => _traits.TryGetTraitVisual(key, out TraitVisualData visual)
            ? visual : throw new InvalidOperationException($"[TrainingPopup] {key}의 외형이 없습니다.");

        private TraitSpec ReadSettings(CharacterInstanceId id, TraitKey key)
        {
            foreach (OwnedCharacterStatsSnapshot stats in _lastStats.Items)
                if (stats.OwnedId == id)
                    return TraitDescriptionFormatter.ReadSettings(stats.TraitSettings, key) ??
                        throw new InvalidOperationException($"[TrainingPopup] {id}/{key}의 게시된 특성 설정이 없습니다.");
            throw new InvalidOperationException($"[TrainingPopup] {id}의 게시된 표시값이 없습니다. 상태: {_lastStats.Status}.");
        }

        private string ReadRank(CharacterInstanceId id, TraitKey key)
        {
            foreach (OwnedCharacterStatsSnapshot stats in _lastStats.Items)
                if (stats.OwnedId == id && stats.TraitRanks.TryGetValue(key, out int rank)) return Rank(rank);
            return string.Empty;
        }

        private static string Rank(int rank) => rank switch { 1 => "I", 2 => "II", 3 => "III", _ => rank.ToString() };
    }
}
