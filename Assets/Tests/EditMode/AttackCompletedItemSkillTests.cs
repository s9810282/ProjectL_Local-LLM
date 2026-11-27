using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Tests.Core
{
    public sealed class AttackCompletedItemSkillTests
    {
        private const int Rope = 3;
        private const int Soup = 5;

        [Test]
        public void MagicBulletBindsItsSurvivingContactInForecastAndExecution()
        {
            var enemy = PowderBlossomFixture.Enemy(2, 4, 3, 100);
            var input = WithItem(MagicBulletTestData.Input(new[] { new CellCoord(5, 3), new CellCoord(5, 4) },
                targets: new[] { enemy }, attack: 20), Rope, new RopeItemSpec(1));
            var first = PlayerSkillForecastTests.Query(input);
            var repeat = PlayerSkillForecastTests.Query(input);
            Assert.That(first.CanUse, Is.True);
            Assert.That(repeat.Prediction.Events.OfType<CombatItemEvent>().Single().TargetId, Is.EqualTo(enemy.EntityId));
            Assert.That(first.Prediction.Events.OfType<CombatItemEvent>().Single().TargetId, Is.EqualTo(enemy.EntityId));
            Assert.That(input.Characters.Single(c => c.EntityId == input.ActorId).Items.EquippedItemKey, Is.EqualTo(Rope));

            var result = PowderBlossomFixture.Calculate(input);
            Assert.That(result.Events.OfType<CombatItemEvent>().Single().TargetId, Is.EqualTo(enemy.EntityId));
            Assert.That(CombatItemDirectDamageTests.Final(result, 2).StatusEffects.Entries.Any(s => s.Key == StatusEffectKey.Bind), Is.True);
        }

        [Test]
        public void MagicBulletSoupRoundsOnceAfterTwoLethalContacts()
        {
            var input = WithItem(MagicBulletTestData.Input(new[] { new CellCoord(5, 3), new CellCoord(5, 4) },
                targets: new[] { PowderBlossomFixture.Enemy(2, 4, 3, 7), PowderBlossomFixture.Enemy(3, 5, 4, 5) },
                attack: 20), Soup, new SoupItemSpec(25), 60);
            var result = PowderBlossomFixture.Calculate(input);
            Assert.That(CombatItemDirectDamageTests.Final(result, 2).Health.CurrentHealth, Is.Zero);
            Assert.That(CombatItemDirectDamageTests.Final(result, 3).Health.CurrentHealth, Is.Zero);
            var activation = result.Events.OfType<CombatItemEvent>().Single();
            Assert.That(activation.Consumed, Is.True);
            Assert.That(activation.AppliedMagnitude, Is.EqualTo(3));
            Assert.That(CombatItemDirectDamageTests.Final(result, input.ActorId.Value).Health.CurrentHealth, Is.EqualTo(63));
        }

        [Test]
        public void AreaRopeUsesTheClosestCoveredCellAcrossMultiCellRecipients()
        {
            var seed = CombatCommandTestData.Input();
            var anchor = new CellCoord(2, 4);
            var shape = (from y in Enumerable.Range(0, 3) from x in Enumerable.Range(0, 3) select new CellCoord(x, y)).ToArray();
            var boss = CombatCommandTestData.Character(2, EntityKey.Unit_CactusCannon, anchor, Owner.Enemy)
                .WithPlacement(CharacterRuntimeArea.Field, null, anchor, Rotation4.R0, shape.Select(c => anchor + c).ToArray());
            var definition = new UnitSpec(boss.CharacterKey, UnitRole.Regular, 3, 3, shape, 100, MoveMethod.LiftAndPlace,
                0, CategoryKey.Main, 0, 0, 1, System.Array.Empty<TraitSpec>(), UnitOwnerEligibility.EnemyOnly,
                behavior: new UnitBehaviorSpec(false, false, true, true));
            var profiles = seed.Profiles.Append(new CombatAttackProfile(definition, UnitSpecTestFactory.DefaultMethod())).ToArray();
            var battle = new CombatBattleFacts(8, 42, 2, 0, System.Array.Empty<CharacterInstanceId>(), 0,
                tailBossPatternSpec: new TailBossPatternSpec(10, 5, 8, 6, 2, new[] { 80 }, System.Array.Empty<int>(), false, 4, 1));
            var state = new CombatCommandState(8, 8, seed.State.Phase, seed.State.Structures, seed.State.Turn,
                objective: BattleObjective.DesignatedBoss(boss.EntityId), tailBossPattern: new TailBossPatternState(boss.EntityId));
            // (4,3)의 주 대상은 죽는다. 생존한 3번의 (4,2)와 보스의 (4,4)는 공격자 (1,3)에서 제곱 거리 10이고, 보스의 (3,4)는 5다.
            var characters = seed.Characters.Select(c => c.EntityId.Value switch
            {
                2 => boss,
                3 => CombatCommandTestData.With(c, position: new CellCoord(4, 2)),
                4 => CombatCommandTestData.With(c, hp: 1, position: new CellCoord(4, 3)),
                _ => c
            }).ToArray();
            var input = WithItem(new CombatCommandInput(seed.Number, seed.Kind, seed.ActorId, seed.Aim, state,
                characters, profiles, seed.Main, seed.Owned, seed.SoulCounts, seed.Souls, seed.Artifacts,
                battle: battle, battleInstanceId: 1, expectedBattleInstanceId: 1, expectedControllerTurnSequence: 1),
                Rope, new RopeItemSpec(1));
            var result = TraitCombatFixtures.Attack(input);
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(result.Events.OfType<CombatItemEvent>().Single().TargetId, Is.EqualTo(boss.EntityId));
            Assert.That(result.FinalState.ItemRandomState, Is.EqualTo(input.State.ItemRandomState));
        }

        [Test]
        public void BloomSpendsRopeOnTheSurvivorOfTheSecondOccurrence()
        {
            var input = WithItem(PowderBlossomFixture.Input(PlayerSkillUpgradeKey.Bloom, enemies: new[]
            {
                PowderBlossomFixture.Enemy(2, 4, 3, 5), PowderBlossomFixture.Enemy(3, 5, 3, 100)
            }), Rope, new RopeItemSpec(1));
            var result = PowderBlossomFixture.Calculate(input);
            var attacks = result.Events.OfType<CombatPlayerSkillAttackEvent>().ToArray();
            Assert.That(attacks.Length, Is.EqualTo(2));
            Assert.That(attacks[0].Attack.Hits.Single().TargetId.Value, Is.EqualTo(2));
            Assert.That(attacks[1].Attack.Hits.Single().TargetId.Value, Is.EqualTo(3));
            var item = result.Events.OfType<CombatItemEvent>().Single();
            Assert.That(item.TargetId, Is.EqualTo(new EntityId(3)));
            Assert.That(result.Events.SkipWhile(e => e != attacks[1]), Does.Contain(item));
        }

        [Test]
        public void BloomSoupUsesOnlyFirstOccurrenceLossAndIncludesTheKillingHit()
        {
            var input = WithItem(PowderBlossomFixture.Input(PlayerSkillUpgradeKey.Bloom, enemies: new[]
            {
                PowderBlossomFixture.Enemy(2, 4, 3, 7), PowderBlossomFixture.Enemy(3, 5, 3, 100)
            }), Soup, new SoupItemSpec(25), 60);
            var result = PowderBlossomFixture.Calculate(input);
            Assert.That(PowderBlossomFixture.Attacks(result).Length, Is.EqualTo(2));
            Assert.That(result.Events.OfType<CombatItemEvent>().Single().AppliedMagnitude, Is.EqualTo(1));
            Assert.That(CombatItemDirectDamageTests.Final(result, input.ActorId.Value).Health.CurrentHealth, Is.EqualTo(61));
        }

        [TestCase(CombatDamageKind.OrdinaryAttack)]
        [TestCase(CombatDamageKind.PlayerSkillAttack)]
        public void SacrificeAssignsTheContactPositionAndLossToTheGuardian(CombatDamageKind kind)
        {
            var input = WithItem(SacrificeTraitTests.Input(), Soup, new SoupItemSpec(25), 50);
            var work = PlayerSkillAttackTestData.Prepare(input, kind);
            AttackDeliveryExecutor.Execute(work.Plan, work.World, work.Ledger, new HashSet<EntityId>());
            var contact = work.Ledger.ItemDirectHits.Single();
            Assert.That(contact.TargetId.Value, Is.EqualTo(5));
            Assert.That(contact.AnchorAtDelivery, Is.EqualTo(new CellCoord(3, 4)));
            Assert.That(contact.ActualHealthLoss, Is.EqualTo(20));
            Assert.That(work.World.Characters[input.ActorId].Health.CurrentHealth, Is.EqualTo(55));
        }

        [Test]
        public void RopeIgnoresReportOnlySplashWhenThePrimaryTargetDies()
        {
            var method = new TargetingMethodSpec(TargetingShape.RadialSquare, TargetingChoiceMode.Single,
                TargetingSplash.Radial, 0);
            var input = CombatCommandTestData.Input(method);
            var primary = input.Characters.Single(c => c.EntityId.Value == 2);
            input = CombatCommandTestData.With(input, input.Characters.Select(c => c == primary
                ? c.WithHealth(new HealthStateSnapshot(7, 100)) : c).ToArray());
            var result = TraitCombatFixtures.Attack(WithItem(input, Rope, new RopeItemSpec(1)));
            Assert.That(result.Accepted, Is.True, result.Reason);
            Assert.That(CombatItemDirectDamageTests.Final(result, 2).Health.IsDead, Is.True);
            Assert.That(CombatItemDirectDamageTests.Final(result, 3).Health.CurrentHealth, Is.EqualTo(100));
            Assert.That(CombatItemDirectDamageTests.Final(result, input.ActorId.Value).Items.EquippedItemKey, Is.EqualTo(Rope));
            Assert.That(result.Events.OfType<CombatItemEvent>(), Is.Empty);
        }

        [Test]
        public void FinishingShotSuppliesActualHpLossEvenWhenItBypassesNumericDamage()
        {
            var input = TraitCombatFixtures.Equip(CombatItemDirectDamageTests.Input(100, 15, null),
                EntityKey.Unit_Akimbo, new FinishingShotTraitSpec(20));
            var result = TraitCombatFixtures.Attack(WithItem(input, Soup, new SoupItemSpec(25), 50));
            Assert.That(result.Accepted, Is.True, result.Reason);
            var death = result.Events.OfType<CombatCharacterEvent>().Single(e => e.Kind == CombatEventKind.Died);
            Assert.That(death.DamageCause, Is.EqualTo(CombatDamageCause.InstantDefeat));
            Assert.That(result.Events.OfType<CombatItemEvent>().Single().AppliedMagnitude, Is.EqualTo(3));
            Assert.That(CombatItemDirectDamageTests.Final(result, input.ActorId.Value).Health.CurrentHealth, Is.EqualTo(53));
            CombatHealthEvidenceValidator.Validate(result);
        }

        [TestCase(CombatDamageKind.ReactionAttack)]
        [TestCase(CombatDamageKind.ExtraAttack)]
        public void DerivedAttacksPreserveTheAttackersSoup(CombatDamageKind kind)
        {
            var input = WithItem(CombatItemDirectDamageTests.Input(20, 100, null), Soup, new SoupItemSpec(25), 50);
            var work = PlayerSkillAttackTestData.Prepare(input, kind);
            AttackDeliveryExecutor.Execute(work.Plan, work.World, work.Ledger, new HashSet<EntityId>());
            Assert.That(work.World.Characters[new EntityId(2)].Health.CurrentHealth, Is.EqualTo(80));
            Assert.That(work.World.Characters[input.ActorId].Health.CurrentHealth, Is.EqualTo(50));
            Assert.That(work.World.Characters[input.ActorId].Items.EquippedItemKey, Is.EqualTo(Soup));
            Assert.That(work.World.Events.OfType<CombatItemEvent>(), Is.Empty);
        }

        private static CombatCommandInput WithItem(CombatCommandInput input, int key, ItemEffectSpec effect, int hp = 100)
        {
            var actor = input.Characters.Single(c => c.EntityId == input.ActorId);
            var characters = input.Characters.Select(c => c.EntityId == actor.EntityId
                ? CombatItemDirectDamageTests.Equip(c, hp, key) : c).ToArray();
            return new CombatCommandInput(input.Number, input.Kind, input.ActorId, input.Aim, input.State,
                characters, input.Profiles, actor.OwnedId == input.MainId ? input.Main.WithCurrentHealth(hp) : input.Main,
                input.Owned, input.SoulCounts, input.Souls, input.Artifacts, battle: input.Battle, processingKind: input.ProcessingKind,
                battleInstanceId: input.BattleInstanceId, environmentBindings: input.EnvironmentBindings,
                obstacleContents: input.ObstacleContents, itemDefinitions: new[] { new ItemDefinition(key, effect) },
                membership: input.Membership, expectedBattleInstanceId: input.ExpectedBattleInstanceId,
                expectedControllerTurnSequence: input.ExpectedControllerTurnSequence,
                playerSkillRequest: input.PlayerSkillRequest, playerSkillSource: input.PlayerSkillSource);
        }
    }
}
