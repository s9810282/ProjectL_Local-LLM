using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat.EnemyAi;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Tests.Core
{
    public sealed class EnemyRopeAssessmentTests
    {
        private static readonly ItemDefinition Rope = new ItemDefinition(3, new RopeItemSpec(1));
        private static readonly ItemDefinition Soup = new ItemDefinition(5, new SoupItemSpec(25));
        private static readonly IMovementTileRule[] Rules = EnemyAiBenchmarkFixtures.Rules;
        private static readonly EnemyDecisionSettings Settings = EnemyDecisionReuseParityTests.Tuning(true);

        [TestCase(1u)]
        [TestCase(2u)]
        public void TwoEquidistantSurvivorsGiveTheSameMeanAndDecision(uint cursor)
        {
            var input = Input(cursor);
            string before = EnemyActionAssessmentTests.Encode(input);
            var candidate = EnemyDecision.Attack(input.ActorId, AttackAim.ForAll(), default);
            Assert.That(CombatActionAssessment.TryAssess(input, candidate, Rules, new EnemyDecisionContext(input, Settings),
                out var facts, out _), Is.True);
            using var session = new EnemyDecisionSession(input, Rules, Settings);
            EnemyUtilityDecisionTests.Drain(session);

            Assert.That(EnemyActionAssessmentTests.Encode(input), Is.EqualTo(before));
            TestContext.WriteLine($"cursor={cursor}, decision={session.Decision.Kind}");
            Assert.That(EnemyUtilityScorer.AttackBenefit(facts), Is.EqualTo(250));
            Assert.That(session.Decision, Is.EqualTo(candidate));
        }

        [TestCase(1u)]
        [TestCase(2u)]
        public void EquallyInformedAttackAfterMoveUsesTheSameMean(uint cursor)
        {
            var input = EnemyFollowupEstimateTests.ReplaceActor(Input(cursor), unit =>
                CombatCommandTestData.With(unit, position: new CellCoord(2, 2), actionUse: UnitActionUse.Available));
            var move = EnemyDecision.Move(input.ActorId, new MovementPath(new[] { new CellCoord(2, 2), new CellCoord(3, 2) }), default);
            var context = new EnemyDecisionContext(input, Settings);
            Assert.That(CombatActionAssessment.TryAssess(input, move, Rules, context, out var facts, out var moved), Is.True);
            Assert.That(facts.IsPrecise, Is.True);
            Assert.That(EnemyFollowupEstimateTests.Followup(moved, context, preciseMove: true), Is.EqualTo(250));
        }

        [TestCase(1u, 1, 1015568748u, 0)]
        [TestCase(2u, 2, 1017233273u, 1)]
        public void LiveAndOrdinaryPreviewStillDrawOnceAndSettleTheSelectedTarget(uint cursor, int id, uint finalCursor, int applied)
        {
            var input = Input(cursor);
            var aim = AttackAim.ForAll();
            var attack = input.WithIntent(CombatCommandKind.Attack, aim, default, null, null);
            using var preview = CombatCommandCalculator.BeginPreview(attack, Rules);
            while (!preview.IsComplete) preview.Step();
            var live = CombatCommandCalculator.AdvancePrepared(input, EnemyDecision.Attack(input.ActorId, aim, default), Rules);
            foreach (var result in new[] { preview.Transition, live })
            {
                Assert.That(result.Accepted, Is.True, result.Reason);
                var activation = result.Events.OfType<CombatItemEvent>().Single();
                Assert.That(activation.TargetId, Is.EqualTo(new EntityId(id)));
                Assert.That(activation.AppliedMagnitude, Is.EqualTo(applied));
                Assert.That(activation.Reason, Is.EqualTo(applied == 0 ? ItemEventReason.DuplicateEffect : ItemEventReason.Activated));
                Assert.That(result.FinalState.ItemRandomState, Is.EqualTo(finalCursor));
                Assert.That(CombatItemDirectDamageTests.Final(result, input.ActorId.Value).Items.EquippedItemKey, Is.Null);
                var events = result.Events.ToList();
                Assert.That(events.IndexOf(events.OfType<CombatAttackEvent>().Single()), Is.LessThan(events.IndexOf(activation)));
                if (applied != 0)
                    Assert.That(events[events.IndexOf(activation) - 1], Is.TypeOf<CombatTraitStateEvent>());
            }
        }

        [Test]
        public void ThreeDistinctSurvivorsRoundTheMeanOnceAndProjectOnlyTheSlot()
        {
            var input = AddThird(Input(1), new CellCoord(2, 2));
            var transition = Project(input, AttackAim.ForAll(), out var tie);
            Assert.That(tie.TiedCount, Is.EqualTo(3));
            Assert.That(tie.NewlyRestrictedCount, Is.EqualTo(1));
            Assert.That(tie.AffectedTargets, Is.EqualTo(new[] { new EntityId(2) }));
            var facts = Score(input);
            Assert.That(facts.RestrictionDeltaPermille, Is.EqualTo(166));
            Assert.That(facts.Gaps.HasFlag(CombatAssessmentGap.RandomOutcome), Is.True);
            Assert.That(CombatActionAdmission.IsMovementRestricted(CombatItemDirectDamageTests.Final(transition, 2)), Is.False);
            Assert.That(CombatItemDirectDamageTests.Final(transition, input.ActorId.Value).Items.EquippedItemKey, Is.Null);
            Assert.That(transition.FinalState.ItemRandomState, Is.EqualTo(1u));
            Assert.That(transition.Events.OfType<CombatItemEvent>(), Is.Empty);
        }

        [Test]
        public void AssessmentYieldsBetweenTiedRecipientsBeforePublishingTheMean()
        {
            var input = AddThird(Input(1), new CellCoord(2, 2));
            var attack = input.WithIntent(CombatCommandKind.Attack, AttackAim.ForAll(), default, null, null);
            bool received = false;
            using var preview = CombatCommandCalculator.BeginPreview(attack, Rules, _ => received = true);
            int targetSteps = 0;
            while (!preview.IsComplete)
            {
                preview.Step();
                if (preview.Phase != "AssessRopeTarget") continue;
                Assert.That(received, Is.False);
                targetSteps++;
            }
            Assert.That(targetSteps, Is.EqualTo(3));
            Assert.That(received, Is.True);
        }

        [Test]
        public void TiedMeanPreservesKnownHealthLoss()
        {
            var input = Input(1);
            input = CombatCommandTestData.With(input, characters: input.Characters.Select(c =>
                c.EntityId.Value == 2 ? c.WithStatusEffects(StatusEffectSet.Empty) : c).ToArray());
            var facts = Score(input);
            Assert.That(facts.IsPrecise, Is.True);
            Assert.That(facts.OpponentHpLossPermille, Is.EqualTo(400));
            Assert.That(facts.RestrictionDeltaPermille, Is.EqualTo(250));
            Assert.That(EnemyUtilityScorer.AttackBenefit(facts), Is.EqualTo(650));
        }

        [Test]
        public void RedirectionCountsTheGuardianOnceEvenWhenItAlsoTakesItsOwnHit()
        {
            var input = AddThird(Input(1), new CellCoord(2, 2));
            var units = input.Characters.Select(c => c.EntityId.Value == 1
                ? CombatCommandTestData.With(c.WithStatusEffects(StatusEffectSet.Empty), position: new CellCoord(4, 3), hp: 5)
                : c).ToArray();
            input = TraitCombatFixtures.Equip(CombatCommandTestData.With(input, characters: units, main: input.Main.WithCurrentHealth(5)),
                EntityKey.Unit_Shielder, new SacrificeTraitSpec(2, 1));
            var transition = Project(input, AttackAim.ForAll(), out var tie);
            Assert.That(transition.Attack.Value.Hits.ToArray().Select(h => h.TargetId), Is.EquivalentTo(new[] { new EntityId(2), new EntityId(3) }));
            Assert.That(CombatItemDirectDamageTests.Final(transition, 1).Health.CurrentHealth, Is.EqualTo(5));
            Assert.That(tie.TiedCount, Is.EqualTo(2));
            Assert.That(tie.AffectedTargets, Is.EqualTo(new[] { new EntityId(2) }));
            Assert.That(Score(input).RestrictionDeltaPermille, Is.EqualTo(250));
        }

        [Test]
        public void ImmuneRecipientStillOccupiesItsShareOfTheDraw()
        {
            var seed = Input(1);
            var input = CombatCommandTestData.With(seed, profiles: seed.Profiles.Select(p =>
                p.Definition.Key == EntityKey.Unit_Akimbo
                    ? new CombatAttackProfile(ImpactBoltTests.CopySpec(p.Definition, behavior: new UnitBehaviorSpec(true, true, false, true)), p.Method)
                    : p).ToArray());
            var transition = Project(input, AttackAim.ForAll(), out var tie);
            Assert.That(tie.TiedCount, Is.EqualTo(2));
            Assert.That(tie.AffectedTargets, Is.Empty);
            var facts = Score(input);
            Assert.That(facts.RestrictionDeltaPermille, Is.Zero);
            Assert.That(facts.Gaps.HasFlag(CombatAssessmentGap.RandomOutcome), Is.False);
            Assert.That(CombatItemDirectDamageTests.Final(transition, input.ActorId.Value).Items.EquippedItemKey, Is.Null);
        }

        [TestCase(false, 500)]
        [TestCase(true, 0)]
        public void UniqueSurvivorUsesTheNormalStatusDelta(bool alreadyBound, int expected)
        {
            var input = Input(2);
            var units = input.Characters.Select(c => c.EntityId.Value switch
            {
                1 => CombatCommandTestData.With(alreadyBound ? c : Shield(c.WithStatusEffects(StatusEffectSet.Empty)),
                    position: new CellCoord(5, 2)),
                2 => CombatCommandTestData.With(c.WithStatusEffects(StatusEffectSet.Empty), hp: 1),
                _ => c
            }).ToArray();
            input = CombatCommandTestData.With(input, characters: units);
            var transition = Project(input, AttackAim.ForAll(), out var tie);
            Assert.That(tie.TiedCount, Is.Zero);
            Assert.That(transition.Events.OfType<CombatItemEvent>().Single().TargetId, Is.EqualTo(new EntityId(1)));
            Assert.That(CombatItemDirectDamageTests.Final(transition, 2).Health.IsDead, Is.True);
            Assert.That(transition.FinalState.ItemRandomState, Is.EqualTo(2u));
            Assert.That(Score(input).RestrictionDeltaPermille, Is.EqualTo(expected));
        }

        [Test]
        public void AcceptedGroundAttackWithoutContactKeepsTheRope()
        {
            var input = Input(2);
            var cannon = CategorySnapshot.CreateStateless(CategoryKey.Cannon);
            input = EnemyFollowupEstimateTests.ReplaceActor(input, unit => CombatCommandTestData.With(unit, category: cannon));
            input = CombatCommandTestData.With(input, profiles: input.Profiles.Select(p => p.Definition.Key == EntityKey.Unit_Demon
                ? new CombatAttackProfile(ImpactBoltTests.CopySpec(p.Definition, category: cannon.Key), Single()) : p).ToArray());
            var transition = Project(input, AttackAim.ForCell(new CellCoord(1, 2)), out var tie);
            Assert.That(tie.TiedCount, Is.Zero);
            Assert.That(transition.Events.OfType<CombatItemEvent>(), Is.Empty);
            Assert.That(transition.FinalState.ItemRandomState, Is.EqualTo(2u));
            Assert.That(CombatItemDirectDamageTests.Final(transition, input.ActorId.Value).Items.EquippedItemKey, Is.EqualTo(Rope.Key));
        }

        [Test]
        public void AssessmentPreviewStillAppliesSoupThroughOrdinarySettlement()
        {
            var input = Input(2, Soup);
            var transition = Project(input, AttackAim.ForAll(), out var tie);
            Assert.That(tie.TiedCount, Is.Zero);
            var occurrence = transition.Events.OfType<CombatItemEvent>().Single();
            Assert.That(occurrence.TargetId, Is.EqualTo(input.ActorId));
            Assert.That(occurrence.AppliedMagnitude, Is.Zero);
            Assert.That(transition.FinalState.ItemRandomState, Is.EqualTo(2u));
            Assert.That(CombatItemDirectDamageTests.Final(transition, input.ActorId.Value).Items.EquippedItemKey, Is.Null);
        }

        [Test]
        public void BudgetExhaustionKeepsTheCandidateWithoutRopeCredit()
        {
            var input = Input(2);
            var context = new EnemyDecisionContext(input, Settings);
            for (int i = 0; i < Settings.ActorPreviewLimit; i++) Assert.That(context.TryChargePreview(input.ActorId), Is.True);
            var facts = Score(input, context);
            Assert.That(facts.BudgetExhausted, Is.True);
            Assert.That(facts.Gaps, Is.Not.EqualTo(CombatAssessmentGap.None));
            Assert.That(facts.RestrictionDeltaPermille, Is.Zero);
        }

        [Test]
        public void ColdAndCachedDecisionScoresAgreeAcrossPartitionsAndStatusChanges()
        {
            var cache = new EnemyDecisionSideCache();
            var seed = Input(1);
            foreach (int partition in new[] { 1, 2, 31 })
            {
                var input = partition == 2
                    ? CombatCommandTestData.With(seed, state: seed.State.With(itemRandomState: 2u))
                    : seed;
                var changed = CombatCommandTestData.With(input, characters: input.Characters.Select(c =>
                    c.EntityId.Value == 2 ? Bind(c) : c).ToArray());
                foreach (var world in new[] { input, changed })
                {
                    var cold = Decide(world, partition, null);
                    Assert.That(Decide(world, partition, cache), Is.EqualTo(cold));
                    int forecastHits = cache.ForecastHits;
                    int threatHits = cache.ThreatHits;
                    var reused = Decide(world, partition, cache);
                    Assert.That(reused, Is.EqualTo(cold));
                    Assert.That(reused.score, Is.EqualTo(world == input ? 250 : 0));
                    Assert.That(cache.ForecastHits, Is.EqualTo(forecastHits + 1));
                    Assert.That(cache.ThreatHits, Is.EqualTo(threatHits + 1));
                }
            }
        }

        private static (EnemyDecision action, long score, int previews) Decide(CombatCommandInput input, int partition, EnemyDecisionSideCache cache)
        {
            var diagnostics = new EnemyDecisionDiagnostics(captureAlternatives: true);
            using var session = new EnemyDecisionSession(input, Rules, Settings, diagnostics, cache);
            EnemyUtilityDecisionTests.Drain(session, partition);
            var candidate = diagnostics.GetActorRecord(0).Candidates.Single(c => c.Action.Kind == EnemyDecisionKind.Attack);
            return (session.Decision, candidate.Terms.Attack, diagnostics.PreviewCalls);
        }

        private static EnemyScoreFacts Score(CombatCommandInput input, EnemyDecisionContext context = null)
        {
            Assert.That(CombatActionAssessment.TryAssess(input, EnemyDecision.Attack(input.ActorId, AttackAim.ForAll(), default),
                Rules, context ?? new EnemyDecisionContext(input, Settings), out var facts, out _), Is.True);
            return facts;
        }

        private static CombatCommandTransition Project(CombatCommandInput input, AttackAim aim, out RopeTieAssessment tie)
        {
            RopeTieAssessment summary = default;
            var attack = input.WithIntent(CombatCommandKind.Attack, aim, default, null, null);
            using var preview = CombatCommandCalculator.BeginPreview(attack, Rules, result => summary = result);
            while (!preview.IsComplete) preview.Step();
            var transition = preview.Transition;
            Assert.That(transition.Accepted, Is.True, transition.Reason);
            tie = summary;
            return transition;
        }

        private static CombatCommandInput AddThird(CombatCommandInput input, CellCoord cell)
        {
            var guardian = CombatCommandTestData.Character(3, EntityKey.Unit_Shielder, cell, Owner.Player);
            var units = input.Characters.Append(Shield(Bind(guardian))).ToArray();
            return CombatCommandTestData.With(TraitCombatFixtures.Characters(input, units),
                profiles: input.Profiles.Append(new CombatAttackProfile(CombatCommandTestData.Spec(guardian.CharacterKey, 1), Single())).ToArray());
        }

        private static CombatCommandInput Input(uint cursor, ItemDefinition item = null)
        {
            item ??= Rope;
            var seed = EnemyFollowupEstimateTests.World(actorCell: new CellCoord(3, 2),
                targetCell: new CellCoord(4, 2), range: 2);
            var main = seed.Characters.Single(c => c.Owner == Owner.Player);
            var actor = seed.Characters.Single(c => c.EntityId == seed.ActorId);
            var sub = CombatCommandTestData.Character(2, EntityKey.Unit_Akimbo, new CellCoord(3, 3), Owner.Player);
            var units = new[]
            {
                Shield(Bind(main)),
                Shield(sub),
                CombatItemDirectDamageTests.Equip(actor.With(actionUse: UnitActionUse.Moved), 100, item.Key)
            };
            var method = new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.All, TargetingSplash.None, 0);
            var profiles = new[]
            {
                seed.Profiles.Single(p => p.Definition.Key == main.CharacterKey),
                new CombatAttackProfile(CombatCommandTestData.Spec(sub.CharacterKey, 1), Single()),
                new CombatAttackProfile(seed.Profiles.Single(p => p.Definition.Key == actor.CharacterKey).Definition, method)
            };
            var input = CombatCommandTestData.With(TraitCombatFixtures.Characters(seed, units), profiles: profiles,
                state: seed.State.With(itemRandomState: cursor));
            return CombatItemDirectDamageTests.Items(input, new[] { item });
        }

        private static TargetingMethodSpec Single() =>
            new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.Single, TargetingSplash.None, 0);

        private static CharacterCombatFacts Bind(CharacterCombatFacts unit) =>
            unit.WithStatusEffects(AppliedStatusRules.Apply(unit.StatusEffects, new ActionRestrictionStatus(StatusEffectKey.Bind,
                new EffectOriginKey(EffectOwnerKind.Item, unit.EntityId.Value, 91, "Bind"), int.MaxValue)));

        private static CharacterCombatFacts Shield(CharacterCombatFacts unit) =>
            unit.WithStatusEffects(AppliedStatusRules.Apply(unit.StatusEffects, new ShieldStatus(
                new EffectOriginKey(EffectOwnerKind.Item, unit.EntityId.Value, 92, "Shield"), 100, true, 0)));
    }
}
