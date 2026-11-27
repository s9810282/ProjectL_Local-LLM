using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class FumaroleSettlement
    {
        // 보호막 잔량은 대상마다 하나이며, 각 지급의 실제 지형 ID는 발동 사건에 남깁니다.
        internal static readonly EffectOriginKey ShieldOrigin = new(EffectOwnerKind.Terrain, 0, (int)StaticTerrainKind.Fumarole, "fumarole");

        internal static CombatCommandTransition Resolve(CombatCommandInput input, EntityId id, StaticTerrainFact terrain,
            IReadOnlyList<IMovementTileRule> rules)
        {
            var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId), new List<CombatEvent>(), rules: rules);
            var before = projection.Character(id);
            var rolls = terrain.EndOccupancy.FumaroleRolls;
            uint initial = input.State.EnvironmentProgress.RandomState;
            uint random = initial;
            int index = EnvironmentRandom.Choose(ref random, rolls.Count);
            projection.SetEnvironmentRandom(initial, random);

            int max = before.Health.MaxHealth;
            int cost = (int)Math.Min(before.Health.CurrentHealth, rolls[index].HpCost(max));
            long gain = rolls[index].ShieldGain(max);
            var loss = EnvironmentalHealthLoss.Apply(before, cost, projection.Events);
            var final = loss.Final;
            int grant = final.Health.IsDead ? 0 : checked((int)gain);
            if (grant > 0)
            {
                var granted = GrantShield(final, grant);
                CombatCommandEvents.TraitState(projection.Events, final, granted);
                final = granted;
            }
            var activation = new CombatFumaroleEvent(terrain, id, index, initial, random, before.Health, final.Health, loss.ActualLoss, grant);
            projection.Events.Insert(0, activation);
            loss.Record(projection.Damage.HealthExecutions, activation, terrain);
            final = WaterBucketApplication.DiscardAfterHealthLoss(input.ItemDefinitions, final, loss.ActualLoss, projection.Events);
            projection.MergeCharacter(new CharacterStateChange(before, final));
            return projection.Complete();
        }

        internal static CharacterCombatFacts GrantShield(CharacterCombatFacts survivor, int grant)
        {
            var previous = survivor.StatusEffects.Entries.OfType<ShieldStatus>().SingleOrDefault(s => s.Origin == ShieldOrigin);
            var shield = new ShieldStatus(ShieldOrigin, checked((previous?.RemainingBudget ?? 0) + grant), true, 0);
            return survivor.WithStatusEffects(AppliedStatusRules.Apply(survivor.StatusEffects, shield));
        }
    }
}
