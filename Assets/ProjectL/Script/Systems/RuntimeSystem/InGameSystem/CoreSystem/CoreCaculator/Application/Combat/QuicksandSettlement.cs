using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class QuicksandSettlement
    {
        internal static IReadOnlyList<(StaticTerrainFact Exit, CharacterCombatFacts Partner)> LegalExits(
            CombatCommandInput input, CharacterCombatFacts initiator, StaticTerrainFact entry, IReadOnlyCollection<EntityId> transported)
        {
            var exits = new List<(StaticTerrainFact, CharacterCombatFacts)>();
            var pits = input.State.Environment.Tiles.OfType<StaticTerrainFact>().Where(t =>
                EnvironmentTerrainRules.IsTerrain(t, input.EnvironmentBindings, StaticTerrainKind.Quicksand)).OrderBy(t => t.Id).ToArray();
            if (pits.Length < 2 || !pits.Any(t => t.Id == entry.Id && t.Cell == entry.Cell) ||
                !TurnEndTerrainOccupancy.IsEligible(initiator) || !initiator.OccupiedCells.Contains(entry.Cell) ||
                transported.Contains(initiator.EntityId)) return exits;

            foreach (var exit in pits)
            {
                if (initiator.OccupiedCells.Contains(exit.Cell)) continue;
                var partner = input.Characters.FirstOrDefault(c => TurnEndTerrainOccupancy.IsEligible(c) && c.OccupiedCells.Contains(exit.Cell));
                if (partner != null && transported.Contains(partner.EntityId)) continue;

                var delta = exit.Cell - entry.Cell;
                var excluded = partner == null ? new[] { initiator.EntityId } : new[] { initiator.EntityId, partner.EntityId };
                var landing = ShiftCells(initiator, delta);
                if (!CanLand(initiator, delta, landing, excluded)) continue;
                if (partner != null)
                {
                    var reverse = entry.Cell - exit.Cell;
                    var otherLanding = ShiftCells(partner, reverse);
                    if (landing.Intersect(otherLanding).Any() || !CanLand(partner, reverse, otherLanding, excluded)) continue;
                }
                exits.Add((exit, partner));
            }
            return exits;

            bool CanLand(CharacterCombatFacts unit, CellCoord delta, CellCoord[] footprint, EntityId[] excluded) =>
                input.State.IsInside(unit.Anchor.Value + delta) &&
                footprint.All(cell => MovementRouteValidator.CanOccupy(input, cell, excluded)) &&
                EnvironmentPresenceReconciler.SupportsFootprint(footprint, input.State.Environment);
        }

        private static CellCoord[] ShiftCells(CharacterCombatFacts unit, CellCoord delta) =>
            unit.OccupiedCells.Select(cell => cell + delta).ToArray();

        internal static CharacterCombatFacts Translate(CharacterCombatFacts unit, CellCoord delta) =>
            unit.WithPlacement(unit.Area, unit.ReserveSlotIndex, unit.Anchor.Value + delta, unit.Rotation, ShiftCells(unit, delta));

        internal static CombatCommandTransition TryResolve(CombatCommandInput input, CharacterCombatFacts initiator, StaticTerrainFact entry,
            HashSet<EntityId> transported, IReadOnlyList<IMovementTileRule> rules)
        {
            var exits = LegalExits(input, initiator, entry, transported);
            if (exits.Count == 0) return null;

            uint before = input.State.EnvironmentProgress.RandomState;
            uint random = before;
            int index = EnvironmentRandom.Choose(ref random, exits.Count);
            var (exit, partner) = exits[index];
            var projection = MovementProjection.ForArrival(input, input.Characters.ToDictionary(c => c.EntityId), new List<CombatEvent>(), rules: rules);
            projection.SetEnvironmentRandom(before, random);

            // 두 출발지 보정을 먼저 정리하고, 어느 착지 효과도 실행하기 전에 양쪽 배치를 모두 반영한다.
            var first = Depart(initiator);
            var second = partner == null ? null : Depart(partner);
            int eventIndex = projection.Events.Count;
            var cause = CombatMovementCause.ForQuicksand(entry);
            var firstMove = projection.RecordForcedMove(first, Translate(first, exit.Cell - entry.Cell), movementCause: cause);
            var secondMove = second == null ? null :
                projection.RecordForcedMove(second, Translate(second, entry.Cell - exit.Cell), movementCause: cause);
            var moves = secondMove == null ? new[] { firstMove } : new[] { firstMove, secondMove };
            var arrivals = new List<QuicksandArrival>(moves.Length);
            foreach (var move in moves.OrderBy(m => m.Final.EntityId))
            {
                var id = move.Final.EntityId;
                transported.Add(id);
                var current = projection.Character(id);
                var destination = move.Final.Anchor.Value;
                if (projection.Terminal || !TurnEndTerrainOccupancy.IsEligible(current) || current.Anchor != destination ||
                    projection.ArrivalCells.ContainsKey(id)) continue;

                int start = projection.Events.Count;
                if (!projection.ResolveForcedTerrainEntry(id, destination))
                {
                    projection.ReconcilePresence(current.OccupiedCells);
                    MovementEnvironmentCalculator.ResolveEntry(projection, destination, rules, id);
                    current = projection.Character(id);
                    if (!projection.Terminal && TurnEndTerrainOccupancy.IsEligible(current) && current.Anchor == destination &&
                        !projection.ArrivalCells.ContainsKey(id))
                        projection.ResolveForcedArrival(id);
                }
                // 착지로 시작한 폭탄·사망 특성 연쇄까지 끝낸 뒤 다음 참가자의 생존과 위치를 다시 확인한다.
                foreach (var _ in projection.ResolveDeathEffects()) { }
                projection.ResolveDeathBoundary();
                var arrival = new QuicksandArrival(id, projection.Events.GetRange(start, projection.Events.Count - start));
                arrivals.Add(arrival);
                projection.Events.Add(arrival);
            }
            projection.Events.Insert(eventIndex, new CombatQuicksandEvent(entry, exit, firstMove, secondMove,
                exits.Select(e => e.Exit.Id).ToArray(), index, exits.Count > 1 ? before : null, exits.Count > 1 ? random : null, arrivals));
            return projection.Complete();

            CharacterCombatFacts Depart(CharacterCombatFacts unit)
            {
                var departed = PositionTileModifierCalculator.Replace(unit, PositionTileModifier.None);
                if (!ReferenceEquals(unit, departed))
                {
                    PositionTileModifierCalculator.RecordNormalization(projection.Events, unit, departed, projection.Damage.HealthExecutions);
                    if (unit.Health.Equals(departed.Health)) CombatCommandEvents.TraitState(projection.Events, unit, departed);
                    projection.MergeCharacter(new CharacterStateChange(unit, departed));
                }
                return departed;
            }
        }
    }
}
