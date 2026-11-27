using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>한 상품 종류의 공개 사실을 카드 내용으로 바꾸는 내부 표시 계약입니다.</summary>
    /// <remarks>
    /// 카드의 버튼 허용(<see cref="StageOfferCardContent.IsButtonEnabled"/>)이 그 칸의 구매 명령을 낼지의 한 원본입니다.
    /// 종류마다 Core가 게시한 방문 사실(<c>shop</c>의 구매 이력·고용 가능 상태)만 읽고 규칙을 다시 계산하지 않습니다.
    /// </remarks>
    internal interface IShopOfferContentBuilder
    {
        ShopProductKind Kind { get; }
        StageOfferCardContent Build(ShopPurchaseSnapshot offer, CurrentShopData shop, StageOfferTextData text);
    }
}
