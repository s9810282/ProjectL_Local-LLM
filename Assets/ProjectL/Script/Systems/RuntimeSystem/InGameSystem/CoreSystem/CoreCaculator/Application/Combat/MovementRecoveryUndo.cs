using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class MovementRecoveryUndo
    {
        internal static bool IsRecoveryEvent(CombatEvent fact) => fact is CombatSoulEvent { Kind: CombatEventKind.SoulsCollected } ||
            fact is CombatCharacterEvent character && character.Kind == CombatEventKind.HealthChanged &&
                character.Final.Health.CurrentHealth > character.Expected.Health.CurrentHealth ||
            fact is CombatStructureEvent structure && structure.Kind == CombatEventKind.HealthChanged &&
                structure.Expected.ObstacleDurability == null && structure.Final.Health.CurrentHealth > structure.Expected.Health.CurrentHealth;

        // 취소할 수 없는 이동도 게시 전에는 실제 경로만 회복의 진입 근거로 사용할 수 있다.
        internal static void ValidateRoute(CombatCommandTransition transition)
        {
            var input = transition.Input;
            if (input.Kind != CombatCommandKind.Move || !transition.Events.Any(IsRecoveryEvent)) return;
            var path = transition.PathMovement;
            if (path == null || !MovementPathNormalizer.MatchesDraft(input.Path, path.RequestedPath) ||
                input.MovementContext != null && !input.MovementContext.Path.Cells.SequenceEqual(path.RequestedPath.Cells))
                throw new InvalidOperationException("회복을 포함한 이동은 요청 경로와 실제 진입 경로가 일치해야 합니다.");
            int index = 0;
            foreach (var move in transition.Events.OfType<CombatCharacterEvent>())
            {
                if (move.Kind != CombatEventKind.Moved) continue;
                if (move.MovementCause?.Agency == CombatMovementAgency.Forced)
                {
                    if (move.MovementCause.TraitKey == TraitKey.PositionSwap)
                    {
                        var passenger = MovementRouteValidator.SwapPassenger(input, path.RequestedPath.Endpoint);
                        if (passenger?.EntityId != move.Final.EntityId || move.Expected.Anchor != passenger.Anchor ||
                            move.Final.Anchor != path.RequestedPath.Origin || index != path.RequestedPath.StepCount)
                            throw new InvalidOperationException("교대 회복의 강제 진입자가 실제 도착 칸의 동승자와 다릅니다.");
                    }
                    continue;
                }
                if (index >= path.DistanceSpent || move.Final.EntityId != input.ActorId ||
                    move.Expected.Anchor != path.RequestedPath.Cells[index] || move.Final.Anchor != path.EnteredCells[index])
                    throw new InvalidOperationException("회복 근거에 명령 경로 밖의 자발 이동이 포함되었습니다.");
                index++;
            }
            if (index != path.DistanceSpent)
                throw new InvalidOperationException("회복 근거에 자발 경로의 진입 사건이 누락되었습니다.");
        }

        internal static bool Capture(CombatCommandTransition transition, CombatCommandInput final,
            MovementEffectId movement, List<MovementEffectReceipt> receipts)
        {
            var input = transition.Input;
            var steps = transition.HealthExecutions.SelectMany(e => e.Steps).ToArray();
            if (steps.Any(s => !IsRecoveryEvent(s.EvidenceEvent) || s.ActualLoss != 0 || s.NormalizationLoss != 0 ||
                s.Source.Kind != (s.EvidenceEvent is CombatSoulEvent ? CombatHealthOperationKind.Growth : CombatHealthOperationKind.Environment)))
                return false;
            var recoveries = transition.Events.Where(IsRecoveryEvent).ToArray();
            if (recoveries.Any(e => !steps.Any(s => ReferenceEquals(s.EvidenceEvent, e)))) return false;
            var collected = new Dictionary<EntityId, List<SoulFieldFacts>>();
            var field = input.Souls;
            foreach (var collection in recoveries.OfType<CombatSoulEvent>())
            {
                var character = collection.Characters.Characters.SingleOrDefault();
                if (character == null || character.Expected.EntityId != collection.CollectorId ||
                    !field.SameValues(collection.Field.Expected)) return false;
                var souls = field.Entries.Where(s => character.Expected.OccupiedCells.Contains(s.Cell)).ToArray();
                if (!souls.Select(s => s.Id).SequenceEqual(collection.ConsumedIds)) return false;
                var remaining = new SoulFieldSnapshot(field.NextSoulId, field.Entries.Except(souls).ToArray());
                if (!remaining.SameValues(collection.Field.Final)) return false;
                if (!collected.TryGetValue(collection.CollectorId, out var list))
                    collected.Add(collection.CollectorId, list = new List<SoulFieldFacts>());
                list.AddRange(souls);
                field = remaining;
            }
            if (!field.SameValues(final.Souls)) return false;
            foreach (var group in steps.GroupBy(s => s.RecipientId))
            {
                var id = group.Key;
                var before = input.Characters.SingleOrDefault(c => c.EntityId == id);
                var after = final.Characters.SingleOrDefault(c => c.EntityId == id);
                var structure = input.State.Structures.SingleOrDefault(s => s.EntityId == id);
                if ((before == null) != (after == null) || before == null && (structure == null || structure.ObstacleDurability != null))
                    return false;
                var prior = before?.Health ?? structure.Health;
                var next = after?.Health ?? final.State.Structures.Single(s => s.EntityId == id).Health;
                var souls = collected.TryGetValue(id, out var list) ? list.ToArray() : Array.Empty<SoulFieldFacts>();
                if (next.CurrentHealth - prior.CurrentHealth != group.Sum(s => s.ActualRecovery) ||
                    next.MaxHealth - prior.MaxHealth != souls.Length * SoulGrowthRules.MaxHealthBonusPerSoul) return false;
                int count = after?.OwnedId is CharacterInstanceId owned ? final.SoulCounts[owned] : 0;
                if (count < souls.Length) return false;
                receipts.Add(new MovementRecoveryReceipt(movement, id, after?.OwnedId, structure != null,
                    prior, next, souls, count, after?.Stats.SoulAttackBonus ?? 0, after?.Stats.SoulMaxHealthBonus ?? 0,
                    MovementRecoveryReceipt.RampageHistory(before), MovementRecoveryReceipt.RampageHistory(after)));
            }
            return true;
        }

        internal static bool Matches(CombatCommandInput input, MovementRecoveryReceipt receipt) =>
            receipt.IsStructure ? input.State.Structures.Any(s => s.EntityId == receipt.RecipientId && s.ObstacleDurability == null &&
                s.Health.Equals(receipt.AfterHealth)) :
            receipt.MatchesCharacter(input.Characters.SingleOrDefault(c => c.EntityId == receipt.RecipientId)) &&
                (receipt.Souls.Count == 0 || input.SoulCounts.TryGetValue(receipt.OwnedId.Value, out int count) && count == receipt.ExpectedCount &&
                    receipt.Souls.All(s => s.Id < input.Souls.NextSoulId && input.Souls.Entries.All(entry => entry.Id != s.Id)));

        internal static bool Restore(CombatCommandInput input, IReadOnlyList<MovementEffectReceipt> effects,
            Dictionary<EntityId, CharacterCombatFacts> characters, List<CombatEvent> events, out SoulFieldSnapshot field,
            out List<SoulCountChange> counts, out MainCharacterPersistentChange main, out StructureCombatFacts[] structures)
        {
            var restoredSouls = new List<SoulFieldFacts>();
            field = input.Souls;
            counts = new List<SoulCountChange>();
            main = null;
            structures = input.State.Structures.ToArray();
            foreach (var recovery in effects.OfType<MovementRecoveryReceipt>())
            {
                if (!Matches(input, recovery)) return false;
                if (recovery.IsStructure)
                {
                    int index = Array.FindIndex(structures, s => s.EntityId == recovery.RecipientId);
                    var source = structures[index];
                    structures[index] = new StructureCombatFacts(source.EntityId, source.Definition, recovery.BeforeHealth,
                        source.Anchor, source.Rotation, source.OccupiedCells, source.Owner);
                    events?.Add(new CombatStructureEvent(source, structures[index]));
                    continue;
                }
                var current = characters[recovery.RecipientId];
                var restored = current.WithHealth(recovery.BeforeHealth);
                if (recovery.Souls.Count != 0)
                {
                    int previousCount = recovery.ExpectedCount - recovery.Souls.Count;
                    restored = SoulEffectCalculator.WithCount(restored, recovery.ExpectedCount, previousCount);
                    counts.Add(SoulCountChange.RestoreCollection(current.OwnedId.Value, recovery.ExpectedCount, previousCount));
                    restoredSouls.AddRange(recovery.Souls);
                }
                if (current.OwnedId.HasValue)
                    restored = restored.With(stageRecord: restored.StageRecord.UndoRecovery(recovery.ActualRecovery));
                restored = RampageApplication.RestoreRecovery(current, restored, recovery.PreviousRampage);
                if (current.OwnershipRole == CharacterOwnershipRole.Main && recovery.ActualRecovery != 0)
                {
                    if (input.Main.CurrentHealth != current.Health.CurrentHealth) return false;
                    main = new MainCharacterPersistentChange(current.OwnedId.Value, input.Main,
                        input.Main.WithCurrentHealth(restored.Health.CurrentHealth));
                }
                characters[current.EntityId] = restored;
                events?.Add(new CombatCharacterEvent(CombatEventKind.HealthChanged, current, restored));
            }
            if (restoredSouls.Count != 0)
            {
                if (restoredSouls.Select(s => s.Id).Distinct().Count() != restoredSouls.Count) return false;
                field = new SoulFieldSnapshot(field.NextSoulId, field.Entries.Concat(restoredSouls).ToArray());
            }
            return true;
        }
    }
}
