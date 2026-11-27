using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>
    /// 실제로 진입한 캐릭터의 약한 지반 누적을 명령 내부 투영에만 반영한다.
    /// 이동 경로·넉백·끌어오기 진입을 모두 세고, 한도에 닿은 칸은 그 명령 끝(<see cref="MovementProjection.Complete"/>)에 무너진다(약한 지반 설계 WG1).
    /// </summary>
    internal static class WeakGroundCalculator
    {
        internal static bool CollapsesOnNextEntry(MovementTileFact tile, EnvironmentSemanticBindings bindings) =>
            tile is StaticTerrainFact ground && IsWeakGround(ground, bindings) && ground.RemainingEntries <= 1;

        private static bool IsWeakGround(StaticTerrainFact ground, EnvironmentSemanticBindings bindings) =>
            ground.Active && ground.Kind == StaticTerrainKind.WeakGround && bindings.TerrainSourceIds.Contains(ground.Id);

        internal static bool CollectReceipts(CombatCommandTransition transition, MovementEffectId movement, List<MovementEffectReceipt> effects)
        {
            var input = transition.Input;
            if (!input.State.Environment.Tiles.OfType<StaticTerrainFact>().Any(t => IsWeakGround(t, input.EnvironmentBindings)))
                return true;
            var changes = transition.Events.OfType<CombatMovementSourceEvent>().Where(e => e.Expected is StaticTerrainFact)
                .ToLookup(e => e.Expected.Id);
            var arrivals = transition.Events.OfType<CombatCharacterEvent>().Where(e => e.Kind == CombatEventKind.Moved)
                .ToLookup(e => e.Final.Anchor);
            foreach (var original in input.State.Environment.Tiles.OfType<StaticTerrainFact>().Where(t => IsWeakGround(t, input.EnvironmentBindings)))
            {
                var current = original;
                int entries = 0;
                foreach (var change in changes[original.Id])
                {
                    if (!current.SameValues(change.Expected) || change.Final is not StaticTerrainFact next ||
                        !current.IsGroundSuccessor(next, singleEntry: true)) return false;
                    if (next.Kind == StaticTerrainKind.WeakGround) entries++;
                    current = next;
                }
                if (entries != arrivals[original.Cell].Count() || current.PendingCollapse) return false;
                if (entries == 0) continue;
                var receipt = new MovementWeakGroundReceipt(movement, current, entries);
                if (!receipt.Proves(current, original)) return false;
                effects.Add(receipt);
            }
            return true;
        }

        // 진입·붕괴 또는 검증된 취소가 이어질 때만 아직 남은 이동의 기대 원본을 옮긴다.
        internal static bool TryAdvanceGuards(CombatEvent occurrence, IEnumerable<MovementEffectReceipt> removed,
            MovementUndoState records, out MovementUndoState result)
        {
            result = records;
            if (occurrence is not CombatMovementSourceEvent { Expected: StaticTerrainFact before, Final: StaticTerrainFact after } ||
                !(before.IsGroundSuccessor(after, singleEntry: true) ||
                  removed != null && removed.OfType<MovementWeakGroundReceipt>().Any(r => r.Proves(before, after)))) return false;
            if (!records.Checkpoints.Any(c => c.Participants.Any(p => p.OriginFacts.Cell == before.Cell) ||
                c.Effects.OfType<MovementWeakGroundReceipt>().Any(r => r.ExpectedSource.Id == before.Id))) return true;
            var updated = new List<MovementUndoCheckpoint>(records.Checkpoints.Count);
            foreach (var record in records.Checkpoints)
            {
                var participants = record.Participants.Select(p => p.WithOriginFacts(p.OriginFacts.WithTerrainChange(before, after))).ToArray();
                var receipts = record.Effects.Select(e => e is MovementWeakGroundReceipt ground && ground.ExpectedSource.SameValues(before)
                    ? new MovementWeakGroundReceipt(record.Movement, after, ground.Entries) : e).ToArray();
                updated.Add(participants.SequenceEqual(record.Participants) && receipts.SequenceEqual(record.Effects) ?
                    record : new MovementUndoCheckpoint(record.Movement, participants, receipts));
            }
            result = records.WithCheckpoints(updated);
            return true;
        }

        /// <summary>
        /// 무너진 지반에 실제로 떨어진 개체가 있으면 그 원본에 진입을 보탠 이동을 모두 확정한다.
        /// 취소로 낭떠러지가 약한 지반으로 돌아가도 추락 결과는 남으므로, 추락한 이동만이 아니라 붕괴에 기여한 이동도 되돌릴 수 없다.
        /// </summary>
        internal static MovementUndoState CommitFallenSources(IReadOnlyList<CombatEvent> stream, MovementUndoState records)
        {
            if (records.Checkpoints.Count == 0) return records;
            var fallen = stream.OfType<CombatFallEvent>().Select(f => f.TerrainSourceId).ToHashSet();
            if (fallen.Count == 0) return records;
            var retained = records.Checkpoints.Where(c => !c.Effects.OfType<MovementWeakGroundReceipt>()
                .Any(r => fallen.Contains(r.ExpectedSource.Id))).ToArray();
            return retained.Length == records.Checkpoints.Count ? records : records.WithCheckpoints(retained);
        }

        internal static void RegisterEntry(MovementProjection projection, EntityId characterId, CellCoord cell)
        {
            if (projection == null) throw new ArgumentNullException(nameof(projection));
            var character = projection.Character(characterId);
            if (character.Health.IsDead || character.Area != CharacterRuntimeArea.Field || !character.OccupiedCells.Contains(cell))
                throw new InvalidOperationException("실제 진입 셀에 있는 살아 있는 캐릭터만 지반 횟수를 누적할 수 있습니다.");

            projection.TerrainQueryCells.Add(cell);
            var ground = projection.Environment.Tiles.OfType<StaticTerrainFact>().SingleOrDefault(source =>
                source.Cell == cell && IsWeakGround(source, projection.Bindings));
            if (ground != null) projection.ChangeTerrain(ground, ground.RegisterEntry());
        }

        /// <summary>
        /// 예정 지형을 모두 바꾼 뒤 개체별로 한 번만 추락시킨다. 배치 중간의 승패로 중단하지 않는다.
        /// 부르는 곳은 명령 끝 한 곳이다(<see cref="MovementProjection.Complete"/>).
        /// </summary>
        internal static void CollapsePending(MovementProjection projection)
        {
            foreach (var _ in CollapsePendingSteps(projection)) { }
        }

        internal static IEnumerable<string> CollapsePendingSteps(MovementProjection projection)
        {
            if (projection == null) throw new ArgumentNullException(nameof(projection));
            SortedDictionary<long, StaticTerrainFact> pending = null;
            foreach (var tile in projection.Environment.Tiles)
            {
                if (tile is StaticTerrainFact ground && ground.PendingCollapse &&
                    projection.Bindings.TerrainSourceIds.Contains(ground.Id))
                    (pending ??= new SortedDictionary<long, StaticTerrainFact>()).Add(ground.Id, ground);
                yield return "WeakGroundScan";
            }
            if (pending == null) yield break;
            var groundsByCell = new Dictionary<CellCoord, long>();
            foreach (var ground in pending.Values)
            {
                projection.ChangeTerrain(ground, ground.Collapse());
                groundsByCell.TryAdd(ground.Cell, ground.Id);
                yield return "WeakGroundCollapse";
            }

            using var observation = projection.BeginCurrentInput();
            while (!observation.IsComplete)
            {
                observation.Step();
                yield return "WeakGroundObservation";
            }
            var current = observation.Result;
            var occupants = new SortedDictionary<(EntityId Id, bool IsStructure), IReadOnlyList<CellCoord>>();
            foreach (var character in current.Characters)
            {
                if (!character.Health.IsDead && character.Area == CharacterRuntimeArea.Field)
                    occupants.Add((character.EntityId, false), character.OccupiedCells);
                yield return "WeakGroundOccupant";
            }
            foreach (var structure in current.State.Structures)
            {
                if (!structure.Health.IsDead && projection.Bindings.ObstacleEntityIds.Contains(structure.EntityId))
                    occupants.Add((structure.EntityId, true), structure.OccupiedCells);
                yield return "WeakGroundOccupant";
            }
            foreach (var occupant in occupants)
            {
                long? first = null;
                CellCoord contact = default;
                foreach (var cell in occupant.Value)
                {
                    if (groundsByCell.TryGetValue(cell, out long id) && (!first.HasValue || id < first.Value))
                    {
                        first = id;
                        contact = cell;
                    }
                    yield return "WeakGroundContact";
                }
                if (first.HasValue) CliffFallCalculator.ResolveAt(projection, occupant.Key.Id, contact, settleDeaths: false);
                yield return "WeakGroundFall";
            }
            projection.ResolveDeathBoundary();
            yield return "WeakGroundDeaths";
        }
    }
}
