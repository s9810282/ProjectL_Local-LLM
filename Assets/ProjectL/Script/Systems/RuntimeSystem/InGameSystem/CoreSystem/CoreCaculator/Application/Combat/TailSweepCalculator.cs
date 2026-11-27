using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>꼬리 회수 이후의 휩쓸기에서 피해 정산과 생존자 넉백을 차례대로 합성한다.</summary>
    internal static class TailSweepCalculator
    {
        internal static CombatCommandTransition Execute(TailBossPatternCalculator pattern, CombatCommandTransition started,
            IReadOnlyList<IMovementTileRule> rules)
        {
            var retraction = started.Events.OfType<CombatTailBossPatternStateEvent>().Last();
            var input = CombatCommandComposition.Project(started);
            var boss = input.Characters.Single(c => c.EntityId == retraction.Final.BossId);
            var spec = input.Battle.TailBossPatternSpec;
            var geometry = new TailSweepGeometry(boss, spec.SweepRadius);
            var projection = TailBossPatternCalculator.ProjectEffects(input, rules);
            var damage = new BossPatternDamage(projection, boss.EntityId);
            var sweep = new CombatTailSweepEvent(retraction, geometry.Center, damage.AttackGroup,
                geometry.Capture(input, boss, spec.FriendlyFire), geometry.ReadArea(input.State));
            projection.Events.Add(sweep);

            foreach (var target in sweep.Targets)
            {
                var victim = projection.Character(target.RecipientId);
                if (!IsLivingField(victim)) continue;
                var applied = damage.Apply(victim, sweep.Center, target.ContactCell, spec.SweepDamage, sweep, out var origin);
                var hit = new CombatTailSweepHitEvent(sweep, target.RecipientId, origin, applied.ActualHealthLoss);
                projection.Events.Add(hit);
                projection.Damage.HealthClaims.Add(new CombatHealthClaim(CombatHealthClaimKind.TailSweepHit, hit, -1, -1,
                    target.RecipientId, applied.LossStep == null ? Array.Empty<CombatHealthStep>() : new[] { applied.LossStep },
                    damageOrigin: origin));
                damage.Reflect(victim);
                projection.ResolveDeathBoundary();
                if (projection.Terminal) break;
            }

            var damaged = BossRoarCalculator.ApplyPendingReactions(CombatCommandComposition.Merge(started.Input,
                new[] { started, projection.Complete() }), rules);
            pattern.ObserveSettlement(damaged);
            var settled = damaged;
            if (!damaged.Outcome.IsStageEnded && sweep.Targets.Count > 0)
            {
                var moving = TailBossPatternCalculator.ProjectEffects(CombatCommandComposition.Project(damaged), rules);
                foreach (var target in sweep.Targets)
                {
                    if (moving.Terminal) break;
                    var current = moving.Character(target.RecipientId);
                    if (IsLivingField(current)) Push(moving, sweep, target, current, spec.SweepPushDistance, rules);
                }
                settled = BossRoarCalculator.ApplyPendingReactions(
                    CombatCommandComposition.Merge(started.Input, new[] { damaged, moving.Complete() }), rules);
            }
            return pattern.WithPatternFacts(settled);
        }

        private static void Push(MovementProjection projection, CombatTailSweepEvent sweep, TailSweepTarget target,
            CharacterCombatFacts victim, int distance, IReadOnlyList<IMovementTileRule> rules)
        {
            var start = victim.Anchor.Value;
            if (KnockbackImmunityCheck.IsImmune(projection.Input, victim, out bool steadfast))
            {
                if (steadfast)
                    CombatCommandEvents.Trait(projection.Events, victim.EntityId, TraitKey.SteadfastWill,
                        TraitActivationKind.KnockbackPrevented, 1, new[] { victim.EntityId }, victim.OccupiedCells);
                var immune = new AttackKnockbackSnapshot(victim.EntityId, AttackKnockbackTargetKind.Character,
                    start, target.Step, distance, Array.Empty<CellCoord>(), AttackKnockbackStop.Immune);
                projection.Events.Add(new CombatTailSweepPushEvent(sweep, immune, Array.Empty<CombatCharacterEvent>()));
                return;
            }

            int first = projection.Events.Count;
            var cause = new CombatMovementCause(sweep);
            var request = new ForcedMovementRequest(victim.EntityId, target.Step, distance, cause,
                deferLastObjects: false, publishMovedEvents: true);
            ForcedDisplacementPath path = null;
            foreach (var _ in ForcedMovementExecution.ExecuteSteps(projection, request, rules, result => path = result.Path)) { }
            var movements = projection.Events.Skip(first).OfType<CombatCharacterEvent>()
                .Where(move => ReferenceEquals(move.MovementCause, cause)).ToArray();
            var resultPath = path.ToKnockback(victim.EntityId, AttackKnockbackTargetKind.Character, start, target.Step);
            projection.Events.Add(new CombatTailSweepPushEvent(sweep, resultPath, movements));

            var actual = projection.Character(victim.EntityId);
            if (path.Steps.Count > 0 && path.Stop != ForcedDisplacementStop.Interrupted &&
                !projection.Terminal && IsLivingField(actual) && actual.Anchor == resultPath.FinalAnchor)
                projection.ResolveForcedArrival(victim.EntityId);
            projection.ResolveDeathBoundary();
        }

        internal static bool IsLivingField(CharacterCombatFacts character) =>
            !character.Health.IsDead && character.Area == CharacterRuntimeArea.Field;
    }
}
