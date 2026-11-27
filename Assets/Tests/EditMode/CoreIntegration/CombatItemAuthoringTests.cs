using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Framework.Composition;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Category.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Shop;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase.InGameTable;
using ProjectL.Systems.Factory.Runtime.Buffer;
using ProjectL.Systems.Factory.Runtime.InGame.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.ShopSystem;
using ProjectL.Systems.ServiceKeys.Runtime;
using ProjectL.Systems.ServiceKeys.Runtime.InGame;
using UnityEditor;
using UnityEngine.UIElements;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class CombatItemAuthoringTests
    {
        [Test]
        public void OriginalItemDescriptionsUseConfiguredCombatValues()
        {
            using var fixture = new CoreAuthoringFixture();
            var whiskey = new WhiskeyItemAuthoring();
            CoreAuthoringFixture.Set(whiskey, "triggerHealthPercent", 43);
            CoreAuthoringFixture.Set(whiskey, "healPercent", 12);
            var whiskeyRow = (ConsumableItemData)CreateItem(fixture, 1, 100, "위스키", whiskey).GetData();
            var whiskeySpec = (WhiskeyItemSpec)whiskeyRow.Effect;
            Assert.That(whiskeyRow.Description, Does.Contain($"{whiskeySpec.TriggerHealthPercent}%")
                .And.Contain($"{whiskeySpec.HealPercent}%"));

            var roket = new RoketItemAuthoring();
            CoreAuthoringFixture.Set(roket, "triggerDamagePercent", 22);
            CoreAuthoringFixture.Set(roket, "reductionPercent", 63);
            var roketRow = (ConsumableItemData)CreateItem(fixture, 2, 150, "로켓", roket).GetData();
            var roketSpec = (RoketItemSpec)roketRow.Effect;
            Assert.That(roketRow.Description, Does.Contain($"{roketSpec.TriggerDamagePercent}%")
                .And.Contain($"{roketSpec.ReductionPercent}%"));

            var lantern = new LanternItemAuthoring();
            CoreAuthoringFixture.Set(lantern, "defensePenalty", 9);
            var lanternRow = (ConsumableItemData)CreateItem(fixture, 4, 200, "랜턴", lantern).GetData();
            Assert.That(lanternRow.Description, Does.Contain(((LanternItemSpec)lanternRow.Effect).DefensePenalty.ToString()));
        }

        [TestCase(25)]
        [TestCase(47)]
        public void ShopPublishesConfiguredSoupPercentageAndOffersRope(int healPercent)
        {
            using var fixture = new CoreAuthoringFixture();
            var soup = CreateSoup(fixture, healPercent);
            var ropeEffect = new RopeItemAuthoring();
            CoreAuthoringFixture.Set(ropeEffect, "bindTurns", 2);
            var rope = CreateItem(fixture, 3, 200, "밧줄", ropeEffect);
            var table = fixture.Create<ConsumableItemDataTableSO>();
            using var serialized = new SerializedObject(table);
            var rows = serialized.FindProperty("databaseItems");
            rows.arraySize = 2;
            rows.GetArrayElementAtIndex(0).objectReferenceValue = soup;
            rows.GetArrayElementAtIndex(1).objectReferenceValue = rope;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var database = new CoreIntegrationTestData(new CategoryConfigData(3, 4, 3, 2, 0))
            {
                ConsumableItems = new ConsumableItemTable(table)
            };
            var soupRow = database.ConsumableItems.Get(8);
            Assert.That(((SoupItemSpec)soupRow.Effect).HealPercent, Is.EqualTo(healPercent));
            var offers = ReadPublishedShopOffers(database, 3, 8);
            Assert.That(offers.Single(o => o.ItemKey == 3).ItemDescription, Does.Contain("2턴"));
            var offer = offers.Single(o => o.ItemKey == 8);
            Assert.That(offer.ItemDescription, Does.Contain($"{healPercent}%"));
            Assert.That(offer.ItemDescription, Is.EqualTo(soupRow.Description));
            Assert.That((offer.ItemName, offer.Cost), Is.EqualTo(("스프", 100)));
        }

        internal static ConsumableItemDataSO CreateSoup(CoreAuthoringFixture fixture, int healPercent)
        {
            var authoring = new SoupItemAuthoring();
            CoreAuthoringFixture.Set(authoring, "healPercent", healPercent);
            return CreateItem(fixture, 8, 100, "스프", authoring);
        }

        [Test]
        public void ShopAcceptsIncomingDamageItemsWithDescriptionsFromAuthoredBalance()
        {
            using var fixture = new CoreAuthoringFixture();
            var horseshoeEffect = new LuckyHorseshoeItemAuthoring();
            CoreAuthoringFixture.Set(horseshoeEffect, "reductionPercent", 63);
            var coinEffect = new LuckyCoinItemAuthoring();
            CoreAuthoringFixture.Set(coinEffect, "survivalHealth", 7);
            var tableAsset = fixture.Create<ConsumableItemDataTableSO>();
            using var serialized = new SerializedObject(tableAsset);
            var rows = serialized.FindProperty("databaseItems");
            rows.arraySize = 2;
            rows.GetArrayElementAtIndex(0).objectReferenceValue = CreateItem(fixture, 6, 321, "행운의 편자", horseshoeEffect);
            rows.GetArrayElementAtIndex(1).objectReferenceValue = CreateItem(fixture, 9, 123, "행운의 동전", coinEffect);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var table = new ConsumableItemTable(tableAsset);
            Assert.That(((LuckyHorseshoeItemSpec)table.Get(6).Effect).ReductionPercent, Is.EqualTo(63));
            Assert.That(((LuckyCoinItemSpec)table.Get(9).Effect).SurvivalHealth, Is.EqualTo(7));

            var database = new CoreIntegrationTestData(new CategoryConfigData(3, 4, 3, 2, 0));
            var detail = new ShopStageDetail(Array.Empty<EntityKey>(), new[] { 6, 9 });
            var candidates = ShopDefinitionAdapter.Build(detail, database.UnitTableQuery, table);
            var horseshoe = candidates.Single(candidate => candidate.ItemKey == 6);
            Assert.That((horseshoe.ItemName, horseshoe.Cost), Is.EqualTo(("행운의 편자", 321)));
            Assert.That(horseshoe.ItemDescription, Does.Contain("63%"));
            var coin = candidates.Single(candidate => candidate.ItemKey == 9);
            Assert.That((coin.ItemName, coin.Cost), Is.EqualTo(("행운의 동전", 123)));
            Assert.That(coin.ItemDescription, Does.Contain("7 HP"));
        }

        [TestCase(0)]
        [TestCase(101)]
        public void HorseshoeRejectsInvalidReductionPercent(int value)
        {
            var effect = new LuckyHorseshoeItemAuthoring();
            CoreAuthoringFixture.Set(effect, "reductionPercent", value);
            Assert.Throws<ArgumentOutOfRangeException>(() => effect.Export());
        }

        [TestCase(-1)]
        [TestCase(0)]
        public void CoinRejectsNonPositiveSurvivalHealth(int value)
        {
            var effect = new LuckyCoinItemAuthoring();
            CoreAuthoringFixture.Set(effect, "survivalHealth", value);
            Assert.Throws<ArgumentOutOfRangeException>(() => effect.Export());
        }

        [Test]
        public void ShopAcceptsTurnEndItemsAndDescribesTheirAuthoredEffects()
        {
            using var fixture = new CoreAuthoringFixture();
            var bucketEffect = new WaterBucketItemAuthoring();
            CoreAuthoringFixture.Set(bucketEffect, "opposingTurnEnds", 3);
            CoreAuthoringFixture.Set(bucketEffect, "shieldPercent", 43);
            var chestEffect = new TreasureChestItemAuthoring();
            CoreAuthoringFixture.Set(chestEffect, "healPercent", 82);
            CoreAuthoringFixture.Set(chestEffect, "defenseBonus", 14);
            CoreAuthoringFixture.Set(chestEffect, "barrierCharges", 2);
            CoreAuthoringFixture.Set(chestEffect, "selfDamagePercent", 61);
            CoreAuthoringFixture.Set(chestEffect, "defenseOverride", 4);
            CoreAuthoringFixture.Set(chestEffect, "healWeight", 0);
            CoreAuthoringFixture.Set(chestEffect, "defenseBonusWeight", 5);
            CoreAuthoringFixture.Set(chestEffect, "barrierWeight", 3);
            CoreAuthoringFixture.Set(chestEffect, "selfDamageWeight", 6);
            CoreAuthoringFixture.Set(chestEffect, "defenseOverrideWeight", 7);
            var tableAsset = fixture.Create<ConsumableItemDataTableSO>();
            using var serialized = new SerializedObject(tableAsset);
            var rows = serialized.FindProperty("databaseItems");
            rows.arraySize = 2;
            rows.GetArrayElementAtIndex(0).objectReferenceValue = CreateItem(fixture, 7, 230, "물양동이", bucketEffect);
            rows.GetArrayElementAtIndex(1).objectReferenceValue = CreateItem(fixture, 10, 310, "정체불명의 보물 상자", chestEffect);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var table = new ConsumableItemTable(tableAsset);
            var bucket = (WaterBucketItemSpec)table.Get(7).Effect;
            Assert.That((bucket.OpposingTurnEnds, bucket.ShieldPercent), Is.EqualTo((3, 43)));
            var chest = (TreasureChestItemSpec)table.Get(10).Effect;
            Assert.That((chest.HealPercent, chest.DefenseBonus, chest.BarrierCharges, chest.SelfDamagePercent, chest.DefenseOverride),
                Is.EqualTo((82, 14, 2, 61, 4)));
            Assert.That(chest.Weights, Is.EqualTo(new[] { 0, 5, 3, 6, 7 }));

            var database = new CoreIntegrationTestData(new CategoryConfigData(3, 4, 3, 2, 0));
            var detail = new ShopStageDetail(Array.Empty<EntityKey>(), new[] { 7, 10 });
            var candidates = ShopDefinitionAdapter.Build(detail, database.UnitTableQuery, table);
            var bucketOffer = candidates.Single(candidate => candidate.ItemKey == 7);
            Assert.That((bucketOffer.ItemName, bucketOffer.Cost), Is.EqualTo(("물양동이", 230)));
            Assert.That(bucketOffer.ItemDescription, Does.Contain("3번").And.Contain("43%"));
            var chestOffer = candidates.Single(candidate => candidate.ItemKey == 10);
            Assert.That((chestOffer.ItemName, chestOffer.Cost), Is.EqualTo(("정체불명의 보물 상자", 310)));
            Assert.That(chestOffer.ItemDescription, Does.Not.Contain("82%"));
            Assert.That(chestOffer.ItemDescription, Does.Contain("물리 방어력 14 증가").And.Contain("방벽 2회")
                .And.Contain("61%").And.Contain("물리 방어력 4 고정"));
        }

        [Test]
        public void ChestAuthoringRejectsAnAllZeroWeightConfiguration()
        {
            var effect = new TreasureChestItemAuthoring();
            CoreAuthoringFixture.Set(effect, "healWeight", 0);
            CoreAuthoringFixture.Set(effect, "defenseBonusWeight", 0);
            CoreAuthoringFixture.Set(effect, "barrierWeight", 0);
            CoreAuthoringFixture.Set(effect, "selfDamageWeight", 0);
            CoreAuthoringFixture.Set(effect, "defenseOverrideWeight", 0);

            Assert.Throws<ArgumentException>(() => effect.Export());
        }

        [Test]
        public void MoneyBagInspectorSelectsItsTypedPayload()
        {
            using var fixture = new CoreAuthoringFixture();
            var item = CreateItem(fixture, 5, 250, "돈주머니", new MoneyBagItemAuthoring());
            var editor = UnityEditor.Editor.CreateEditor(item);
            try
            {
                var selector = editor.CreateInspectorGUI().Q<DropdownField>();
                Assert.That(selector.choices, Does.Contain("Money Bag"));
                Assert.That(selector.value, Is.EqualTo("Money Bag"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(editor);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void ShopPublishesMoneyBagDescriptionFromItsCombatMultiplier(int multiplier)
        {
            using var fixture = new CoreAuthoringFixture();
            var effect = new MoneyBagItemAuthoring();
            CoreAuthoringFixture.Set(effect, "multiplier", multiplier);
            var tableAsset = fixture.Create<ConsumableItemDataTableSO>();
            using var serialized = new SerializedObject(tableAsset);
            var rows = serialized.FindProperty("databaseItems");
            rows.arraySize = 1;
            rows.GetArrayElementAtIndex(0).objectReferenceValue = CreateItem(fixture, 5, 250, "돈주머니", effect);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var database = new CoreIntegrationTestData(new CategoryConfigData(3, 4, 3, 2, 0))
            {
                ConsumableItems = new ConsumableItemTable(tableAsset)
            };
            var row = database.ConsumableItems.Get(5);
            Assert.That(((MoneyBagItemSpec)row.Effect).Multiplier, Is.EqualTo(multiplier));
            var offer = ReadPublishedShopOffers(database, 5).Single(o => o.ItemKey == 5);
            Assert.That(offer.ItemDescription, Does.Contain($"{multiplier}배"));
            Assert.That(offer.ItemDescription, Is.EqualTo(row.Description));
            Assert.That((offer.ItemName, offer.Cost), Is.EqualTo(("돈주머니", 250)));
        }

        private static IReadOnlyList<ShopPurchaseSnapshot> ReadPublishedShopOffers(CoreIntegrationTestData database,
            params int[] itemKeys)
        {
            database.SetStage(new StageRootData(1202, 1, StageMapRole.Regular,
                new ShopStageDetail(Array.Empty<EntityKey>(), itemKeys)));
            var builder = new SystemBuilderHelper();
            BufferSystemFactory.Create().ExportServices(builder);
            InGameCoreSystemFactory.Create().ExportServices(builder);
            var runtime = new FrameworkRuntime(builder.BuildSystemReader());
            try
            {
                runtime.InitData(database);
                runtime.PostBindService();
                var core = runtime.GetService(InGameSystemGroupServiceKey.Core);
                var buffers = runtime.GetService(BufferSystemKey.Buffer);
                Assert.That(core.Characters.InitializeRoster(1).Succeeded, Is.True);
                CoreIntegrationTestData.InstallDeck(buffers);
                buffers.StageProgressWriteSink.RegisterStages(1, new[]
                {
                    new StageProgressData(1, 0, 0, 0, new[] { 2 }),
                    new StageProgressData(2, 1202, 1, 0, Array.Empty<int>(), stageType: StageType.Shop)
                });
                Assert.That(core.ChapterProgression.EnterChapter(1).Accepted, Is.True);
                Assert.That(core.Shop.EnterShop(1, new StageNodeId(2), 17).Accepted, Is.True);
                return buffers.CurrentProgressReadSink.Shop.Offers;
            }
            finally
            {
                runtime.Shutdown();
            }
        }

        private static ConsumableItemDataSO CreateItem(CoreAuthoringFixture fixture, int key, int cost,
            string name, ItemEffectAuthoring effect)
        {
            var asset = fixture.Create<ConsumableItemDataSO>();
            CoreAuthoringFixture.Set(asset, "key", key);
            CoreAuthoringFixture.Set(asset, "costGold", cost);
            CoreAuthoringFixture.Set(asset, "displayName", name);
            CoreAuthoringFixture.Set(asset, "effect", effect);
            return asset;
        }
    }
}
