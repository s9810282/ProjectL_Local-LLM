#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Shop;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.Development;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class DevelopmentFacilityGoldTests
    {
        [Test]
        public void GrantGold_FundsAnOrdinaryShopWithoutReplacingItsVisit()
        {
            using var game = new TrainingGroundTestRuntime(gold: 0, deckEditAvailability: new OpenFacility());
            game.Database.SetStage(new StageRootData(1202, 1, StageMapRole.Regular,
                new ShopStageDetail(Array.Empty<EntityKey>(), Array.Empty<int>())));
            game.Enter();
            var tools = ((IDevelopmentStateProvider)game.Core).DevelopmentState;
            var visit = game.Buffers.CurrentProgressReadSink.Shop;

            var grant = tools.GrantCurrentGold(1000);

            Assert.That(grant.Applied, Is.True, grant.Reason.ToString());
            Assert.That(game.Buffers.CurrencyReadSink.Amount, Is.EqualTo(1000));
            Assert.That(game.Buffers.CurrentProgressReadSink.Shop, Is.SameAs(visit));
            Assert.That(game.Buffers.CurrencyReadSink.RunSpent, Is.Zero);
        }

        [Test]
        public void GrantGold_UpdatesAffordabilityAndKeepsTheSameTrainingVisit()
        {
            var window = new OpenFacility();
            using var game = new TrainingGroundTestRuntime(gold: 0, deckEditAvailability: window);
            game.Enter();
            var tools = ((IDevelopmentStateProvider)game.Core).DevelopmentState;
            var context = tools.ReadContext();
            var visit = game.Context;
            var before = game.Buffers.CurrentProgressReadSink.Shop;
            long rosterRevision = game.Buffers.CharacterReadSink.RosterRevision;
            int readsBefore = window.ReadCount;
            Assert.That(ChoiceIsAffordable(game), Is.False);

            var grant = tools.GrantCurrentGold(1000);

            Assert.That(grant.Applied, Is.True, grant.Reason.ToString());
            Assert.That(window.ReadCount - readsBefore, Is.EqualTo(2));
            Assert.That(game.Buffers.CurrencyReadSink.Amount, Is.EqualTo(1000));
            Assert.That(game.Buffers.CurrencyReadSink.RunSpent, Is.Zero);
            Assert.That(game.Context, Is.EqualTo(visit));
            Assert.That(game.Buffers.CharacterReadSink.RosterRevision, Is.EqualTo(rosterRevision));
            Assert.That(game.Buffers.CurrentProgressReadSink.Shop.TrainingDefinition, Is.SameAs(before.TrainingDefinition));
            Assert.That(ChoiceIsAffordable(game), Is.True);
            Assert.That(tools.GoToNextChapter(context).Reason, Is.EqualTo(DevelopmentFailureReason.Busy));

            var purchase = game.Core.Shop.PurchaseTraining(visit, game.TargetId, TraitKey.Vanguard, 1);
            Assert.That(purchase.Succeeded, Is.True, purchase.FailureReason.ToString());
            Assert.That(purchase.Training.Price, Is.EqualTo(10));
            Assert.That(game.Buffers.CurrencyReadSink.Amount, Is.EqualTo(990));
            Assert.That(game.Buffers.CurrencyReadSink.RunSpent, Is.EqualTo(10));
            Assert.That(tools.GrantCurrentGold(10).Applied, Is.True);
            Assert.That(game.Context, Is.EqualTo(visit));
            var refreshed = game.Buffers.CurrentProgressReadSink.Shop;
            Assert.That(refreshed.TrainingReceipt, Is.SameAs(purchase.Training));
            // (유닛, 특성) 칸마다 한 방문에 한 번이다(2026-11-27). 훈련한 칸은 빠지고, 남은 칸이 새 잔액으로 다시 판정된다.
            Assert.That(refreshed.IsTrained(game.TargetId, TraitKey.Vanguard), Is.True);
            Assert.That(refreshed.TrainingChoices.Any(c => c.OwnedId == game.TargetId && c.TraitKey == TraitKey.Vanguard), Is.False);
            var next = refreshed.TrainingChoices.Single(c => c.OwnedId == game.MainId && c.TraitKey == TraitKey.Vanguard);
            Assert.That((next.CurrentRank, next.Price, next.CanPurchase), Is.EqualTo((2, 20, true)));
        }

        [TestCase(0, true, DevelopmentFailureReason.Busy)]
        [TestCase(int.MaxValue, false, DevelopmentFailureReason.Overflow)]
        public void GrantGold_LeavesTrainingVisitUnchangedOnRefusal(int balance, bool queuePurchase,
            DevelopmentFailureReason expectedReason)
        {
            using var game = new TrainingGroundTestRuntime(gold: balance, deckEditAvailability: new OpenFacility());
            game.Enter();
            var tools = ((IDevelopmentStateProvider)game.Core).DevelopmentState;
            var context = tools.ReadContext();
            var before = game.Buffers.CurrentProgressReadSink.Shop;
            if (queuePurchase)
                game.Buffers.ShopViewWriteSink.Submit(ShopViewCommandData.PurchaseTraining(game.Context, game.TargetId,
                    TraitKey.Vanguard, 1));

            Assert.That(tools.GrantGold(context, 1000).Reason, Is.EqualTo(expectedReason));
            Assert.That(game.Buffers.CurrentProgressReadSink.Shop, Is.SameAs(before));
            Assert.That(game.Buffers.CurrencyReadSink.Amount, Is.EqualTo(balance));
        }

        [Test]
        public void GrantGold_RefusesAVisitChangedDuringAdmission()
        {
            var window = new OpenFacility();
            using var game = new TrainingGroundTestRuntime(gold: 0, deckEditAvailability: window);
            game.Enter();
            var tools = ((IDevelopmentStateProvider)game.Core).DevelopmentState;
            var context = tools.ReadContext();
            window.BeforeRead = () =>
            {
                Assert.That(game.Core.Shop.CompleteShop(game.Context).Accepted, Is.True);
                game.Enter(3);
            };

            Assert.That(tools.GrantGold(context, 1000).Reason, Is.EqualTo(DevelopmentFailureReason.StaleContext));
            Assert.That(game.Buffers.CurrencyReadSink.Amount, Is.Zero);
            Assert.That(ChoiceIsAffordable(game), Is.False);
        }

        private static bool ChoiceIsAffordable(TrainingGroundTestRuntime game) => game.Buffers.CurrentProgressReadSink
            .Shop.TrainingChoices.Single(choice => choice.OwnedId == game.TargetId && choice.TraitKey == TraitKey.Vanguard)
            .CanPurchase;

        private sealed class OpenFacility : IDeckEditAvailabilityRead
        {
            internal Action BeforeRead { get; set; }
            internal int ReadCount { get; private set; }

            public DeckEditAvailability ReadDeckEditAvailability()
            {
                ReadCount++;
                var beforeRead = BeforeRead;
                BeforeRead = null;
                beforeRead?.Invoke();
                return new DeckEditAvailability(DeckUnavailableReason.InteractionOpen);
            }
        }
    }
}
#endif
