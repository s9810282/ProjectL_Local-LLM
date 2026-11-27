using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>
    /// 현재 방문·Run 재화와 상품별 내용 생성기를 연결해 재사용 표시 모델을 채우고, 카드 번호가 가리키는 상품을 기억합니다.
    /// </summary>
    /// <remarks>
    /// 규칙 판단은 하지 않습니다. 골드가 부족해도 버튼을 끄지 않고(Core가 거절 사유로 답함), 한 번 샀다고 방문 전체를 잠그지 않습니다.
    /// 카드마다 Core가 게시한 방문 사실로 상품 종류 표시가 정한 버튼 허용이 그 칸의 구매 명령을 낼지의 한 원본입니다
    /// (설계 §4, 2026-11-27 연속 구매 인계). 열 때와 요청이 끝났을 때만 부릅니다(성능 규칙 R1). 모델 객체는 재사용합니다(R5).
    /// </remarks>
    internal sealed class ShopPopupModelBuilder : IShopPopupModelBuilder
    {
        private readonly ICurrentProgressBufferReadSink _current;
        private readonly ICurrencyBufferReadSink _currency;
        private readonly ICharacterBufferReadSink _characters;
        private readonly Dictionary<ShopProductKind, IShopOfferContentBuilder> _contents = new();
        private readonly IStageOfferTextTableQuery _texts;
        private readonly StageOfferPopupModel _model = new();
        // 카드 번호 순서의 제출 명령입니다. 낼 수 없는 칸은 기본값(Kind = None)입니다.
        private readonly List<ShopViewCommandData> _commands = new();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private int _displayedGold;
#endif

        internal ShopPopupModelBuilder(ICurrentProgressBufferReadSink current, ICurrencyBufferReadSink currency,
            ICharacterBufferReadSink characters,
            IStageOfferTextTableQuery texts, IReadOnlyList<IShopOfferContentBuilder> contentBuilders)
        {
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _currency = currency ?? throw new ArgumentNullException(nameof(currency));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            if (contentBuilders == null)
            {
                throw new ArgumentNullException(nameof(contentBuilders));
            }
            for (int i = 0; i < contentBuilders.Count; i++)
            {
                IShopOfferContentBuilder content = contentBuilders[i];
                if (content == null)
                {
                    throw new ArgumentException("상품 표시 구현이 필요합니다.", nameof(contentBuilders));
                }
                if (content.Kind == ShopProductKind.None || !Enum.IsDefined(typeof(ShopProductKind), content.Kind))
                {
                    throw new InvalidOperationException($"지원하지 않는 상품 표시 종류입니다: {content.Kind}");
                }
                if (!_contents.TryAdd(content.Kind, content))
                {
                    throw new InvalidOperationException($"상품 표시 종류가 중복됐습니다: {content.Kind}");
                }
            }
        }

        /// <summary>마지막으로 그린 방문입니다.</summary>
        public ShopVisitContext Context { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool NeedsRefresh => _currency.Amount != _displayedGold;
#else
        public bool NeedsRefresh => false;
#endif

        /// <summary>마지막으로 그린 카드 번호가 낼 명령입니다. 명령이 없는 칸이면 false입니다.</summary>
        public bool TryGetCommand(int index, out ShopViewCommandData command)
        {
            command = index >= 0 && index < _commands.Count ? _commands[index] : default;
            return command.Kind != ShopViewCommandKind.None;
        }

        public bool TrySelectCard(int index) => false;
        public bool TryBack() => false;

        /// <summary>현재 Buffer 기준으로 모델을 다시 채웁니다. 부르는 쪽이 방문 문맥을 확인한 뒤에만 부릅니다.</summary>
        public StageOfferPopupModel Build()
        {
            CurrentShopData shop = _current.Shop;
            if (shop == null || !_current.HasSelection)
                throw new InvalidOperationException("[ShopPopup] 현재 상점 방문이 없어 화면을 그릴 수 없습니다.");

            int stageKey = _current.CurrentStage.StageKey;
            StageOfferTextData text = _texts.GetForStage(stageKey);
            Context = new ShopVisitContext(_current.CurrentMapKey, new StageNodeId(_current.CurrentStage.NodeId),
                new StageKey(stageKey), shop.EntryId);
            _commands.Clear();
            int gold = _currency.Amount;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _displayedGold = gold;
#endif
            _model.Reset(text.EventName, string.Empty, text.FormatGold(gold), true, true, text.ExitButtonText);
            IReadOnlyList<ShopPurchaseSnapshot> offers = shop.Offers;
            for (int i = 0; i < offers.Count; i++)
            {
                ShopPurchaseSnapshot offer = offers[i];
                if (!_contents.TryGetValue(offer.Kind, out IShopOfferContentBuilder content))
                {
                    throw new InvalidOperationException($"상품 표시 구현이 연결되지 않았습니다: {offer.Kind}");
                }
                StageOfferCardContent card = content.Build(offer, shop, text);
                _model.Add(card);
                _commands.Add(card.IsButtonEnabled ? ShopViewCommandData.Purchase(Context, offer.OfferId) : default);
            }

            return _model;
        }

    }
}
