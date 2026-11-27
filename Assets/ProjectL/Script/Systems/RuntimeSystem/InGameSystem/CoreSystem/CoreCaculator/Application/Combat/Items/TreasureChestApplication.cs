using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Items;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Items
{
    internal sealed class TreasureChestApplication : IFactionTurnEndItemRule
    {
        public bool CanSettle(CharacterCombatFacts holder, Owner endedSide) => holder.Owner == endedSide;

        public void Settle(MovementProjection projection, CharacterCombatFacts holder, ItemDefinition definition)
        {
            var spec = (TreasureChestItemSpec)definition.Effect;
            int result = ItemTargetRandom.DrawWeightedIndex(projection.ItemRandomState, spec.Weights, spec.TotalWeight, out uint next);
            projection.ItemRandomState = next;

            var consumed = ItemCharacterChanges.WithItems(holder, new CharacterItemState(null, holder.Items.Effects));
            projection.MergeCharacter(new CharacterStateChange(holder, consumed));

            var origin = new EffectOriginKey(EffectOwnerKind.Item, holder.EntityId.Value, definition.Key,
                nameof(ItemEventStage.FactionTurnEnd));
            int maximum = holder.Health.MaxHealth;
            switch (result)
            {
                case 0:
                    int requested = (int)((long)maximum * spec.HealPercent / 100);
                    var recovered = CharacterSettlementCalculator.Recover(consumed, requested, out int actual);
                    var heal = CombatItemEvent.AtFactionTurnEnd(definition.Key, holder.EntityId, ItemActivationKind.Healing, actual);
                    projection.Events.Add(heal);
                    projection.MergeCharacter(new CharacterStateChange(consumed, recovered));
                    ItemCharacterChanges.RecordRecovery(projection.Damage, heal, consumed, recovered);
                    break;
                case 1:
                    Grant(new DefenseIncreaseStatus(origin, spec.DefenseBonus), ItemActivationKind.DefenseIncrease, spec.DefenseBonus);
                    break;
                case 2:
                    Grant(new BarrierChargeStatus(origin, spec.BarrierCharges), ItemActivationKind.BarrierGranted, spec.BarrierCharges);
                    break;
                case 3:
                    int damage = (int)((long)maximum * spec.SelfDamagePercent / 100);
                    var cause = new CombatDamageOrigin(holder.Anchor, null, projection.NextAttackGroup());
                    var outcome = projection.Damage.Apply(holder.EntityId, CombatDamageKind.ItemDamage, cause, damage,
                        heldDefenseGroups: damage > 0 ? projection.AttackGroups : null, effectOrigin: origin);
                    var loss = CombatItemEvent.AtFactionTurnEnd(definition.Key, holder.EntityId,
                        ItemActivationKind.SelfDamage, outcome.ActualHealthLoss, cause);
                    projection.Events.Add(loss);
                    projection.Damage.HealthClaims.Add(new CombatHealthClaim(CombatHealthClaimKind.ItemDamage, loss,
                        -1, -1, holder.EntityId, outcome.LossStep == null ? Array.Empty<CombatHealthStep>() : new[] { outcome.LossStep }));
                    break;
                case 4:
                    Grant(new DefenseOverrideStatus(origin, spec.DefenseOverride), ItemActivationKind.DefenseOverride, spec.DefenseOverride);
                    break;
                default:
                    throw new InvalidOperationException("보물 상자 결과를 찾을 수 없습니다.");
            }

            void Grant(AppliedStatus status, ItemActivationKind kind, int magnitude)
            {
                projection.ApplyStatus(holder.EntityId, status);
                projection.Events.Add(CombatItemEvent.AtFactionTurnEnd(definition.Key, holder.EntityId, kind, magnitude));
            }
        }
    }
}
