using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items
{
    internal interface IFactionTurnEndItemRule : IItemRule
    {
        bool CanSettle(CharacterCombatFacts holder, Owner endedSide);
        void Settle(MovementProjection projection, CharacterCombatFacts holder, ItemDefinition definition);
    }

    internal static class FactionTurnEndItems
    {
        private static readonly ItemRuleRegistry Rules = ItemRuleRegistry.CreateDefault();

        internal static CombatCommandTransition TrySettle(CombatCommandInput input, EntityId id, Owner endedSide,
            IReadOnlyList<IMovementTileRule> movementRules)
        {
            var holder = input.Characters.Single(c => c.EntityId == id);
            if (holder.Health.IsDead || holder.Area != CharacterRuntimeArea.Field)
                return null;
            var definition = CombatItemResolver.EquippedDefinition(input.ItemDefinitions, holder);
            if (definition == null || Rules.GetRequired(definition.Effect) is not IFactionTurnEndItemRule rule ||
                !rule.CanSettle(holder, endedSide))
                return null;

            var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId),
                new List<CombatEvent>(), rules: movementRules);
            rule.Settle(projection, holder, definition);
            return projection.Complete();
        }
    }
}
