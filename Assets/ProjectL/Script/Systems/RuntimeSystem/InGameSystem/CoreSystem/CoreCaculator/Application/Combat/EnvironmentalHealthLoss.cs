using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>보호막을 우회한 실제 손실과 재구성 회복을 각각 해당 체력 근거에 연결합니다.</summary>
    internal readonly struct EnvironmentalHealthLoss
    {
        internal CharacterCombatFacts Final { get; }
        internal int ActualLoss { get; }
        private readonly HealthStateSnapshot _depleted;
        private readonly CombatCharacterEvent _health;

        private EnvironmentalHealthLoss(CharacterCombatFacts final, int actualLoss,
            HealthStateSnapshot depleted, CombatCharacterEvent health)
        {
            Final = final;
            ActualLoss = actualLoss;
            _depleted = depleted;
            _health = health;
        }

        internal static EnvironmentalHealthLoss Apply(CharacterCombatFacts before, int cost, List<CombatEvent> events)
        {
            if (cost == 0) return new EnvironmentalHealthLoss(before, 0, before.Health, null);
            var final = Project(before, cost, out var depleted, out bool reconstruct);

            CombatCharacterEvent health;
            if (reconstruct)
            {
                health = new CombatCharacterEvent(CombatEventKind.Reconstructed, before, final);
                events.Add(health);
                CombatCommandEvents.Trait(events, before.EntityId, TraitKey.Reconstruction,
                    TraitActivationKind.ReconstructionStarted, before.Health.CurrentHealth, new[] { before.EntityId });
            }
            else health = CombatCommandEvents.Health(events, before, final);
            return new EnvironmentalHealthLoss(final, before.Health.CurrentHealth - depleted.CurrentHealth, depleted, health);
        }

        internal static CharacterCombatFacts Project(CharacterCombatFacts before, int cost,
            out HealthStateSnapshot depleted, out bool reconstruct)
        {
            var hurt = cost == 0 ? before : CombatCommandCalculator.Hurt(before, cost);
            depleted = hurt.Health;
            reconstruct = depleted.IsDead && ReconstructionTraitRule.CanTrigger(before);
            var final = reconstruct ? ReconstructionTraitRule.Trigger(before) : hurt;
            return cost == 0 || final.Health.IsDead ? final :
                final.WithPlacement(final.Area, final.ReserveSlotIndex, final.Anchor, final.Rotation, before.OccupiedCells);
        }

        internal void Record(List<CombatHealthExecution> executions, CombatEvent context, MovementTileFact terrain = null)
        {
            if (_health == null) return;
            var source = new CombatHealthSource(CombatHealthOperationKind.Environment, contextEvent: context,
                damageCause: CombatDamageCause.NumericDamage, environmentSource: terrain);
            if (_health.Kind == CombatEventKind.Reconstructed)
                executions.Add(new CombatHealthExecution(CombatHealthRecording.Reconstruction(_health, _depleted, source, ActualLoss), new[] { _health }));
            else
                CombatHealthRecording.Add(executions, Final.EntityId, _health.Expected.Health, _depleted, source, _health, loss: ActualLoss);
        }
    }
}
