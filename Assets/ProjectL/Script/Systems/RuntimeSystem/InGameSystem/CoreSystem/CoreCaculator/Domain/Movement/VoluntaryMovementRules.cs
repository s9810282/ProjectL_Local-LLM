using System;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement
{
    internal static class VoluntaryMovementRules
    {
        /// <summary>자발 이동이 불가능하면 null을 반환합니다. 환경은 호출자가 적용할 관찰 범위로 전달합니다.</summary>
        internal static int? Allowance(CharacterCombatFacts actor, MovementEnvironmentFacts environment = null)
        {
            if (actor.Stats.MoveRange == 0) return null;
            int groundBonus = environment != null && actor.Anchor.HasValue
                ? GroundCompactionTraitRule.MovementBonusAt(actor.Anchor.Value, environment) : 0;
            return Allowance(CaptureInputs(actor), groundBonus);
        }

        internal static (int BaseRange, int RampageBonus, int Slow) CaptureInputs(CharacterCombatFacts actor) =>
            (actor.Stats.MoveRange, RampageTraitRule.MovementBonus(actor),
                actor.StatusEffects.Entries.OfType<MovementRangeDecreaseStatus>().SingleOrDefault()?.Magnitude ?? 0);

        internal static int? Allowance((int BaseRange, int RampageBonus, int Slow) inputs, int groundBonus)
        {
            if (inputs.BaseRange == 0) return null;
            int total = checked(inputs.BaseRange + inputs.RampageBonus + groundBonus);
            return Math.Max(0, total - inputs.Slow);
        }
    }
}
