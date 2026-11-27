using System;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>아이템 상품의 게시된 효과는 카드 본문에, 외형 설명은 아이콘 호버에 전달합니다.</summary>
    internal sealed class ItemShopOfferContentBuilder : IShopOfferContentBuilder
    {
        private readonly IConsumableItemVisualTableQuery _visuals;

        internal ItemShopOfferContentBuilder(IConsumableItemVisualTableQuery visuals)
        {
            _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
        }

        public ShopProductKind Kind => ShopProductKind.ConsumableItem;

        /// <remarks>
        /// 한 방문에서 상품 칸마다 한 번만 삽니다(2026-11-27 사용자 지시). 산 칸은 Core가 게시한 구매 이력
        /// <see cref="CurrentShopData.IsPurchased"/>로 "구매 완료"·잠김, 남은 칸은 계속 살 수 있습니다.
        /// 골드 부족·보유 한도는 Core가 거절 사유로 답하고 팝업이 안내합니다.
        /// </remarks>
        public StageOfferCardContent Build(ShopPurchaseSnapshot offer, CurrentShopData shop, StageOfferTextData text)
        {
            var visual = _visuals.Get(offer.ItemKey);
            bool purchased = shop.IsPurchased(offer.OfferId);
            return new StageOfferCardContent(visual.Icon, offer.ItemName,
                text.FormatPrice(offer.Cost), text.FormatLine(StageOfferLineKind.ItemDetails, offer.ItemDescription),
                purchased ? text.CompletedButtonText : text.SelectButtonText, !purchased, purchased,
                iconTooltipText: visual.Description);
        }
    }
}
