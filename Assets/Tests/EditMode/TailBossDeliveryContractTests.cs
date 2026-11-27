using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossDeliveryContractTests
    {
        private static readonly EntityId Owner = new EntityId(2);
        private static readonly CellCoord Tail = new CellCoord(4, 2);
        private static readonly CellCoord Body = new CellCoord(4, 3);

        [Test]
        public void TailPrimaryAndBodySplashShareOneHealthRowAndKeepIndependentRoles()
        {
            var cells = new[] { Tail };
            var origin = new CombatDamageOrigin(new CellCoord(1, 2), new EntityId(1), 1);
            var tail = new AttackHitContactSnapshot(0, Owner, AttackTargetRole.Primary, 100, origin, AttackContactPart.Tail, cells);
            var body = new AttackHitContactSnapshot(1, Owner, AttackTargetRole.Additional, 70, origin, AttackContactPart.Body, new[] { Body });
            cells[0] = Body;
            var hit = new AttackHitResult(Owner, 30, 13, AttackTargetRole.None, 100, 0, 0, new[] { tail, body });
            var preview = new AttackTargetPreview(hit, 17, new[] { Body }, 10, 1, 1, 0);

            Assert.That(preview.Contacts[0].Cells, Is.EqualTo(new[] { Tail }));
            Assert.That(preview.Contacts[1].Part, Is.EqualTo(AttackContactPart.Body));
            Assert.That(preview.TargetHealthAfter, Is.EqualTo(13));
            AttackResult Result(AttackContactPart primaryPart) => AttackResult.FromFacts(new EntityId(1), Owner,
                Rotation4.R0, new UnitActionUseSettlementSnapshot(new EntityId(1), UnitActionUse.Available, UnitActionUse.Attacked),
                new[] { Tail, Body }, new[] { hit }, new AttackCellSelection(Tail, new[] { Tail }, new[] { Body }),
                attackGroup: 1, primaryPart: primaryPart);
            Assert.That(Result(AttackContactPart.Tail).OriginalPrimaryPart, Is.EqualTo(AttackContactPart.Tail));
            Assert.Throws<ArgumentException>(() => Result(AttackContactPart.Body));
        }

        [Test]
        public void RepeatedDeliveryToTheSamePartKeepsBothContactIndices()
        {
            var origin = new CombatDamageOrigin(Body, new EntityId(1), 1);
            var first = new AttackHitContactSnapshot(0, Owner, AttackTargetRole.Designated, 100, origin, AttackContactPart.Tail, new[] { Tail });
            var second = new AttackHitContactSnapshot(1, Owner, AttackTargetRole.Designated, 100, origin, AttackContactPart.Tail, new[] { Tail });
            var hit = new AttackHitResult(Owner, 30, 10, AttackTargetRole.Designated, 100, 0, 0, new[] { first, second });
            var outcome = new AttackOutcomeSnapshot(new[] { hit }, Array.Empty<TraitActivationSnapshot>());
            Assert.That(outcome.Hits[0].Contacts[1].DeliveryIndex, Is.EqualTo(1));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void PiercingCanSkipLaterBodyContactOnlyAfterOwnerDeath(bool killed, bool deliverBody)
        {
            var actor = new EntityId(1);
            var start = new CellCoord(4, 1);
            var path = new[] { Tail, Body };
            var origin = new CombatDamageOrigin(start, actor, 1);
            var source = new EffectOriginKey(EffectOwnerKind.Trait, actor.Value, (int)TraitKey.PiercingFalloff, "main");
            var delivery = new PiercingShotDelivery(source, start, Tail, new CellCoord(0, 1), path,
                new[] { new PiercingShotEncounter(Owner, 0, Tail, 100, AttackContactPart.Tail),
                    new PiercingShotEncounter(Owner, 1, Body, 70, AttackContactPart.Body) }, Body, PiercingShotStopReason.TargetBudget);
            var contacts = new List<AttackHitContactSnapshot> {
                new AttackHitContactSnapshot(0, Owner, AttackTargetRole.Primary, 100, origin, AttackContactPart.Tail, new[] { Tail }) };
            if (deliverBody)
                contacts.Add(new AttackHitContactSnapshot(1, Owner, AttackTargetRole.Effect, 100, origin, AttackContactPart.Body, new[] { Body }));
            var hit = new AttackHitResult(Owner, 30, killed ? 0 : 10, deliverBody ? AttackTargetRole.None : AttackTargetRole.Primary,
                100, 0, 0, contacts);
            AttackResult Result() => AttackResult.FromFacts(actor, Owner, Rotation4.R0,
                new UnitActionUseSettlementSnapshot(actor, UnitActionUse.Available, UnitActionUse.Attacked),
                path, new[] { hit }, new AttackCellSelection(Tail, new[] { Tail }, Array.Empty<CellCoord>()),
                piercingShot: delivery, attackGroup: 1, primaryPart: AttackContactPart.Tail);
            if (deliverBody || killed) Assert.That(Result().Hits.Length, Is.EqualTo(1));
            else Assert.Throws<ArgumentException>(() => Result());
        }

        [TestCase(3, 4, false)]
        [TestCase(6, 7, true)]
        public void SacrificePlansAndConsumesProtectionAtStruckPart(int guardianX, int guardianY, bool protectedHit)
        {
            var input = SacrificeTraitTests.Input();
            var guardian = new EntityId(5);
            var location = new CellCoord(guardianX, guardianY);
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c => c.EntityId == guardian
                ? c.WithPlacement(CharacterRuntimeArea.Field, null, location, Rotation4.R0, new[] { location }) : c).ToArray());
            var (original, world, ledger) = CombatItemDirectDamageTests.Prepare(input);
            var cell = new CellCoord(7, 7);
            var hit = new DeliveredAttackHit(Owner, AttackTargetRole.Primary, original.CommonDamage, 100,
                original.Actor.Anchor, part: AttackContactPart.Tail, cells: new[] { cell });
            var delivery = new ResolvedAttackDelivery(new[] { hit }, new[] { cell });
            var plan = new CommandAttackPlan(original.Input, original.Rules, original.Profile, original.OriginalActor,
                original.Actor, original.Environment, original.Walls, original.Selection, delivery, original.Engine,
                original.Bindings, original.Pipeline, original.CommonDamage, original.Direction, false);
            var recipients = new HashSet<EntityId>();
            AttackDirectDamageCalculator.Apply(plan, world, ledger, recipients);

            var recipient = protectedHit ? guardian : Owner;
            Assert.That(recipients, Is.EquivalentTo(new[] { recipient }));
            Assert.That(ledger.Contacts(recipient)[0].OriginalTargetId, Is.EqualTo(Owner));
            Assert.That(ledger.Contacts(recipient)[0].Cells, Is.EqualTo(new[] { cell }));
            Assert.That(world.Characters[Owner].Health.IsDead, Is.EqualTo(!protectedHit));
            Assert.That(ledger.Reactions.Count, Is.EqualTo(protectedHit ? 1 : 0));
        }
    }
}
