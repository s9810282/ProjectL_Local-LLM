using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossAttackCommandTests
    {
        private static readonly CellCoord Tail = new(3, 3);

        [TestCase(100, 0, 66, 2)]
        [TestCase(100, 12, 78, 2)]
        [TestCase(15, 0, 0, 1)]
        public void TailPrimaryAndBodySplashSettleOnOneOwner(int health, int shield, int after, int deliveries)
        {
            var input = Exposed(health, shield);
            var rules = Array.Empty<IMovementTileRule>();
            var preview = CombatCommandCalculator.Preview(input, rules, out _);
            var transition = CombatCommandCalculator.Calculate(input, rules);

            Assert.That(transition.Accepted, Is.True, transition.Reason);
            var hit = transition.Attack.Value.Hits.ToArray().Single();
            var prediction = preview.Targets.ToArray().Single(t => t.IsDirectHit);
            Assert.That(hit.TargetHealthAfter, Is.EqualTo(after));
            Assert.That(prediction.TargetHealthAfter, Is.EqualTo(after));
            Assert.That(hit.Contacts.Count, Is.EqualTo(deliveries));
            Assert.That(prediction.Contacts.Select(c => c.Part), Is.EqualTo(hit.Contacts.Select(c => c.Part)));
            Assert.That(hit.Contacts[0].Part, Is.EqualTo(AttackContactPart.Tail));
            Assert.That(hit.Contacts[0].Role, Is.EqualTo(AttackTargetRole.Primary));
            Assert.That(prediction.TargetOccupiedCells.ToArray(), Is.EquivalentTo(
                hit.Contacts.SelectMany(c => c.Cells).Distinct()));
            if (deliveries == 2)
            {
                Assert.That(hit.Contacts[1].Part, Is.EqualTo(AttackContactPart.Body));
                Assert.That(hit.Contacts[1].Role, Is.EqualTo(AttackTargetRole.Additional));
            }
            Assert.That(transition.Events.OfType<CombatOutcomeEvent>().Count(), Is.EqualTo(after == 0 ? 1 : 0));
            Assert.DoesNotThrow(() => CombatChangeEvidenceReader.ReadAll(transition));
        }

        [Test]
        public void PublishedAttackCannotSubstituteContactsFromASecondCalculation()
        {
            var input = Exposed(100, 0);
            var rules = Array.Empty<IMovementTileRule>();
            var result = CombatCommandCalculator.Calculate(input, rules);
            var other = CombatCommandCalculator.Calculate(input, rules);
            var forged = new CombatCommandTransition(input, true, result.Reason, result.Characters, result.Field,
                result.FinalState, result.Outcome, other.Attack, result.ConsumedSoulIds, result.Completion,
                result.Movement, result.Events, result.PathMovement, result.EnvironmentBindings, result.BlockedContacts,
                result.InventoryChange, result.RewardChange, result.RewardSettlement, result.ActionUseSettlement,
                result.UndoMovement, result.MovementEffectUses, result.HealthExecutions, result.HealthClaims);
            Assert.Throws<InvalidOperationException>(() => CombatChangeEvidenceReader.ReadAll(forged));
        }

        [Test]
        public void InstantDefeatCannotLoseTheTailContactThatCausedTheKill()
        {
            var input = TraitCombatFixtures.Equip(Exposed(1, 0), EntityKey.Unit_Akimbo, new FinishingShotTraitSpec(50));
            var result = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            var attack = result.Attack.Value;
            var hit = attack.Hits.ToArray().Single();
            Assert.That(hit.Contacts.Single().Part, Is.EqualTo(AttackContactPart.Tail));
            Assert.That(result.HealthExecutions.SelectMany(e => e.Steps)
                .Any(s => s.RecipientId == hit.TargetId && s.Source.DamageCause == CombatDamageCause.InstantDefeat), Is.True);
            var stripped = new AttackHitResult(hit.TargetId, hit.TargetHealthBefore, hit.TargetHealthAfter,
                hit.Role, hit.AppliedSplashPercent, hit.HealthNormalizationLoss, hit.HealthRecovery,
                Array.Empty<AttackHitContactSnapshot>());
            var summary = AttackResult.FromFacts(attack.AttackerId, attack.PrimaryTargetId, attack.AttackDirection,
                attack.ActionUseSettlement, attack.AffectedCells.ToArray(), new[] { stripped },
                new AttackCellSelection(attack.PrimaryCell, attack.DesignatedCells.ToArray(), attack.AdditionalCells.ToArray()),
                traitActivations: attack.TraitActivations.ToArray(), attackGroup: attack.AttackGroup,
                primaryPart: attack.OriginalPrimaryPart);
            var replacement = new CombatAttackEvent(summary);
            var events = result.Events.Select(e => e is CombatAttackEvent ? replacement : e).ToArray();
            var prior = result.HealthClaims.Single(c => c.Kind == CombatHealthClaimKind.AttackHit);
            var scope = PlayerSkillEvidenceTestData.Scope(replacement, prior.Scope.Steps);
            var claim = PlayerSkillEvidenceTestData.Claim(replacement, 0, hit.TargetId, prior.Steps, scope);
            var invalid = new CombatCommandTransition(input, true, result.Reason, result.Characters, result.Field,
                result.FinalState, result.Outcome, summary, result.ConsumedSoulIds, result.Completion, result.Movement,
                events, result.PathMovement, result.EnvironmentBindings, result.BlockedContacts, result.InventoryChange,
                result.RewardChange, result.RewardSettlement, result.ActionUseSettlement, result.UndoMovement,
                result.MovementEffectUses, result.HealthExecutions, new[] { claim });
            Assert.Throws<InvalidOperationException>(() => CombatHealthEvidenceValidator.Validate(invalid));
        }

        [Test]
        public void BodySplashKillingTheOwnerAfterATailHitAwardsOneKill()
        {
            var input = Exposed(25, 0, rewards: true);
            var result = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.Attack.Value.Hits.ToArray().Single().Contacts.Count, Is.EqualTo(2));
            Assert.That(result.RewardSettlement.KillCount, Is.EqualTo(1));
            Assert.That(result.RewardSettlement.KillGold, Is.EqualTo(7));
            Assert.That(result.FinalState.Rewards.KillGoldEarned, Is.EqualTo(7));
        }

        [TestCase(AttackContactPart.Body)]
        [TestCase(AttackContactPart.Tail)]
        public void PatternObservationCancelsExposureAfterEitherPartKillsTheOwner(AttackContactPart part)
        {
            var aim = AttackAim.ForCell(part == AttackContactPart.Tail ? Tail : new CellCoord(4, 3));
            var input = CombatCommandTestData.FreshCommand(Exposed(1, 0), CombatCommandKind.Attack, aim: aim);
            var settled = CombatCommandCalculator.Calculate(input, Array.Empty<IMovementTileRule>());
            Assert.That(settled.Attack.Value.Hits.ToArray().Single().Contacts.Single().Part, Is.EqualTo(part));
            Assert.That(settled.Outcome.IsStageEnded, Is.True);

            Assert.That(settled.FinalState.TailBossPattern.Phase, Is.EqualTo(TailBossPatternPhase.Finished));
            Assert.That(settled.FinalState.TailBossPattern.LockedCenter, Is.Null);
            Assert.That(settled.FinalState.TailBossPattern.PendingSweep, Is.False);
        }

        private static CombatCommandInput Exposed(int health, int shield, bool rewards = false)
        {
            var seed = CombatCommandTestData.Input(aim: AttackAim.ForCell(Tail), empty: true);
            var anchor = new CellCoord(4, 2);
            var local = (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3) select new CellCoord(x, y)).ToArray();
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_Demon, anchor, Owner.Enemy)
                .WithPlacement(CharacterRuntimeArea.Field, null, anchor, Rotation4.R0, local.Select(c => anchor + c).ToArray())
                .WithHealth(new HealthStateSnapshot(health, 100));
            if (shield > 0)
                boss = boss.WithStatusEffects(new StatusEffectSet(new[] {
                    new ShieldStatus(new EffectOriginKey(EffectOwnerKind.Item, 2, 99, "shield"), shield, true, 0, Owner.Enemy) }));
            var definition = new UnitSpec(boss.CharacterKey, UnitRole.Regular, 3, 3, local, 100, MoveMethod.LiftAndPlace,
                1, CategoryKey.Main, 0, 0, 0, Array.Empty<TraitSpec>(), UnitOwnerEligibility.EnemyOnly,
                behavior: new UnitBehaviorSpec(false, false, true, true),
                killReward: rewards ? new UnitKillRewardSpec(7, 0) : UnitKillRewardSpec.Excluded);
            var profiles = seed.Profiles.Select(p => p.Definition.Key == boss.CharacterKey ?
                new CombatAttackProfile(definition, p.Method) : p).ToArray();
            var state = new CombatCommandState(8, 8, seed.State.Phase, seed.State.Structures, seed.State.Turn,
                objective: BattleObjective.DesignatedBoss(boss.EntityId), tailBossPattern:
                new TailBossPatternState(boss.EntityId, TailBossPatternPhase.Exposed, Tail));
            var spec = new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80 }, Array.Empty<int>(), false, 4, 1);
            var battle = new CombatBattleFacts(8, 42, 2, 0, Array.Empty<CharacterInstanceId>(), 0,
                progression: rewards ? new LevelProgressionSpec(150, 100, 3, 1, 1) : default, tailBossPatternSpec: spec);
            return new CombatCommandInput(seed.Number, seed.Kind, seed.ActorId, seed.Aim, state,
                seed.Characters.Append(boss).ToArray(), profiles, seed.Main, seed.Owned, seed.SoulCounts, seed.Souls,
                seed.Artifacts, battle: battle, battleInstanceId: 1, expectedBattleInstanceId: 1,
                expectedControllerTurnSequence: state.Turn.ControllerTurnSequence, goldBalance: 0, fameBalance: 0);
        }
    }
}
