using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Tests.Core
{
    public sealed class WhiteFlameStatusTests
    {
        private static readonly IMovementTileRule[] NoRules = Array.Empty<IMovementTileRule>();
        private static EffectOriginKey Origin(int id) => new(EffectOwnerKind.StageGimmick, id, (int)StageGimmickKey.WhiteFlame, "flame");

        [TestCase(Owner.Player, Owner.Player)]
        [TestCase(Owner.Player, Owner.Enemy)]
        [TestCase(Owner.Enemy, Owner.Player)]
        [TestCase(Owner.Enemy, Owner.Enemy)]
        public void PickupAndRenewal_LastForTwoOwnTurnsStartingAfterLatestGrant(Owner recipient, Owner pickupEnd)
        {
            var other = recipient == Owner.Player ? Owner.Enemy : Owner.Player;
            var grant = AppliedStatusRules.Apply(StatusEffectSet.Empty, new WhiteFlameStatus(Origin(1)));
            var afterPickup = AppliedStatusRules.EndControllerTurn(grant, recipient, pickupEnd);
            Assert.That(afterPickup, Is.SameAs(grant));
            var first = Turn(afterPickup, recipient, recipient);
            Assert.That(((WhiteFlameStatus)first.Entries.Single()).RemainingOwnTurnEnds, Is.EqualTo(1));
            Assert.That(Turn(first, recipient, other), Is.SameAs(first));
            var lastTurn = AppliedStatusRules.BeginControllerTurn(first, recipient, recipient);
            var renewed = AppliedStatusRules.Apply(lastTurn, new WhiteFlameStatus(Origin(2)));
            renewed = AppliedStatusRules.EndControllerTurn(renewed, recipient, recipient);
            var character = CombatCommandTestData.Character(11, EntityKey.Unit_Demon, CellCoord.Zero, recipient)
                .WithStatusEffects(renewed);
            var published = StatusEffectReadModel.Capture(character).Single();
            Assert.That(published.Classification, Is.EqualTo(StatusEffectClassification.Buff));
            Assert.That(published.Sources.Single().RemainingAffectedSideTurnEnds, Is.EqualTo(2));
            Assert.That(published.Sources.Single().Origin, Is.EqualTo(Origin(2)));
            var afterOne = Turn(renewed, recipient, recipient);
            Assert.That(afterOne.Entries.Count, Is.EqualTo(1));
            Assert.That(Turn(afterOne, recipient, recipient).Entries, Is.Empty);
        }

        [Test]
        public void FixedRangeOverridesTerrainAndPull_ExpiryUsesCurrentStats()
        {
            var input = StaticTerrainIntegrationTests.Terrain(PullTestData.Input(3, 2, 4),
                StaticTerrainIntegrationTests.Tile(71, PullTestData.Origin, StaticTerrainKind.Sandstorm));
            var actor = Protect(input.Characters[0]);
            input = Replace(input, actor);
            var range = CombatCommandCalculator.GetAttackRange(input);
            Assert.That(range.BasicAttackCells.Length, Is.EqualTo(4));
            Assert.That(range.RangeCells.Length, Is.EqualTo(4));
            Assert.That(CombatCommandCalculator.GetUnitAttackRange(input).RangeCells.Length, Is.EqualTo(4));
            actor = actor.With(stats: actor.Stats.With(appointRange: 5));
            var expired = Turn(Turn(actor.StatusEffects, actor.Owner, actor.Owner), actor.Owner, actor.Owner);
            range = CombatCommandCalculator.GetAttackRange(Replace(input, actor.WithStatusEffects(expired)));
            Assert.That(range.BasicAttackCells.Length, Is.EqualTo(16));
            Assert.That(range.RangeCells.Length, Is.EqualTo(24));
        }

        [Test]
        public void ProtectedCannonKeepsMinimumRangeAndCanAimExactlyTwoAway()
        {
            var input = CombatCommandTestData.Input(category: CategoryKey.Cannon);
            input = Replace(input, Protect(input.Characters[0]));
            var range = CombatCommandCalculator.GetAttackRange(input);
            var cells = range.AttackAims.ToArray().Select(a => a.Cell.Value).ToArray();
            Assert.That(cells, Has.Member(new CellCoord(3, 3)));
            Assert.That(cells, Has.No.Member(new CellCoord(2, 3)));
            Assert.That(cells, Has.No.Member(new CellCoord(4, 3)));
            Assert.That(range.RangeCells.ToArray(), Is.EquivalentTo(range.BasicAttackCells.ToArray()));
        }

        [TestCase(CategoryKey.Main)]
        [TestCase(CategoryKey.Cannon)]
        public void DirectCellOnHostileRecipientIsRejectedInRangePreviewAndCommand(CategoryKey category)
        {
            var input = CombatCommandTestData.Input(category: category);
            input = Replace(input, Protect(input.Characters.Single(c => c.Anchor == input.Aim.Cell)));
            Assert.That(CombatCommandCalculator.GetAttackRange(input).AttackAims.ToArray(), Has.No.Member(input.Aim));
            Assert.That(CombatCommandCalculator.Preview(input, NoRules).CanAttack, Is.False);
            Assert.That(CombatCommandCalculator.Calculate(input, NoRules).Accepted, Is.False);
        }

        [TestCase(TargetingChoiceMode.Direction)]
        [TestCase(TargetingChoiceMode.All)]
        [TestCase(TargetingChoiceMode.Single)]
        public void IndirectAimCanDamageItsOnlyProtectedVictim(TargetingChoiceMode mode)
        {
            var input = CombatCommandTestData.Input(Method(mode), Aim(mode), empty: true, category:
                mode == TargetingChoiceMode.Single ? CategoryKey.Cannon : CategoryKey.Main);
            var target = Protect(CombatCommandTestData.Character(2, EntityKey.Unit_Demon, new CellCoord(4, 3), Owner.Enemy));
            input = CombatCommandTestData.With(input, input.Characters.Append(target).ToArray());
            Assert.That(CombatCommandCalculator.GetAttackRange(input).AttackAims.ToArray(), Has.Member(input.Aim));
            var preview = CombatCommandCalculator.Preview(input, NoRules);
            Assert.That(preview.CanAttack, Is.True, preview.FailureReason.ToString());
            Assert.That(preview.Targets.ToArray().Single(t => t.TargetId == target.EntityId).ExpectedDamage, Is.Positive);
            var result = CombatCommandCalculator.Calculate(input, NoRules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == target.EntityId)
                .Health.CurrentHealth, Is.LessThan(target.Health.CurrentHealth));
        }

        [TestCase(TargetingChoiceMode.Direction, true)]
        [TestCase(TargetingChoiceMode.Single, true)]
        [TestCase(TargetingChoiceMode.Single, false)]
        public void EnemyChoosesOnlyAttacksThatCanActuallyDamageProtectedMain(TargetingChoiceMode mode, bool indirect)
        {
            var input = EnemyFollowupEstimateTests.World(actorCell: new CellCoord(1, 2), targetCell: new CellCoord(4, 2), range: 4);
            var main = Protect(input.Characters.Single(c => c.Owner == Owner.Player));
            var actor = input.Characters.Single(c => c.Owner == Owner.Enemy);
            var category = indirect && mode == TargetingChoiceMode.Single ? CategoryKey.Cannon : CategoryKey.Main;
            var updated = CombatCommandTestData.With(actor, category: CategorySnapshot.CreateStateless(category));
            var profile = new CombatAttackProfile(CombatCommandTestData.Spec(actor.CharacterKey, 40, category),
                indirect ? Method(mode) : input.Profiles[0].Method);
            input = CombatCommandTestData.With(input, new[] { main, updated }, profiles:
                input.Profiles.Select(p => p.Definition.Key == actor.CharacterKey ? profile : p).ToArray());
            var result = CombatCommandCalculator.Advance(input, NoRules);
            Assert.That(result.Accepted, Is.True, result.Reason);
            var after = CombatCommandComposition.Project(result).Characters.Single(c => c.EntityId == main.EntityId);
            if (indirect)
            {
                Assert.That(result.Attack.HasValue, Is.True);
                Assert.That(after.Health.CurrentHealth, Is.LessThan(main.Health.CurrentHealth));
                if (mode == TargetingChoiceMode.Single)
                    Assert.That(result.Attack.Value.TargetCell, Is.Not.EqualTo(main.Anchor.Value));
            }
            else
            {
                Assert.That(result.Attack.HasValue, Is.False);
                Assert.That(after.Health.CurrentHealth, Is.EqualTo(main.Health.CurrentHealth));
            }
        }

        [Test]
        public void ThreatCacheTracksProtectedCellsAcrossGrantMoveAndExpiry()
        {
            var input = CombatCommandTestData.Input(new TargetingMethodSpec(TargetingShape.RadialSquare,
                TargetingChoiceMode.Single, TargetingSplash.None, 0));
            var target = input.Characters.Single(c => c.EntityId == new EntityId(2));
            var ordinary = EnemyThreatField.ReadSet.Capture(input);
            var protectedTarget = Protect(target);
            var granted = EnemyThreatField.ReadSet.Capture(Replace(input, protectedTarget));
            Assert.That(granted.Matches(ordinary), Is.False);
            var moved = CombatCommandTestData.With(target, position: new CellCoord(3, 3));
            Assert.That(ordinary.Matches(EnemyThreatField.ReadSet.Capture(Replace(input, moved))), Is.True);
            var movedProtection = EnemyThreatField.ReadSet.Capture(Replace(input, Protect(moved)));
            Assert.That(granted.Matches(movedProtection), Is.False);
            var remaining = Turn(protectedTarget.StatusEffects, target.Owner, target.Owner);
            Assert.That(granted.Matches(EnemyThreatField.ReadSet.Capture(Replace(input, target.WithStatusEffects(remaining)))), Is.True);
            var expired = Turn(remaining, target.Owner, target.Owner);
            Assert.That(granted.Matches(EnemyThreatField.ReadSet.Capture(Replace(input, target.WithStatusEffects(expired)))), Is.False);
        }

        [TestCase(TargetingChoiceMode.Single, CategoryKey.Main, 0)]
        [TestCase(TargetingChoiceMode.Single, CategoryKey.Cannon, 140)]
        [TestCase(TargetingChoiceMode.Direction, CategoryKey.Main, 200)]
        public void ThreatAtProtectedProjectedEndpointIncludesOnlyIndirectHits(TargetingChoiceMode mode, CategoryKey category, int expected)
        {
            var method = mode == TargetingChoiceMode.Single && category == CategoryKey.Main
                ? new TargetingMethodSpec(TargetingShape.RadialSquare, mode, TargetingSplash.None, 0) : Method(mode);
            var input = CombatCommandTestData.Input(method, category: category);
            var target = Protect(input.Characters.Single(c => c.EntityId == new EntityId(2)));
            input = Replace(input, target);
            var context = new EnemyDecisionContext(input, EnemyDecisionSettings.Default);
            using var builder = new EnemyThreatField.Builder(context);
            while (!builder.IsComplete) builder.Step();
            var threats = builder.Build();
            Assert.That(threats.Evaluate(target, target.Anchor.Value).EstimatedLossPermille, Is.EqualTo(expected));
            Assert.That(threats.Evaluate(target, new CellCoord(3, 3)).EstimatedLossPermille, Is.EqualTo(expected));
        }

        [TestCase(CategoryKey.Cannon, true, true)]
        [TestCase(CategoryKey.Cannon, false, false)]
        [TestCase(CategoryKey.Main, true, false)]
        public void ProjectedSplashUsesTheOccupantWhoActuallyVacatesItsOnlyAim(CategoryKey category,
            bool moverHoldsAim, bool canHit)
        {
            var center = new CellCoord(3, 3);
            var endpoint = new CellCoord(4, 3);
            var method = new TargetingMethodSpec(TargetingShape.CardinalLine, TargetingChoiceMode.Single, TargetingSplash.Cross, 70);
            var input = CombatCommandTestData.Input(method, AttackAim.ForCell(center), empty: true, category: category);
            var attacker = CombatCommandTestData.With(input.Characters[0], appointRange: 2);
            var holder = Protect(CombatCommandTestData.Character(2, EntityKey.Unit_Demon, center, Owner.Enemy));
            var bystander = Protect(CombatCommandTestData.Character(3, EntityKey.Unit_Demon, new CellCoord(4, 4), Owner.Enemy));
            input = CombatCommandTestData.With(input, new[] { attacker, input.Characters[1], holder, bystander });
            var mover = moverHoldsAim ? holder : bystander;
            using var builder = new EnemyThreatField.Builder(new EnemyDecisionContext(input, EnemyDecisionSettings.Default));
            while (!builder.IsComplete) builder.Step();
            var exposure = builder.Build().Evaluate(mover, endpoint);

            Assert.That(CombatCommandCalculator.Preview(input, NoRules).CanAttack, Is.False);
            var moved = Protect(CombatCommandTestData.With(mover, position: endpoint));
            var preview = CombatCommandCalculator.Preview(Replace(input, moved), NoRules);
            Assert.That(preview.CanAttack, Is.EqualTo(canHit));
            int damage = canHit ? preview.Targets.ToArray().Single(t => t.TargetId == mover.EntityId).ExpectedDamage : 0;
            Assert.That(exposure.EstimatedLossPermille, Is.EqualTo(damage * 1000 / mover.Health.MaxHealth));
        }

        private static TargetingMethodSpec Method(TargetingChoiceMode mode) => mode == TargetingChoiceMode.Single
            ? new TargetingMethodSpec(TargetingShape.RadialSquare, mode, TargetingSplash.Radial, 70)
            : new TargetingMethodSpec(mode == TargetingChoiceMode.Direction ? TargetingShape.Fan : TargetingShape.RadialSquare,
                mode, TargetingSplash.None, 0);

        private static AttackAim Aim(TargetingChoiceMode mode) => mode switch
        {
            TargetingChoiceMode.Single => AttackAim.ForCell(new CellCoord(4, 4)),
            TargetingChoiceMode.Direction => AttackAim.ForDirection(AttackDirection.Right),
            _ => AttackAim.ForAll()
        };

        private static CharacterCombatFacts Protect(CharacterCombatFacts target) => target.WithStatusEffects(
            AppliedStatusRules.Apply(target.StatusEffects, new WhiteFlameStatus(Origin(1))));

        private static CombatCommandInput Replace(CombatCommandInput input, CharacterCombatFacts changed) =>
            CombatCommandTestData.With(input, input.Characters.Select(c => c.EntityId == changed.EntityId ? changed : c).ToArray());

        private static StatusEffectSet Turn(StatusEffectSet statuses, Owner recipient, Owner side) =>
            AppliedStatusRules.EndControllerTurn(AppliedStatusRules.BeginControllerTurn(statuses, recipient, side), recipient, side);
    }
}
