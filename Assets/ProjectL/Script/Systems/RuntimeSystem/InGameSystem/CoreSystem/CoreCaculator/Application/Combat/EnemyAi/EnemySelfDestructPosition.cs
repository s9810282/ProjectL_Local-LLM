using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyAi
{
    /// <summary>한 행위자의 대기 위치와 후보 위치에서 같은 공개 자폭 기여를 비교한다.</summary>
    internal sealed class EnemySelfDestructPosition
    {
        internal CombatCommandInput World { get; }
        private readonly Dictionary<CharacterCombatFacts, int> _damage = new();
        private readonly List<CellCoord> _area = new(8);
        private long? _hold;

        private EnemySelfDestructPosition(CombatCommandInput world) { World = world; }

        internal static bool IsHolder(CharacterCombatFacts actor) => SelfDestructTraitRule.IsArmed(actor);

        internal static EnemySelfDestructPosition FromHold(CombatCommandInput world, CharacterCombatFacts actor,
            HazardExposure arrival, EnemyThreatField.Exposure threat, EnemyThreatField.PlacementThreats placements)
        {
            var result = new EnemySelfDestructPosition(world);
            result._hold = EnemyActionCandidates.IsCertainLethal(actor.Health.CurrentHealth, arrival, false)
                ? 0 : result.Estimate(world, actor.Anchor.Value, arrival, threat, placements);
            return result;
        }


        internal long MoveDelta(CombatCommandInput world, CharacterCombatFacts actor, CellCoord endpoint,
            HazardExposure arrival, EnemyThreatField.Exposure threat, EnemyThreatField.PlacementThreats placements,
            bool excluded, bool unknown)
        {
            if (unknown || !_hold.HasValue || EnemyActionCandidates.IsCertainLethal(actor.Health.CurrentHealth, arrival, excluded))
                return 0;
            // 교환 상대가 아직 원래 칸에 있으면 현재 배치만으로는 폭발 수신자를 확정할 수 없다.
            if (actor.Anchor != endpoint && world.Characters.Any(c => c.EntityId != actor.EntityId &&
                TurnEndTerrainOccupancy.IsEligible(c) && c.OccupiedCells.Contains(endpoint))) return 0;
            return (Estimate(world, endpoint, arrival, threat, placements) - _hold) ?? 0;
        }

        private long? Estimate(CombatCommandInput world, CellCoord endpoint, HazardExposure arrival,
            EnemyThreatField.Exposure threat, EnemyThreatField.PlacementThreats placements)
        {
            if (placements == null)
                return arrival.Survivor != null && (arrival.Gaps & (CombatAssessmentGap.UnknownPosition | CombatAssessmentGap.UnsupportedEffect)) == 0
                    ? Value(world, arrival.Survivor, endpoint, threat.IsLethal) : (long?)null;
            if (!placements.Complete) return null;
            // 착지 묶음에는 칸마다의 세계가 없어 폭발 수신자를 셀 수 없다(토네이도 착지 예보 계획 T13).
            if (placements.Groups.Count > 0) return null;
            var mean = new EnemyUtilityScorer.WeightedMean();
            foreach (var (placement, exposure) in placements.Outcomes)
            {
                if (placement.Actor == null) continue;
                if (placement.World == null) return null;
                mean.Add(Value(placement.World, placement.Actor, placement.Actor.Anchor.Value, exposure.IsLethal), placement);
            }
            return mean.Value;
        }

        private long Value(CombatCommandInput world, CharacterCombatFacts actor, CellCoord center, bool lethal)
        {
            if (actor.Health.IsDead || ReconstructionTraitRule.IsReconstructing(actor)) return 0;
            if (!_damage.TryGetValue(actor, out int damage))
            {
                if (!IsHolder(actor)) return 0;
                var profile = CombatCommandCalculator.RequiredProfile(world, actor);
                int percent = new CombatEffectEngine().EvaluateDeathTraits(CombatCommandEffects.Capture(actor, profile)).SelfDestructPercent;
                damage = percent == 0 ? 0 : SelfDestructTraitRule.Damage(CombatEffectiveStatsCalculator.AttackPower(actor), percent);
                _damage.Add(actor, damage);
            }
            if (damage == 0) return 0;
            _area.Clear();
            CombatHazardAreas.SurroundingCells(center, world.State.BoardWidth, world.State.BoardHeight, _area);
            long net = 0;
            foreach (var unit in world.Characters)
                if (unit.EntityId != actor.EntityId && unit.Area == CharacterRuntimeArea.Field)
                    Count(unit.Owner, unit.Health, unit.OccupiedCells);
            foreach (var structure in world.State.Structures)
                if (structure.ObstacleDurability == null) Count(structure.Owner, structure.Health, structure.OccupiedCells);
            bool exposed = lethal && !ReconstructionTraitRule.CanTrigger(actor);
            int fraction = exposed ? EnemyAiTuning.LethalBlastPercent : EnemyAiTuning.OrdinaryBlastPercent;
            int cap = exposed ? EnemyAiTuning.LethalBlastCap : EnemyAiTuning.OrdinaryBlastCap;
            return Math.Min(cap, checked(Math.Max(0, net) * fraction) / 100);

            void Count(Owner owner, HealthStateSnapshot health, IReadOnlyList<CellCoord> cells)
            {
                if (health.IsDead || owner == Owner.Neutral || !cells.Any(_area.Contains)) return;
                long loss = EnemyUtilityScorer.LossPermille(damage, health.CurrentHealth, health.MaxHealth);
                net = checked(net + (owner == actor.Owner ? EnemyUtilityScorer.AlliedLossWeight * loss : loss));
            }
        }
    }
}
