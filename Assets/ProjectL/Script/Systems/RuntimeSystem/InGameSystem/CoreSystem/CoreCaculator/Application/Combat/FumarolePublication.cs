using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>공통 체력 장부와 상태 변경 사건을 분기공의 추첨 및 실제 지급 근거에 대조합니다.</summary>
    public static class FumarolePublication
    {
        public static void Validate(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> published)
        {
            if (!transition.Events.Any(e => e is CombatFumaroleEvent))
            {
                if (transition.Input.State.Environment.Tiles.Any(t => t is StaticTerrainFact { Kind: StaticTerrainKind.Fumarole }) &&
                    transition.Events.Any(e => e.Kind is CombatEventKind.PlayerTurnEnded or CombatEventKind.EnemyPhaseEnded))
                {
                    var trace = new EnvironmentRandomTrace(transition.Input.State.EnvironmentProgress.RandomState);
                    foreach (var occurrence in transition.Events) trace.Observe(occurrence);
                    Require(trace.Matches(transition.FinalState.EnvironmentProgress.RandomState) &&
                        !transition.Characters.Characters.Any(c => Budget(c.Final) > Budget(c.Expected)));
                }
                return;
            }
            var random = new EnvironmentRandomTrace(transition.Input.State.EnvironmentProgress.RandomState);
            var losses = transition.HealthExecutions.SelectMany(e => e.Steps).Where(s => s.Source.ContextEvent is CombatFumaroleEvent)
                .ToLookup(s => s.Source.ContextEvent);
            var world = new GimmickEvidenceWorld(transition.Input);
            Dictionary<EntityId, StaticTerrainFact> occupied = null;
            CombatFumaroleEvent last = null;
            bool ended = false;
            int beforeGrant = 0;
            int granted = 0;
            foreach (var occurrence in transition.Events)
            {
                if (TurnEndTerrainOccupancy.IsTurnEnd(occurrence))
                {
                    Require(!ended && TurnEndTerrainOccupancy.MatchesEndCommand(transition, (CombatTurnEvent)occurrence));
                    ended = true;
                }
                if (occurrence is CombatFumaroleEvent vent)
                {
                    Require(last == null || granted == last.ShieldGranted);
                    Require(ended && (last == null || last.RecipientId.CompareTo(vent.RecipientId) < 0));
                    occupied ??= world.Characters.Values.Where(TurnEndTerrainOccupancy.IsEligible).ToDictionary(c => c.EntityId,
                        c => TurnEndTerrainOccupancy.Find(world.Environment, world.Bindings, c.OccupiedCells).Fumarole);
                    // 실행과 같이 경계에서 포착한 분기공이어야 하고, 발동 직전에도 그 칸을 밟고 있어야 한다.
                    Require(world.Characters.TryGetValue(vent.RecipientId, out var holder) && TurnEndTerrainOccupancy.IsEligible(holder) &&
                        holder.Health.Equals(vent.BeforeLoss) && occupied.TryGetValue(vent.RecipientId, out var source) &&
                        vent.Terrain.SameValues(source) && holder.OccupiedCells.Contains(vent.Terrain.Cell));
                    beforeGrant = Budget(holder);
                    uint draw = vent.ExpectedRandomState.Value;
                    Require(random.Matches(draw) && EnvironmentRandomSequence.NextIndex(ref draw, vent.Terrain.EndOccupancy.FumaroleRolls.Count) == vent.RollIndex &&
                        draw == vent.FinalRandomState);
                    var steps = losses[vent].ToArray();
                    int cost = (int)Math.Min(vent.BeforeLoss.CurrentHealth, vent.Roll.HpCost(vent.BeforeLoss.MaxHealth));
                    Require(vent.ActualHealthLoss == cost && steps.Length == (cost == 0 ? 0 : 1));
                    if (cost > 0)
                    {
                        var step = steps[0];
                        Require(step.ActualLoss == cost && step.RecipientId == vent.RecipientId &&
                            step.Before.Equals(vent.BeforeLoss) && step.Source.Kind == CombatHealthOperationKind.Environment &&
                            vent.Terrain.SameValues(step.Source.EnvironmentSource) && step.EvidenceEvent is CombatCharacterEvent hp &&
                            hp.Final.Health.Equals(vent.FinalHealth));
                    }
                    else Require(vent.BeforeLoss.Equals(vent.FinalHealth));
                    Require(vent.ShieldGranted == (vent.FinalHealth.IsDead ? 0L : vent.Roll.ShieldGain(vent.BeforeLoss.MaxHealth)));
                    last = vent;
                    granted = 0;
                }
                else if (occurrence is CombatTraitStateEvent change)
                {
                    int gain = Budget(change.Final) - Budget(change.Expected);
                    if (gain > 0)
                    {
                        Require(last != null && granted == 0 && change.Final.EntityId == last.RecipientId &&
                            Budget(change.Expected) == beforeGrant && change.Final.Health.Equals(last.FinalHealth) &&
                            Shield(change.Final) is { Eligible: true, ExpiresAtSideTurnStart: null });
                        granted = gain;
                    }
                }
                world.Apply(occurrence);
                random.Observe(occurrence);
            }
            Require(granted == last.ShieldGranted && random.EndsWith(last, transition.FinalState.EnvironmentProgress.RandomState));
            foreach (var unit in published)
            {
                var observed = world.Characters.TryGetValue(unit.EntityId, out var recorded) ? Shield(recorded) : null;
                Require(observed == null ? Shield(unit) == null : observed.SameValues(Shield(unit)));
            }
        }

        private static ShieldStatus Shield(CharacterCombatFacts unit) =>
            unit.StatusEffects.Entries.OfType<ShieldStatus>().SingleOrDefault(s => s.Origin == FumaroleSettlement.ShieldOrigin);

        private static int Budget(CharacterCombatFacts unit) => Shield(unit)?.RemainingBudget ?? 0;

        private static void Require(bool valid)
        {
            if (!valid) throw new InvalidOperationException("분기공의 발동 근거가 게시할 추첨·체력·보호막 정산과 다릅니다.");
        }
    }
}
