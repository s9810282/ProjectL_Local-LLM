using System;
using System.Linq;
using NUnit.Framework;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Tests.Core
{
    public sealed class TailBossContactEvidenceTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ReportCannotRelabelThePartOrIndexOfARealDamageOccurrence(bool replacePart)
        {
            var transition = PlayerSkillEvidenceTestData.Calculate();
            var occurrence = transition.Events.OfType<CombatPlayerSkillAttackEvent>().Single();
            var attack = occurrence.Attack;
            var hit = attack.Hits.Single();
            var contact = hit.Contacts.Single();
            var forged = new AttackHitContactSnapshot(replacePart ? contact.DeliveryIndex : contact.DeliveryIndex + 1,
                contact.OriginalTargetId, contact.Role, contact.AppliedSplashPercent, contact.Origin,
                replacePart ? AttackContactPart.Tail : AttackContactPart.Body, attack.AffectedCells.Take(1).ToArray());
            var row = new AttackHitResult(hit.TargetId, hit.TargetHealthBefore, hit.TargetHealthAfter,
                hit.Role, hit.AppliedSplashPercent, hit.HealthNormalizationLoss, hit.HealthRecovery, new[] { forged });
            var replacement = new CombatPlayerSkillAttackEvent(new PlayerSkillAttackResult(attack.ActorId,
                0, attack.AttackGroup, attack.AffectedCells, new[] { row }));
            var events = transition.Events.Select(e => ReferenceEquals(e, occurrence) ? replacement : e).ToArray();
            var original = transition.HealthClaims.Single(c => c.Kind == CombatHealthClaimKind.AttackHit);
            var scope = PlayerSkillEvidenceTestData.Scope(replacement, original.Scope.Steps);
            var claim = PlayerSkillEvidenceTestData.Claim(replacement, 0, hit.TargetId, original.Steps, scope);
            var skill = new PlayerSkillResult(transition.Input.State.PlayerSkill.Definition,
                PlayerSkillUpgradeKey.None, events, transition.PlayerSkill.UseSettlement);
            var invalid = PlayerSkillEvidenceTestData.Copy(transition, events: events, claims: new[] { claim }, skill: skill);
            Assert.Throws<InvalidOperationException>(() => CombatHealthEvidenceValidator.Validate(invalid));
        }
    }
}
