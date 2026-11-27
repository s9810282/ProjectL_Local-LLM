using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>정산된 진영 시작 이후의 지형 분쇄를 기존 명령 전이 하나로 합성한다.</summary>
    internal static class TerrainShatterCalculator
    {
        internal static CombatCommandTransition Execute(TailBossPatternCalculator pattern, CombatCommandTransition started,
            IReadOnlyList<IMovementTileRule> rules)
        {
            var input = CombatCommandComposition.Project(started);
            var center = pattern.State.LockedCenter.Value;
            var damage = BossRoarCalculator.ApplyPendingReactions(ApplyDamage(input, center, rules, out var shatter),
                rules, started.Events);
            var child = damage;
            CombatTerrainShatterCliffEvent cliff = null;
            if (!damage.Outcome.IsStageEnded)
            {
                pattern.ObserveSettlement(damage);
                var afterDamage = CombatCommandComposition.Project(damage);
                var landing = TailBossPatternCalculator.ProjectEffects(afterDamage, rules);
                landing.GimmickReservations = new HashSet<CellCoord> { center };
                Relocate(landing, afterDamage, shatter);
                child = BossRoarCalculator.ApplyPendingReactions(
                    CombatCommandComposition.Merge(input, new[] { damage, landing.Complete() }), rules,
                    started.Events, landing.GimmickReservations);
                if (!child.Outcome.IsStageEnded)
                {
                    pattern.ObserveSettlement(child);
                    var terrain = CreateCliff(CombatCommandComposition.Project(child), child, shatter, out cliff);
                    child = CombatCommandComposition.Merge(input, new[] { child, terrain });
                }
            }
            pattern.CompleteTerrainShatter(child, cliff);
            return pattern.WithPatternFacts(CombatCommandComposition.Merge(started.Input, new[] { started, child }));
        }

        private static CombatCommandTransition ApplyDamage(CombatCommandInput input, CellCoord center,
            IReadOnlyList<IMovementTileRule> rules, out CombatTerrainShatterEvent shatter)
        {
            var projection = TailBossPatternCalculator.ProjectEffects(input, rules);
            var spec = input.Battle.TailBossPatternSpec;
            var bossId = input.State.TailBossPattern.BossId;
            var fire = TerrainShatterGeometry.FireCells(input.State, center);
            var occupant = TerrainShatterGeometry.CenterOccupant(input.Characters, center);
            var recipients = TerrainShatterGeometry.DamageRecipients(input.Characters, bossId, occupant, fire, spec.FriendlyFire);
            var damage = new BossPatternDamage(projection, bossId);
            shatter = new CombatTerrainShatterEvent(bossId, center, fire, occupant?.EntityId,
                recipients.Select(c => c.EntityId), damage.AttackGroup);
            projection.Events.Add(shatter);

            foreach (var target in recipients)
            {
                var victim = projection.Character(target.EntityId);
                if (victim.Health.IsDead) continue;
                bool isCenter = target == occupant;
                var hitCell = isCenter ? center : fire.First(target.OccupiedCells.Contains);
                var applied = damage.Apply(victim, center, hitCell,
                    isCenter ? spec.CenterDamage : spec.SurroundingFireDamage, shatter, out var origin);
                projection.Events.Add(new CombatTerrainShatterHitEvent(shatter, victim.EntityId, origin, applied.ActualHealthLoss));

                if (isCenter) damage.Reflect(victim);
                projection.ResolveDeathBoundary();
                if (projection.Terminal) break;
            }
            return projection.Complete();
        }

        private static void Relocate(MovementProjection projection, CombatCommandInput input, CombatTerrainShatterEvent shatter)
        {
            var occupant = TerrainShatterGeometry.CenterOccupant(input.Characters, shatter.Center);
            if (occupant == null) return;
            var candidates = TerrainShatterGeometry.LandingCells(input.State, input.Characters,
                input.EnvironmentBindings, shatter.Center, occupant);
            uint random = input.State.EnvironmentProgress.RandomState;
            uint before = random;
            int index = candidates.Count == 0 ? -1 : candidates.Count == 1 ? 0 :
                EnvironmentRandomSequence.NextIndex(ref random, candidates.Count);
            if (candidates.Count > 1) projection.SetEnvironmentRandom(before, random);
            var landing = new CombatTerrainShatterLandingEvent(shatter, occupant.EntityId, candidates, index,
                candidates.Count > 1 ? before : null, candidates.Count > 1 ? random : null);
            projection.Events.Add(landing);
            if (landing.Destination is not CellCoord destination)
            {
                projection.ApplyFall(occupant.EntityId, projection.ShatterGroundId(shatter.Center), shatter.Center);
                return;
            }

            var departed = PositionTileModifierCalculator.Replace(occupant, PositionTileModifier.None);
            PositionTileModifierCalculator.RecordNormalization(projection.Events, occupant, departed, projection.Damage.HealthExecutions);
            projection.MergeCharacter(new CharacterStateChange(occupant, departed));
            var delta = destination - shatter.Center;
            var moved = departed.WithPlacement(departed.Area, departed.ReserveSlotIndex, occupant.Anchor.Value + delta, departed.Rotation,
                departed.OccupiedCells.Select(cell => cell + delta).ToArray());
            projection.RecordForcedMove(departed, moved);
            if (projection.ResolveForcedTerrainEntry(occupant.EntityId, destination)) return;
            projection.ReconcilePresence(occupant.OccupiedCells.Concat(moved.OccupiedCells).Distinct().ToArray());
            foreach (var _ in MovementEnvironmentCalculator.ResolveEntrySteps(projection, destination, projection.MovementRules,
                occupant.EntityId)) { }
            var actual = projection.Character(occupant.EntityId);
            if (!actual.Health.IsDead && actual.Anchor == moved.Anchor &&
                (!projection.ArrivalCells.TryGetValue(occupant.EntityId, out var arrival) || arrival != destination))
                projection.ResolveForcedArrival(occupant.EntityId);
        }

        private static CombatCommandTransition CreateCliff(CombatCommandInput input, CombatCommandTransition arrived,
            CombatTerrainShatterEvent shatter, out CombatTerrainShatterCliffEvent cliff)
        {
            var state = input.State;
            var environment = new CommandEnvironmentState(state.Environment, input.EnvironmentBindings, state.EnvironmentProgress);
            cliff = environment.ShatterGround(shatter);
            return new CombatCommandTransition(input, true, string.Empty,
                new CharacterChanges(Array.Empty<CharacterStateChange>(), Array.Empty<SoulCountChange>()),
                new SoulFieldChange(input.Souls, input.Souls),
                state.With(environment: environment.Facts, environmentProgress: environment.Progress), arrived.Outcome,
                events: new[] { cliff }, environmentBindings: input.EnvironmentBindings.SameValues(environment.Bindings) ? null :
                    new EnvironmentBindingsChange(input.EnvironmentBindings, environment.Bindings));
        }
    }
}
