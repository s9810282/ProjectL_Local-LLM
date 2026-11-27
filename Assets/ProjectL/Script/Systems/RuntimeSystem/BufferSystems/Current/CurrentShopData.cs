using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Shop;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Current
{
    /// <summary>
    /// 현재 방문의 고정 상품, 구매 이력과 고용 가능 상태다. 한 방문에서 상품 칸은 한 번씩 사고(<see cref="IsPurchased"/>),
    /// 훈련은 (유닛, 특성) 칸마다 한 번씩 한다(<see cref="IsTrained"/>, 2026-11-27).
    /// </summary>
    public sealed class CurrentShopData
    {
        private static readonly (CharacterInstanceId OwnedId, TraitKey TraitKey)[] NoneTrained =
            Array.Empty<(CharacterInstanceId, TraitKey)>();
        private readonly int _unavailableRecruitMask;
        // 이번 방문에 훈련한 (유닛, 특성)입니다. 마지막 영수증(TrainingReceipt)을 포함합니다.
        private readonly (CharacterInstanceId OwnedId, TraitKey TraitKey)[] _trained;

        public CharacterInstanceId MainId { get; }
        public IReadOnlyList<ShopPurchaseSnapshot> Offers { get; }
        public int PurchasedMask { get; }
        /// <summary>이번 방문에서 한 번이라도 구매했는지 나타낸다.</summary>
        public bool HasPurchase => PurchasedMask != 0 || TrainingReceipt != null;
        public StageEntryId EntryId { get; }
        public ShopVisitKind VisitKind { get; }

        internal TrainingVisitDefinition TrainingDefinition { get; }
        public long TrainingRosterRevision { get; }
        /// <summary>지금 살 수 있는 훈련 선택지다. 이번 방문에 이미 훈련한 (유닛, 특성)은 들어 있지 않다.</summary>
        public IReadOnlyList<TrainingChoiceSnapshot> TrainingChoices { get; }
        /// <summary>마지막 훈련의 영수증이다.</summary>
        public TrainingReceiptSnapshot TrainingReceipt { get; }
        /// <summary>마지막 훈련의 구매 직전 값입니다. 다음 구매에는 TrainingChoices를 사용합니다.</summary>
        public TrainingChoiceSnapshot TrainingPurchase { get; }

        internal CurrentShopData(IReadOnlyList<ShopPurchaseSnapshot> offers, StageEntryId entryId, int purchasedMask = 0, ShopVisitKind visitKind = ShopVisitKind.Ordinary, CharacterInstanceId mainId = default,
            TrainingVisitDefinition training = null, IReadOnlyList<OwnedCharacterRecord> owned = null,
            int balance = 0, long rosterRevision = 0, TrainingReceiptSnapshot trainingReceipt = null,
            TrainingChoiceSnapshot trainingPurchase = null, int unavailableRecruitMask = 0,
            IReadOnlyList<(CharacterInstanceId OwnedId, TraitKey TraitKey)> trained = null)
        {
            if (entryId.IsEmpty) throw new ArgumentException("상점 방문 식별자가 필요합니다.", nameof(entryId));
            if (!Enum.IsDefined(typeof(ShopVisitKind), visitKind)) throw new ArgumentOutOfRangeException(nameof(visitKind));
            if ((visitKind == ShopVisitKind.Training) != (training != null) ||
                training != null && (offers.Count != 0 || purchasedMask != 0 || owned == null || rosterRevision < 0) ||
                training == null && trainingReceipt != null)
                throw new ArgumentException("훈련 방문에는 훈련 정의와 보유 원본만 필요합니다.");
            TrainingDefinition = training;
            TrainingRosterRevision = rosterRevision;
            TrainingReceipt = trainingReceipt;
            TrainingPurchase = trainingPurchase;
            _trained = CopyTrained(trained, trainingReceipt);
            TrainingChoices = training == null ? Array.Empty<TrainingChoiceSnapshot>() :
                ExcludeTrained(TrainingRules.Choices(training, owned, balance), _trained);
            MainId = mainId;
            VisitKind = visitKind;
            Offers = CopyOffers(offers);
            foreach (var offer in Offers)
                if ((offer.Kind == ShopProductKind.Enhancement) != (visitKind == ShopVisitKind.Enhancement))
                    throw new ArgumentException("방문 종류와 상품 종류가 다릅니다.", nameof(offers));
            if (purchasedMask < 0 || purchasedMask >= 1 << Offers.Count)
                throw new ArgumentOutOfRangeException(nameof(purchasedMask));
            if (unavailableRecruitMask < 0 || unavailableRecruitMask >= 1 << Offers.Count)
                throw new ArgumentOutOfRangeException(nameof(unavailableRecruitMask));
            _unavailableRecruitMask = unavailableRecruitMask;
            PurchasedMask = purchasedMask;
            EntryId = entryId;
        }

        internal static IReadOnlyList<ShopPurchaseSnapshot> CopyOffers(IReadOnlyList<ShopPurchaseSnapshot> offers)
        {
            if (offers == null || offers.Count > ShopOfferLimits.Maximum)
                throw new ArgumentException("상점 상품 슬롯 수가 계약과 다릅니다.", nameof(offers));
            var copy = new ShopPurchaseSnapshot[offers.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (offers[i] == null || offers[i].OfferId.Value != i + 1)
                    throw new ArgumentException("상점 상품은 슬롯 번호 순서로 지정해야 합니다.");
                copy[i] = offers[i];
            }

            return Array.AsReadOnly(copy);
        }

        public bool IsPurchased(ShopOfferId id)
        {
            return id.Value >= 1 && id.Value <= Offers.Count &&
                   (PurchasedMask & (1 << (id.Value - 1))) != 0;
        }

        public bool TryGetOffer(ShopOfferId id, out ShopPurchaseSnapshot offer)
        {
            offer = id.Value >= 1 && id.Value <= Offers.Count ? Offers[id.Value - 1] : null;
            return offer != null;
        }

        /// <summary>이번 방문에 이 (유닛, 특성)을 훈련했는지 나타낸다. 훈련한 칸은 같은 방문에서 다시 훈련할 수 없다.</summary>
        public bool IsTrained(CharacterInstanceId ownedId, TraitKey traitKey)
        {
            for (int i = 0; i < _trained.Length; i++)
                if (_trained[i].OwnedId == ownedId && _trained[i].TraitKey == traitKey) return true;
            return false;
        }

        private static (CharacterInstanceId OwnedId, TraitKey TraitKey)[] CopyTrained(
            IReadOnlyList<(CharacterInstanceId OwnedId, TraitKey TraitKey)> trained, TrainingReceiptSnapshot last)
        {
            if (trained == null || trained.Count == 0)
                return last == null ? NoneTrained : new[] { (last.OwnedId, last.TraitKey) };
            if (last == null) throw new ArgumentException("훈련 목록이 있으면 마지막 영수증이 필요합니다.", nameof(trained));
            var copy = new (CharacterInstanceId OwnedId, TraitKey TraitKey)[trained.Count];
            bool hasLast = false;
            for (int i = 0; i < copy.Length; i++)
            {
                for (int j = 0; j < i; j++)
                    if (copy[j].OwnedId == trained[i].OwnedId && copy[j].TraitKey == trained[i].TraitKey)
                        throw new ArgumentException("훈련 목록에 같은 칸이 두 번 있습니다.", nameof(trained));
                copy[i] = trained[i];
                hasLast |= trained[i].OwnedId == last.OwnedId && trained[i].TraitKey == last.TraitKey;
            }
            if (!hasLast) throw new ArgumentException("훈련 목록은 마지막 영수증의 칸을 포함해야 합니다.", nameof(trained));
            return copy;
        }

        private static IReadOnlyList<TrainingChoiceSnapshot> ExcludeTrained(IReadOnlyList<TrainingChoiceSnapshot> choices,
            (CharacterInstanceId OwnedId, TraitKey TraitKey)[] trained)
        {
            if (trained.Length == 0) return choices;
            var open = new List<TrainingChoiceSnapshot>(choices.Count);
            foreach (TrainingChoiceSnapshot choice in choices)
            {
                bool done = false;
                for (int i = 0; i < trained.Length && !done; i++)
                    done = trained[i].OwnedId == choice.OwnedId && trained[i].TraitKey == choice.TraitKey;
                if (!done) open.Add(choice);
            }
            return open.AsReadOnly();
        }

        /// <summary>현재 방문에서 보유 한도에 걸린 용병 상품인지 표시한다. 재화는 Currency Buffer에서 읽는다.</summary>
        public bool IsRecruitmentUnavailable(ShopOfferId id)
        {
            return TryGetOffer(id, out var offer) && offer.Kind == ShopProductKind.Unit &&
                   ((_unavailableRecruitMask | PurchasedMask) & (1 << (id.Value - 1))) != 0;
        }

        internal CurrentShopData WithTrainingPurchase(TrainingReceiptSnapshot receipt, IReadOnlyList<OwnedCharacterRecord> owned,
            int balance, long rosterRevision)
        {
            if (VisitKind != ShopVisitKind.Training || receipt == null || IsTrained(receipt.OwnedId, receipt.TraitKey))
                throw new InvalidOperationException("훈련 방문의 구매 상태가 맞지 않습니다.");
            var trained = new (CharacterInstanceId OwnedId, TraitKey TraitKey)[_trained.Length + 1];
            Array.Copy(_trained, trained, _trained.Length);
            trained[_trained.Length] = (receipt.OwnedId, receipt.TraitKey);
            return new CurrentShopData(Offers, EntryId, visitKind: VisitKind, mainId: MainId,
                training: TrainingDefinition, owned: owned, balance: balance, rosterRevision: rosterRevision, trainingReceipt: receipt,
                trainingPurchase: TrainingChoices.FirstOrDefault(c => c.OwnedId == receipt.OwnedId && c.TraitKey == receipt.TraitKey)
                    ?? throw new InvalidOperationException("영수증의 선택지가 훈련 방문 목록에 없습니다."),
                trained: trained);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal CurrentShopData WithTrainingBalance(IReadOnlyList<OwnedCharacterRecord> owned, int balance)
        {
            if (VisitKind != ShopVisitKind.Training)
                throw new InvalidOperationException("훈련 방문의 잔액만 갱신할 수 있습니다.");
            return new CurrentShopData(Offers, EntryId, visitKind: VisitKind, mainId: MainId,
                training: TrainingDefinition, owned: owned, balance: balance, rosterRevision: TrainingRosterRevision,
                trainingReceipt: TrainingReceipt, trainingPurchase: TrainingPurchase, trained: _trained);
        }
#endif

        internal CurrentShopData WithPurchase(ShopOfferId id, int? unavailableRecruitMask)
        {
            if (!TryGetOffer(id, out _) || IsRecruitmentUnavailable(id))
                throw new InvalidOperationException("구매할 상품 슬롯의 현재 상태가 맞지 않습니다.");
            return new CurrentShopData(Offers, EntryId, PurchasedMask | (1 << (id.Value - 1)), VisitKind, MainId,
                unavailableRecruitMask: unavailableRecruitMask ?? _unavailableRecruitMask);
        }
    }
}
