using System;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;

namespace ProjectL.Tests.Core
{
    public sealed class PlayerSkillUpgradeChanceRulesTests
    {
        [TestCase(PlayerSkillUpgradeFailureReason.InvalidMain)]
        [TestCase(PlayerSkillUpgradeFailureReason.NoSkillConfigured)]
        [TestCase(PlayerSkillUpgradeFailureReason.AlreadyUpgraded)]
        public void MainRuleFailureWinsOverChance(PlayerSkillUpgradeFailureReason mainFailure)
        {
            Assert.That(PlayerSkillUpgradeChanceRules.Admission(mainFailure, PlayerSkillUpgradeChance.None), Is.EqualTo(mainFailure));
            Assert.That(PlayerSkillUpgradeChanceRules.Admission(mainFailure, PlayerSkillUpgradeChance.For(1)), Is.EqualTo(mainFailure));
        }

        [Test]
        public void ValidMainNeedsAChance()
        {
            Assert.That(PlayerSkillUpgradeChanceRules.Admission(PlayerSkillUpgradeFailureReason.None, PlayerSkillUpgradeChance.None),
                Is.EqualTo(PlayerSkillUpgradeFailureReason.NoUpgradeChance));
            Assert.That(PlayerSkillUpgradeChanceRules.Admission(PlayerSkillUpgradeFailureReason.None, PlayerSkillUpgradeChance.For(2)),
                Is.EqualTo(PlayerSkillUpgradeFailureReason.None));
        }

        [TestCase(PlayerSkillUpgradeFailureReason.NoUpgradeChance, true)]
        [TestCase(PlayerSkillUpgradeFailureReason.None, false)]
        [TestCase(PlayerSkillUpgradeFailureReason.AlreadyUpgraded, false)]
        [TestCase(PlayerSkillUpgradeFailureReason.NoSkillConfigured, false)]
        [TestCase(PlayerSkillUpgradeFailureReason.InvalidMain, false)]
        [TestCase(PlayerSkillUpgradeFailureReason.InBattle, false)]
        [TestCase(PlayerSkillUpgradeFailureReason.NoActiveRun, false)]
        [TestCase(PlayerSkillUpgradeFailureReason.SourceChanged, false)]
        public void GrantOnlyWhenTheChanceIsTheOnlyMissingThing(PlayerSkillUpgradeFailureReason availability, bool expected)
            => Assert.That(PlayerSkillUpgradeChanceRules.ShouldGrant(availability), Is.EqualTo(expected));

        [Test]
        public void ChanceIsAValueWithAnEmptyDefault()
        {
            Assert.That(default(PlayerSkillUpgradeChance).IsEmpty, Is.True);
            Assert.That(PlayerSkillUpgradeChance.None, Is.EqualTo(default(PlayerSkillUpgradeChance)));
            Assert.That(PlayerSkillUpgradeChance.For(1), Is.EqualTo(PlayerSkillUpgradeChance.For(1)));
            Assert.That(PlayerSkillUpgradeChance.For(1) != PlayerSkillUpgradeChance.For(2), Is.True);
            Assert.That(PlayerSkillUpgradeChance.For(3).SourceChapterKey, Is.EqualTo(3));
            Assert.That(PlayerSkillUpgradeChance.For(3).IsEmpty, Is.False);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void ChanceNeedsARealChapter(int chapterKey)
            => Assert.Throws<ArgumentOutOfRangeException>(() => PlayerSkillUpgradeChance.For(chapterKey));
    }
}
