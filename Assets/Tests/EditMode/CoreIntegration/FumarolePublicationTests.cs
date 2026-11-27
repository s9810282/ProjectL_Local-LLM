using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class FumarolePublicationTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void PlayerAndEnemyEndPublishOnlyOccupiedVents(bool occupied)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new Source(occupied));
            uint random = battle.Buffers.CombatStateReadSink.Current.CommandState.EnvironmentProgress.RandomState;
            for (int boundary = 1; boundary <= 2; boundary++)
            {
                var before = battle.Actor;
                if (boundary == 1) battle.Submit(battle.EndPlayerTurn());
                else
                {
                    for (int i = 0; battle.Buffers.CombatStateReadSink.Current.CommandState.Turn.CompletedControllerTurnCount < boundary; i++)
                    {
                        Assert.That(i, Is.LessThan(64));
                        Assert.That(battle.Core.CombatAdvance.AdvanceCombat(), Is.True);
                    }
                }
                Assert.That(battle.Buffers.CombatResultReadSink.TryGetLatest(out var result), Is.True);
                Assert.That(result.Events.Any(e => e.Kind == (boundary == 1 ? CombatEventKind.PlayerTurnEnded : CombatEventKind.EnemyPhaseEnded)), Is.True);
                var activations = result.Events.OfType<CombatFumaroleEvent>().ToArray();
                Assert.That(activations.Length, Is.EqualTo(occupied ? 1 : 0));
                if (occupied)
                {
                    var activation = activations.Single();
                    Assert.That(activation.ExpectedRandomState, Is.EqualTo(random));
                    int index = EnvironmentRandomSequence.NextIndex(ref random, Source.Rolls.Length);
                    var roll = Source.Rolls[index];
                    int cost = before.Health.MaxHealth * roll.HpCostPercent / 100;
                    Assert.That((activation.Terrain.Id, activation.RecipientId), Is.EqualTo((31L, before.EntityId)));
                    Assert.That((activation.RollIndex, activation.Roll, activation.FinalRandomState), Is.EqualTo((index, roll, (uint?)random)));
                    Assert.That((activation.ActualHealthLoss, activation.ShieldGranted),
                        Is.EqualTo((cost, before.Health.MaxHealth * roll.ShieldGainPercent / 100)));
                    Assert.That(battle.Actor.Health.CurrentHealth, Is.EqualTo(before.Health.CurrentHealth - cost));
                    int prior = before.StatusEffects.Entries.OfType<ShieldStatus>().Sum(s => s.RemainingBudget);
                    Assert.That(battle.Actor.StatusEffects.Entries.OfType<ShieldStatus>().Sum(s => s.RemainingBudget),
                        Is.EqualTo(prior + before.Health.MaxHealth * roll.ShieldGainPercent / 100));
                }
                Assert.That(battle.Buffers.CombatStateReadSink.Current.CommandState.EnvironmentProgress.RandomState, Is.EqualTo(random));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void InconsistentRandomOrMissingGrantCannotPublish(bool changeRandom)
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new Source(true));
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var progress = valid.FinalState.EnvironmentProgress;
            var forged = changeRandom
                ? valid.WithFinalState(valid.FinalState.With(environmentProgress: new EnvironmentProgressFacts(
                    progress.NextObjectEntryOrdinal, progress.NextSourceId, progress.RandomState ^ 1u)))
                : CombatCommandComposition.WithEvents(valid, valid.Events.Where(e => e is not CombatTraitStateEvent change ||
                    !change.Final.StatusEffects.Entries.OfType<ShieldStatus>().Any(s => s.Origin?.Kind == EffectOwnerKind.Terrain)).ToArray());
            var stores = battle.CaptureStores();
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            Assert.That(battle.CaptureStores(), Is.EqualTo(stores));
            battle.Buffers.BattleWriteSink.Apply(valid);
        }

        [Test]
        public void VentReceiptRequiresTheActualEndingFaction()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new Source(true));
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var end = valid.Events.OfType<CombatTurnEvent>().Single(e => e.Kind == CombatEventKind.PlayerTurnEnded);
            var wrong = new CombatTurnEvent(CombatEventKind.EnemyPhaseEnded, end.ActorId, end.Expected, end.Final);
            var forged = CombatCommandComposition.WithEvents(valid, valid.Events.Select(e => e == end ? wrong : e).ToArray());
            var before = new CoreIntegrationSnapshot(battle.Buffers);
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            before.AssertUnchanged(battle.Buffers);
            battle.Buffers.BattleWriteSink.Apply(valid);
        }

        [Test]
        public void PublishedVentBudgetRequiresTheObservedBalanceAndRecipient()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new Source(true));
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var units = CombatCommandComposition.Project(valid).Characters;
            var vent = valid.Events.OfType<CombatFumaroleEvent>().Single();
            var gift = valid.Events.OfType<CombatTraitStateEvent>().Single(e =>
                e.Final.StatusEffects.Entries.OfType<ShieldStatus>().Any(s => s.Origin == FumaroleSettlement.ShieldOrigin) &&
                !e.Expected.StatusEffects.Entries.OfType<ShieldStatus>().Any(s => s.Origin == FumaroleSettlement.ShieldOrigin));
            CharacterCombatFacts WithBudget(CharacterCombatFacts unit, int budget)
            {
                var entries = unit.StatusEffects.Entries.Where(s => s.Origin != FumaroleSettlement.ShieldOrigin)
                    .Append(new ShieldStatus(FumaroleSettlement.ShieldOrigin, budget, true, 0));
                return unit.WithStatusEffects(new StatusEffectSet(entries.ToArray()));
            }
            var inflated = new CombatTraitStateEvent(WithBudget(gift.Expected, 12), WithBudget(gift.Final, 12 + vent.ShieldGranted));
            var events = CombatCommandComposition.WithEvents(valid, valid.Events.Select(e => e == gift ? inflated : e).ToArray());
            Assert.Throws<InvalidOperationException>(() => FumarolePublication.Validate(events, units.Select(c =>
                c.EntityId == vent.RecipientId ? WithBudget(c, 12 + vent.ShieldGranted) : c).ToArray()));
            var bystander = units.First(c => c.EntityId != vent.RecipientId);
            Assert.Throws<InvalidOperationException>(() => FumarolePublication.Validate(valid, units.Select(c =>
                c.EntityId == bystander.EntityId ? WithBudget(c, vent.ShieldGranted) : c).ToArray()));
            battle.Buffers.BattleWriteSink.Apply(valid);
        }

        [Test]
        public void ZeroValueActivationStillRequiresItsDrawEvidence()
        {
            using var battle = new ConfiguredMovementBattle(ConfiguredMovementBattle.Config, new Source(true, zeroRolls: true));
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            var activation = valid.Events.OfType<CombatFumaroleEvent>().Single();
            Assert.That((activation.ActualHealthLoss, activation.ShieldGranted), Is.EqualTo((0, 0)));
            var forged = CombatCommandComposition.WithEvents(valid, valid.Events.Where(e => e != activation).ToArray());
            var stores = battle.CaptureStores();
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            Assert.That(battle.CaptureStores(), Is.EqualTo(stores));
            battle.Buffers.BattleWriteSink.Apply(valid);
        }

        private sealed class Source : IBattleInitializationSource
        {
            internal static readonly FumaroleRoll[] Rolls = { new(10, 25), new(20, 35), new(30, 45) };
            private readonly bool _occupied;
            private readonly bool _zeroRolls;
            internal Source(bool occupied, bool zeroRolls = false)
            {
                _occupied = occupied;
                _zeroRolls = zeroRolls;
            }

            public BattleInitialization Read(IDataBaseQueryContext database, int chapterKey, StageKey stageKey)
            {
                var d = new ConfiguredMovementBattle.EncounterSource().Read(database, chapterKey, stageKey);
                using var fixture = new CoreAuthoringFixture();
                var asset = fixture.Create<TerrainDefinitionDataSO>();
                using var serialized = new SerializedObject(asset);
                serialized.FindProperty("kind").intValue = (int)TerrainContentKind.Fumarole;
                var pairs = serialized.FindProperty("fumaroleRolls");
                for (int i = 0; i < Rolls.Length; i++)
                {
                    var pair = pairs.GetArrayElementAtIndex(i);
                    pair.FindPropertyRelative("hpCostPercent").intValue = _zeroRolls ? 0 : Rolls[i].HpCostPercent;
                    pair.FindPropertyRelative("shieldGainPercent").intValue = _zeroRolls ? 0 : Rolls[i].ShieldGainPercent;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var vent = Chapter2TerrainAuthoringTests.Read(asset, _occupied ? new CellCoord(0, 1) : new CellCoord(7, 5));
                return new BattleInitialization(d.Stage, d.MainAnchor, d.MainRotation, d.Units, d.Structures, d.Categories,
                    d.AttackProfiles, new MovementEnvironmentFacts(new[] { vent }),
                    new EnvironmentSemanticBindings(new[] { vent.Id }, Array.Empty<long>(), Array.Empty<EntityId>()), clearRewards: d.ClearRewards);
            }
        }
    }
}
