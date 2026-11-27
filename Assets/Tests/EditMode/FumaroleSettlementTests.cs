using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class FumaroleSettlementTests
    {
        private static readonly FumaroleRoll[] Rolls = { new(10, 15), new(20, 30), new(30, 45) };
        private static readonly EntityId Holder = new(2);
        private static readonly EffectOriginKey Other = new(EffectOwnerKind.Item, 2, 99, "other");
        private static readonly IMovementTileRule[] Rules = Array.Empty<IMovementTileRule>();

        internal static CombatFumaroleEvent SampleActivation()
        {
            var input = CombatCommandTestData.Input();
            var vent = Vent(93, input.Characters.Single(c => c.EntityId == Holder).Anchor.Value, Rolls);
            return End(OnTiles(input, 0, vent)).Events.OfType<CombatFumaroleEvent>().Single();
        }

        [Test]
        public void ForcedLandingWithSoulUsesTheNewMaximumForSettlementAndPublication()
        {
            var start = new CellCoord(1, 1);
            var center = new CellCoord(2, 2);
            var baseline = TornadoGimmickResolutionTests.Input(count: 1, center: center, warned: true, victim: start);
            var before = baseline.Characters.Single(c => c.EntityId == baseline.ActorId);
            var path = CombatTurnCalculator.EndPlayerTurn(baseline, TornadoEnvironmentTests.Rules);
            var landing = CombatCommandComposition.Project(path).Characters.Single(c => c.EntityId == before.EntityId).Anchor.Value;
            Assert.That(landing, Is.Not.EqualTo(start));
            var vent = Vent(94, landing, Rolls);
            var input = TornadoGimmickResolutionTests.Input(count: 1, center: center, warned: true, victim: start,
                sources: new MovementTileFact[] { vent });
            var soul = new SoulFieldFacts(1, Other, landing, 2, 1);
            input = input.WithWorld(input.State, input.Characters, input.Main, input.SoulCounts,
                new SoulFieldSnapshot(2, new[] { soul }), input.EnvironmentBindings);

            var result = CombatCommandCalculator.Calculate(
                CombatCommandTestData.FreshCommand(input, CombatCommandKind.EndPlayerTurn), TornadoEnvironmentTests.Rules);
            var collected = result.Events.OfType<CombatSoulEvent>().Single(e => e.Kind == CombatEventKind.SoulsCollected);
            var grown = collected.Characters.Characters.Single(c => c.Final.EntityId == before.EntityId).Final.Health;
            Assert.That(grown.MaxHealth, Is.GreaterThan(before.Health.MaxHealth));
            Assert.That(result.Events.OfType<CombatFumaroleEvent>().Single().BeforeLoss, Is.EqualTo(grown));
            FumarolePublication.Validate(result, CombatCommandComposition.Project(result).Characters);
        }

        [TestCase(30, false, 10, 30)]
        [TestCase(20, false, 0, 0)]
        [TestCase(20, true, 100, 30)]
        public void MiddleRollAfterAnotherVentPreservesBalancesAndRecordsActualLoss(int hp, bool reconstruct, int finalHp, int grant)
        {
            var input = World(100, hp, reconstruct);
            var holder = input.Characters.Single(c => c.EntityId == Holder);
            var first = Vent(51, holder.Anchor.Value, Enumerable.Repeat(new FumaroleRoll(0, 12), 3).ToArray());
            input = OnTiles(input, 1, first);
            var earned = FumaroleSettlement.Resolve(input, Holder, first, Rules);
            Assert.That(Final(earned).Items.EquippedItemKey, Is.EqualTo(7));
            Assert.That(VentBudget(Final(earned)), Is.EqualTo(12));
            var second = Vent(52, holder.Anchor.Value, Rolls);
            input = OnTiles(CombatCommandComposition.Project(earned), 0, second);

            var result = End(input);
            var activation = result.Events.OfType<CombatFumaroleEvent>().Single();
            var final = Final(result);
            Assert.That(activation.RecipientId, Is.EqualTo(Holder));
            Assert.That(activation.Terrain.Id, Is.EqualTo(52));
            Assert.That(activation.RollIndex, Is.EqualTo(1));
            Assert.That((activation.Roll.HpCostPercent, activation.Roll.ShieldGainPercent), Is.EqualTo((20, 30)));
            Assert.That((activation.BeforeLoss.CurrentHealth, activation.BeforeLoss.MaxHealth), Is.EqualTo((hp, 100)));
            Assert.That((activation.ActualHealthLoss, activation.ShieldGranted), Is.EqualTo((20, grant)));
            Assert.That(activation.FinalHealth.CurrentHealth, Is.EqualTo(finalHp));
            Assert.That(final.Health.CurrentHealth, Is.EqualTo(finalHp));
            Assert.That(final.Items.EquippedItemKey, Is.Null);
            Assert.That(result.Events.OfType<CombatItemEvent>().Single().Reason, Is.EqualTo(ItemEventReason.DamageTaken));
            Assert.That(result.Events.Count(e => e.Kind == CombatEventKind.Died), Is.EqualTo(finalHp == 0 ? 1 : 0));
            Assert.That(result.Events.Count(e => e.Kind == CombatEventKind.Reconstructed), Is.EqualTo(reconstruct ? 1 : 0));
            if (!final.Health.IsDead)
            {
                Assert.That(VentBudget(final), Is.EqualTo(42));
                Assert.That(final.StatusEffects.Entries.OfType<ShieldStatus>().Single(s => s.Origin == Other).RemainingBudget, Is.EqualTo(17));
            }
            var steps = result.HealthExecutions.SelectMany(e => e.Steps).Where(s => s.RecipientId == Holder).ToArray();
            Assert.That(steps.Single(s => s.ActualLoss > 0).Source.ContextEvent, Is.SameAs(activation));
            Assert.That(steps.Sum(s => s.ActualLoss), Is.EqualTo(20));
            Assert.That(steps.Sum(s => s.ActualRecovery), Is.EqualTo(reconstruct ? 100 : 0));
            CombatHealthEvidenceValidator.Validate(result);
        }

        [TestCase(8, 0, 1)]
        [TestCase(2000000000, 200000000, 300000000)]
        public void WeakRollFloorsEachAmountFromTheSameMaximum(int max, int cost, int gain)
        {
            var input = World(max, max, false);
            var vent = Vent(53, input.Characters.Single(c => c.EntityId == Holder).Anchor.Value, Rolls);
            var result = End(OnTiles(input, 1, vent));
            var activation = result.Events.OfType<CombatFumaroleEvent>().Single();
            Assert.That(activation.RollIndex, Is.Zero);
            Assert.That((activation.ActualHealthLoss, activation.ShieldGranted), Is.EqualTo((cost, gain)));
            Assert.That(Final(result).Health.CurrentHealth, Is.EqualTo(max - cost));
            Assert.That(VentBudget(Final(result)), Is.EqualTo(gain));
            Assert.That(Final(result).Items.EquippedItemKey.HasValue, Is.EqualTo(cost == 0));
            Assert.That(result.HealthExecutions.SelectMany(e => e.Steps).Count(s => s.Source.ContextEvent == activation),
                Is.EqualTo(cost == 0 ? 0 : 1));
            CombatHealthEvidenceValidator.Validate(result);
        }

        [Test]
        public void UnrepresentableGrantUsesCheckedShieldBudget()
        {
            var input = World(2000000000, 100, false);
            var vent = Vent(54, input.Characters.Single(c => c.EntityId == Holder).Anchor.Value,
                Enumerable.Repeat(new FumaroleRoll(0, 150), 3).ToArray());
            input = OnTiles(input, 1, vent);
            Assert.Throws<OverflowException>(() => End(input));
            Assert.That(input.State.EnvironmentProgress.RandomState, Is.EqualTo(1u));
        }

        [Test]
        public void ReplayDrawsOncePerCharacterInEntityOrder()
        {
            var input = CombatCommandTestData.Input();
            input = OnTiles(input, 2, Vent(92, new CellCoord(4, 3), Rolls), Vent(91, new CellCoord(1, 3), Rolls));
            var first = End(input);
            var replay = End(input);
            var events = first.Events.OfType<CombatFumaroleEvent>().ToArray();
            Assert.That(events.Select(e => e.RecipientId.Value), Is.EqualTo(new[] { 1, 2 }));
            uint random = 2;
            foreach (var e in events)
            {
                Assert.That(e.ExpectedRandomState, Is.EqualTo(random));
                Assert.That(e.RollIndex, Is.EqualTo(EnvironmentRandomSequence.NextIndex(ref random, Rolls.Length)));
                Assert.That(e.FinalRandomState, Is.EqualTo(random));
            }
            Assert.That(first.FinalState.EnvironmentProgress.RandomState, Is.EqualTo(random));
            Assert.That(replay.FinalState.SameValues(first.FinalState), Is.True);
            Assert.That(replay.Events.Select(e => e.Kind), Is.EqualTo(first.Events.Select(e => e.Kind)));
            Assert.That(replay.Events.OfType<CombatFumaroleEvent>().Select(e => (e.Terrain.Id, e.RollIndex, e.ActualHealthLoss, e.ShieldGranted)),
                Is.EqualTo(events.Select(e => (e.Terrain.Id, e.RollIndex, e.ActualHealthLoss, e.ShieldGranted))));
            Assert.That(CombatCommandComposition.Project(first).Characters.Zip(CombatCommandComposition.Project(replay).Characters,
                (a, b) => a.SameValues(b)).All(equal => equal), Is.True);
        }

        private static CombatCommandTransition End(CombatCommandInput input) => CombatTurnCalculator.EndPlayerTurn(
            CombatCommandTestData.FreshCommand(input, CombatCommandKind.EndPlayerTurn), Rules);

        private static CharacterCombatFacts Final(CombatCommandTransition result) =>
            CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == Holder);

        private static int VentBudget(CharacterCombatFacts unit) =>
            unit.StatusEffects.Entries.OfType<ShieldStatus>().Single(s => s.Origin == FumaroleSettlement.ShieldOrigin).RemainingBudget;

        private static CombatCommandInput World(int max, int hp, bool reconstruct)
        {
            var input = CombatCommandTestData.Input();
            var holder = input.Characters.Single(c => c.EntityId == Holder);
            if (reconstruct)
                holder = CombatCommandTestData.With(holder, traits: new TraitStatusSnapshot[] { new ReconstructionTraitStatusSnapshot(1, false) });
            holder = holder.With(health: new HealthStateSnapshot(hp, max), items: new CharacterItemState(7, holder.Items.Effects))
                .WithStatusEffects(new StatusEffectSet(new AppliedStatus[] { new ShieldStatus(Other, 17, true, 0) }));
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == Holder ? holder : c).ToArray());
            return CombatItemDirectDamageTests.Items(input, new[] { new ItemDefinition(7, new WaterBucketItemSpec(2, 50)) });
        }

        private static StaticTerrainFact Vent(long id, CellCoord cell, FumaroleRoll[] rolls) =>
            new(id, cell, StaticTerrainKind.Fumarole, true, Array.Empty<Owner>(), endOccupancy: TurnEndTerrainDefinition.ForFumarole(rolls));

        private static CombatCommandInput OnTiles(CombatCommandInput input, uint random, params StaticTerrainFact[] tiles)
        {
            var environment = new MovementEnvironmentFacts(tiles);
            return input.WithWorld(input.State.With(environment: environment, environmentProgress: EnvironmentProgressFacts.Initial(environment, random)),
                input.Characters, input.Main, input.SoulCounts, input.Souls,
                new EnvironmentSemanticBindings(tiles.Select(t => t.Id).ToArray(), Array.Empty<long>(), Array.Empty<EntityId>()));
        }
    }
}
