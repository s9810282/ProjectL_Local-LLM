using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>상점의 표시·화면 선택을 구매 영수증 수명과 분리합니다.</summary>
    internal interface IShopPopupModelBuilder
    {
        ShopVisitContext Context { get; }
        bool NeedsRefresh { get; }
        StageOfferPopupModel Build();
        bool TrySelectCard(int index);
        bool TryBack();
        bool TryGetCommand(int index, out ShopViewCommandData command);
    }
}
