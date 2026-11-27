using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Tests.CoreIntegration
{
    public sealed class WhiteFlameStatusForgeryTests
    {
        [TestCase("protection")]
        [TestCase("fire")]
        [TestCase("clear")]
        public void ValidPickupCannotAuthorizeAnAdditionalStatusChange(string alteration)
        {
            using var battle = Open(true);
            var valid = CombatCommandCalculator.Calculate(HaboobPublicationTests.EndInput(battle), Array.Empty<IMovementTileRule>());
            Assert.That(valid.Accepted, Is.True, valid.Reason);
            var contacts = valid.Events.OfType<CombatWhiteFlameEvent>().SelectMany(e => e.Contacts).ToArray();
            Assert.That(contacts.Any(c => c.IsPickup && c.RecipientId == battle.Actor.EntityId), Is.True);
            Assert.That(contacts.Any(c => c.RecipientId == battle.Main.EntityId), Is.False);
            var recipient = alteration == "clear" ? battle.Actor.EntityId : battle.Main.EntityId;
            RejectAndApplyOriginal(battle, valid, recipient, alteration);
        }

        [Test]
        public void OrdinaryTurnStartCannotGrantWhiteFlameProtection()
        {
            using var battle = Open(false);
            var input = battle.Publication().Assembler.Assemble(new CombatActionRequest(0, CombatCommandKind.StartControllerTurn,
                EntityId.Empty, default, processingKind: CombatProcessingKind.Advance));
            var valid = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            Assert.That(valid.Accepted, Is.True, valid.Reason);
            Assert.That(valid.Events.OfType<CombatWhiteFlameEvent>(), Is.Empty);
            RejectAndApplyOriginal(battle, valid, battle.Main.EntityId, "protection");
        }

        [Test]
        public void OneFactionStartCannotConsumeTwoFireTicks()
        {
            using var battle = Open(false);
            var flame = battle.Buffers.CombatStateReadSink.Current.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single();
            var origin = WhiteFlameGimmickRule.Origin(flame.Id, 1);
            PeriodicStatusPublicationTests.Install(battle, battle.Actor,
                new StatusEffectSet(new AppliedStatus[] { new FireStatus(origin, 3) }));
            var input = battle.Publication().Assembler.Assemble(new CombatActionRequest(0, CombatCommandKind.StartControllerTurn,
                EntityId.Empty, default, processingKind: CombatProcessingKind.Advance));
            var valid = CombatCommandCalculator.Advance(input, Array.Empty<IMovementTileRule>());
            var world = CombatCommandComposition.Project(valid);
            var actor = world.Characters.Single(c => c.EntityId == battle.Actor.EntityId);
            Assert.That(actor.StatusEffects.Entries.OfType<FireStatus>().Single().RemainingAffectedSideStarts, Is.EqualTo(2));
            var extraTick = new StatusEffectSet(actor.StatusEffects.Entries
                .Select(s => s is FireStatus ? new FireStatus(origin, 1) : s).ToArray());
            RejectAndApplyOriginal(battle, valid, world, actor, actor.WithStatusEffects(extraTick));
        }

        private static void RejectAndApplyOriginal(ConfiguredMovementBattle battle, CombatCommandTransition valid,
            EntityId recipient, string alteration)
        {
            var world = CombatCommandComposition.Project(valid);
            var character = world.Characters.Single(c => c.EntityId == recipient);
            var statuses = character.StatusEffects.Entries.ToList();
            var flame = world.State.Gimmicks.Entries.OfType<WhiteFlameGimmickState>().Single();
            var origin = WhiteFlameGimmickRule.Origin(flame.Id, 1);
            if (alteration == "clear")
                Assert.That(statuses.RemoveAll(s => s is WhiteFlameStatus), Is.EqualTo(1));
            else
                statuses.Add(alteration == "fire" ? new FireStatus(origin, 3) : new WhiteFlameStatus(origin));
            var altered = character.WithStatusEffects(new StatusEffectSet(statuses));
            RejectAndApplyOriginal(battle, valid, world, character, altered);
        }

        private static void RejectAndApplyOriginal(ConfiguredMovementBattle battle, CombatCommandTransition valid,
            CombatCommandInput world, CharacterCombatFacts character, CharacterCombatFacts altered)
        {
            var recipient = character.EntityId;
            var projected = world.Characters.ToDictionary(c => c.EntityId);
            projected[recipient] = altered;
            var events = new List<CombatEvent>();
            CombatCommandEvents.TraitState(events, character, altered);
            var extra = CombatTurnCalculator.Changed(world, projected, world.State, events);
            var forged = CombatCommandComposition.Merge(valid.Input, new[] { valid, extra });
            var stores = battle.CaptureStores();
            Assert.Throws<InvalidOperationException>(() => battle.Buffers.BattleWriteSink.Apply(forged));
            Assert.That(battle.CaptureStores(), Is.EqualTo(stores));
            battle.Buffers.BattleWriteSink.Apply(valid);
            var published = battle.Buffers.CharacterReadSink.Characters.Single(c => c.EntityId == recipient).ToFacts();
            Assert.That(published.StatusEffects.SameValues(character.StatusEffects), Is.True);
        }

        private static ConfiguredMovementBattle Open(bool start) => new(ConfiguredMovementBattle.Config,
            new HaboobPublicationTests.Source(new StageGimmickSpec[] { new WhiteFlameGimmickSpec(1, new[] { new CellCoord(0, 1) }) }),
            startPlayerTurn: start);
    }
}
