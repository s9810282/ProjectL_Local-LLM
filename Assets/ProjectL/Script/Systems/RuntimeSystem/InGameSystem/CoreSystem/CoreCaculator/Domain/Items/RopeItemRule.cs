using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items
{
    public sealed class RopeItemRule : IItemAttackCompletedRule
    {
        private static readonly HostilityPolicy Hostility = new HostilityPolicy();

        public ItemRuleDecision Evaluate(ItemDefinition definition, ItemAttackContext context)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (!(definition.Effect is RopeItemSpec spec))
                throw new InvalidOperationException("밧줄 규칙과 효과 명세가 일치해야 합니다.");
            var holder = context.Holder;
            if (holder.Items.EquippedItemKey != definition.Key)
                return ItemRuleDecision.NoActivation(context.RandomState);

            var targets = ClosestTargets(holder, context.AttackerAnchorAtDelivery, context.DirectHits, context.FinalCharacters);
            if (targets.Length == 0) return ItemRuleDecision.NoActivation(context.RandomState);
            int selected = ItemTargetRandom.NextIndex(context.RandomState, targets.Length, out uint finalState);
            return BindTarget(definition, holder, spec, targets[selected], finalState);
        }

        internal static EntityId[] ClosestTargets(CharacterCombatFacts holder, CellCoord attackerAnchor,
            IReadOnlyList<ItemAttackCandidate> directHits, IReadOnlyList<CharacterCombatFacts> finalCharacters)
        {
            if (holder.Health.IsDead) return Array.Empty<EntityId>();
            var livingEnemies = finalCharacters.Where(c => !c.Health.IsDead &&
                Hostility.AreHostile(holder.Owner, c.Owner)).Select(c => c.EntityId).ToHashSet();
            var candidates = directHits.Where(c => livingEnemies.Contains(c.TargetId))
                .GroupBy(c => c.TargetId)
                .Select(g => (TargetId: g.Key, Distance: g.Min(hit => attackerAnchor.SquaredDistanceTo(hit.AnchorAtDelivery))))
                .ToArray();
            if (candidates.Length == 0) return Array.Empty<EntityId>();
            var nearest = candidates.Min(c => c.Distance);
            return candidates.Where(c => c.Distance == nearest).Select(c => c.TargetId).OrderBy(id => id).ToArray();
        }

        internal static ItemRuleDecision BindTarget(ItemDefinition definition, CharacterCombatFacts holder, RopeItemSpec spec,
            EntityId targetId, uint randomState) =>
            new ItemRuleDecision(true, true, targetId, finalRandomState: randomState, restriction: CreateBind(definition, holder, spec));

        internal static ActionRestrictionStatus CreateBind(ItemDefinition definition, CharacterCombatFacts holder, RopeItemSpec spec)
        {
            var origin = new EffectOriginKey(EffectOwnerKind.Item, holder.EntityId.Value, definition.Key,
                nameof(ItemEventStage.AttackCompleted));
            return new ActionRestrictionStatus(StatusEffectKey.Bind, origin, spec.BindTurns);
        }
    }
}
