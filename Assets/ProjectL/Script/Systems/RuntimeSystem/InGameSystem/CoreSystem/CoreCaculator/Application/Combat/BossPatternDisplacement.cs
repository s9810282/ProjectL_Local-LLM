using System.Linq;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class BossPatternDisplacement
    {
        internal static EntityId? PushDown(MovementProjection projection, CharacterCombatFacts victim, int distance,
            CombatMovementCause cause, IReadOnlyList<IMovementTileRule> rules)
        {
            if (distance == 0) return null;
            if (KnockbackImmunityCheck.IsImmune(projection.Input, victim, out bool steadfast))
            {
                if (steadfast)
                    CombatCommandEvents.Trait(projection.Events, victim.EntityId, TraitKey.SteadfastWill,
                        TraitActivationKind.KnockbackPrevented, 1, new[] { victim.EntityId }, victim.OccupiedCells);
                return null;
            }
            var request = new ForcedMovementRequest(victim.EntityId, CellCoord.Down, distance, cause,
                deferLastObjects: false, publishMovedEvents: true);
            ForcedDisplacementPath path = null;
            foreach (var _ in ForcedMovementExecution.ExecuteSteps(projection, request, rules, result => path = result.Path)) { }
            var final = projection.Character(victim.EntityId);
            EntityId? brace = null;
            if (cause.Stage1Roar != null && path.Stop == ForcedDisplacementStop.Blocked && final.Anchor.HasValue)
            {
                var from = final.Anchor.Value;
                var blocker = AttackForcedMovement.FindBlocker(projection.Input, projection.Environment, projection.Bindings,
                    projection.Damage.Characters.Values, projection.CurrentStructures, victim.EntityId, from,
                    from + CellCoord.Down, projection.GimmickReservations);
                if (blocker.EntityId is EntityId id && projection.CurrentStructures.Any(s => s.EntityId == id && s.IsStage1Debris))
                    brace = id;
            }
            if (path.Steps.Count > 0 && path.Stop != ForcedDisplacementStop.Interrupted && !projection.Terminal &&
                !final.Health.IsDead && final.Anchor == path.Steps[path.Steps.Count - 1])
                projection.ResolveForcedArrival(victim.EntityId);
            projection.ResolveDeathBoundary();
            return brace;
        }
    }
}
