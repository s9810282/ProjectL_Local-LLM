using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>유닛 상품 카드와 구매 전 상세 표시값을 만듭니다.</summary>
    internal sealed class UnitShopOfferContentBuilder : IShopOfferContentBuilder
    {
        private readonly ICharacterBufferReadSink _characters;
        private readonly IUnitVisualTableQuery _visuals;
        private readonly ITraitVisualTableQuery _traits;
        private readonly IPlayerSkillVisualTableQuery _skills;
        private readonly IShopUnitStatsReadSink _stats;

        internal UnitShopOfferContentBuilder(ICharacterBufferReadSink characters,
            IUnitVisualTableQuery visuals, ITraitVisualTableQuery traits, IPlayerSkillVisualTableQuery skills,
            IShopUnitStatsReadSink stats)
        {
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
            _traits = traits ?? throw new ArgumentNullException(nameof(traits));
            _skills = skills ?? throw new ArgumentNullException(nameof(skills));
            _stats = stats ?? throw new ArgumentNullException(nameof(stats));
        }

        public ShopProductKind Kind => ShopProductKind.Unit;

        /// <remarks>
        /// 고용할 수 없는 카드는 Core가 게시한 <see cref="CurrentShopData.IsRecruitmentUnavailable"/>(이미 고용·보유 한도)만 따릅니다.
        /// 고용한 카드(<see cref="CurrentShopData.IsPurchased"/>)만 완료로 표시하고, 같은 갈래 한도로 막힌 카드는 잠그기만 합니다.
        /// 남은 카드와 상세 미리보기는 그대로 둡니다(2026-11-27 연속 구매 인계).
        /// </remarks>
        public StageOfferCardContent Build(ShopPurchaseSnapshot offer, CurrentShopData shop, StageOfferTextData text)
        {
            var visual = _visuals.GetUnitVisual(offer.CharacterKey);
            bool hired = shop.IsPurchased(offer.OfferId);
            bool available = !shop.IsRecruitmentUnavailable(offer.OfferId);
            // 용병 글 표의 unavailableButtonText는 비어 있어 읽으면 예외입니다. 막힌 카드는 선택 글 그대로 잠급니다.
            return new StageOfferCardContent(visual.InfoIcon,
                visual.DisplayName, text.FormatPrice(offer.Cost),
                string.Empty,
                hired ? text.CompletedButtonText : text.SelectButtonText, available, hired,
                unitLevelText: text.FormatLine(StageOfferLineKind.UnitLevel, offer.InitialLevel),
                unitOwnedText: text.FormatLine(StageOfferLineKind.UnitOwnedCount, CountOwned(offer.CharacterKey)),
                unitPreview: BuildPreview(offer, visual));
        }

        private UnitInfoPreview BuildPreview(ShopPurchaseSnapshot offer, UnitVisualData visual)
        {
            var (stats, skill) = _stats.GetPreview(offer.CharacterKey, offer.InitialLevel);
            var abilities = UnitCardTraitContent.Create(_traits, stats);
            if (skill != PlayerSkillKey.None)
                abilities = UnitCardTraitContent.WithPlayerSkill(abilities,
                    _skills.Get(skill, PlayerSkillUpgradeKey.None), PlayerSkillUpgradeKey.None);
            return new UnitInfoPreview(UnitInfoContent.FromStats(stats, visual, abilities), stats);
        }

        private int CountOwned(EntityKey key)
        {
            IReadOnlyList<OwnedCharacterRecord> owned = _characters.Owned;
            int count = 0;
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i].CharacterKey == key)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
