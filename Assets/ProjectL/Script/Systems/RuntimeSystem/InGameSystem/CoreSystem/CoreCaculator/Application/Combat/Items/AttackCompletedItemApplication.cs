using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items
{
    internal readonly struct RopeTieAssessment
    {
        internal int TiedCount { get; }
        internal int NewlyRestrictedCount { get; }
        internal IReadOnlyList<EntityId> AffectedTargets { get; }

        internal RopeTieAssessment(int tiedCount, int newlyRestrictedCount, IReadOnlyList<EntityId> affectedTargets)
        {
            TiedCount = tiedCount;
            NewlyRestrictedCount = newlyRestrictedCount;
            AffectedTargets = affectedTargets;
        }
    }

    internal static class AttackCompletedItemApplication
    {
        internal static IEnumerable<string> ApplySteps(CommandAttackPlan plan, CommandAttackProjection world, CommandAttackLedger ledger,
            MovementProjection arrival, Action<RopeTieAssessment> assessRopeTie = null)
        {
            var holder = world.Characters[plan.Actor.EntityId];
            var definition = CombatItemResolver.EquippedDefinition(plan.Input.ItemDefinitions, holder);
            if (definition == null) yield break;
            var contacts = ledger.ItemDirectHits;
            if (contacts.Count == 0) yield break;
            var recipients = contacts.Select(hit => hit.TargetId).Distinct().Select(id => world.Characters[id]).ToArray();
            ItemRuleDecision decision;
            if (assessRopeTie != null && definition.Effect is RopeItemSpec rope)
            {
                var targets = RopeItemRule.ClosestTargets(holder, plan.Actor.Anchor.Value, contacts, recipients);
                if (targets.Length == 0) yield break;
                if (targets.Length > 1)
                {
                    var bind = RopeItemRule.CreateBind(definition, holder, rope);
                    var affected = new List<EntityId>();
                    int newlyRestricted = 0;
                    foreach (var id in targets)
                    {
                        var before = world.Characters[id];
                        var after = arrival.ProjectStatus(before, bind);
                        if (!ReferenceEquals(before, after))
                        {
                            affected.Add(id);
                            if (!CombatActionAdmission.IsMovementRestricted(before) && CombatActionAdmission.IsMovementRestricted(after))
                                newlyRestricted++;
                        }
                        yield return "AssessRopeTarget";
                    }
                    // 가능한 상태 변화만 반환하고, 투영에는 장착 해제만 반영합니다.
                    arrival.MergeCharacter(new CharacterStateChange(holder, ItemCharacterChanges.ConsumeEquippedItem(holder)));
                    assessRopeTie(new RopeTieAssessment(targets.Length, newlyRestricted, affected));
                    yield break;
                }
                decision = RopeItemRule.BindTarget(definition, holder, rope, targets[0], arrival.ItemRandomState);
            }
            else
                decision = CombatItemResolver.AfterAttack(definition, new ItemAttackContext(holder,
                    plan.Actor.Anchor.Value, contacts, recipients, arrival.ItemRandomState));
            if (!decision.Activated) yield break;
            arrival.ItemRandomState = decision.FinalRandomState ?? arrival.ItemRandomState;

            var target = world.Characters[decision.TargetId.Value];
            foreach (var change in ItemCharacterChanges.ApplyDecision(holder, target, decision, out _))
                arrival.MergeCharacter(change);
            if (decision.Restriction != null)
            {
                var restriction = decision.Restriction;
                bool applied = arrival.ApplyStatus(target.EntityId, restriction);
                bool retained = !applied && AppliedStatusRules.IsRestricted(target.StatusEffects, restriction.Key);
                ItemCharacterChanges.AppendDecisionEvent(world.Events, definition, holder.EntityId, decision,
                    ItemEventStage.AttackCompleted, null, applied ? restriction.RemainingAffectedSideTurnEnds : 0, duplicateEffect: retained);
                yield break;
            }

            var consumed = world.Characters[holder.EntityId];
            var recovered = CharacterSettlementCalculator.Recover(consumed, decision.HealAmount, out int actual);
            var occurrence = ItemCharacterChanges.AppendDecisionEvent(world.Events, definition, holder.EntityId, decision,
                ItemEventStage.AttackCompleted, null, actual);
            arrival.MergeCharacter(new CharacterStateChange(consumed, recovered));
            ItemCharacterChanges.RecordRecovery(world.Damage, occurrence, consumed, recovered);
        }
    }
}
