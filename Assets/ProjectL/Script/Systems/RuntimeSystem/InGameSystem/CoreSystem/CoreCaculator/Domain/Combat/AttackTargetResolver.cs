using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using System.Linq;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat
{
    public sealed class AttackTargetResolver
    {
        /// <summary>호출자가 대상 자격과 맵 정책을 적용한 불변 사실만 받는다. 일반 공격의 개체별 역할을 반환한다.</summary>
        public KeyValuePair<EntityId, AttackTargetRole>[] CollectCandidates(
            AttackCellSelection selection, ReadOnlySpan<CharacterCombatFacts> eligibleCharacters,
            ReadOnlySpan<StructureCombatFacts> eligibleStructures)
        {
            if (selection == null) throw new ArgumentNullException(nameof(selection));
            return CollectContacts(selection, eligibleCharacters.ToArray(), eligibleStructures.ToArray(), null)
                .Select(t => new KeyValuePair<EntityId, AttackTargetRole>(t.Key, t.Value)).ToArray();
        }

        internal static AttackTargetContact[] CollectContacts(AttackCellSelection selection,
            IReadOnlyList<CharacterCombatFacts> characters, IReadOnlyList<StructureCombatFacts> structures, TailBossPatternState pattern)
        {
            return CollectDirect(selection, characters, structures, pattern);
        }

        internal static IEnumerable<string> CollectSteps(AttackCellSelection selection,
            IReadOnlyList<CharacterCombatFacts> eligibleCharacters, IReadOnlyList<StructureCombatFacts> eligibleStructures,
            TailBossPatternState pattern, Action<AttackTargetContact[]> completed)
        {
            if (selection == null)
                throw new ArgumentNullException(nameof(selection));
            var designated = new HashSet<CellCoord>();
            for (int i = 0; i < selection.DesignatedCells.Length; i++)
            {
                designated.Add(selection.DesignatedCells.Span[i]);
                yield return "SelectionTargetMask";
            }
            var additional = new HashSet<CellCoord>();
            for (int i = 0; i < selection.AdditionalCells.Length; i++)
            {
                additional.Add(selection.AdditionalCells.Span[i]);
                yield return "SelectionTargetMask";
            }
            var roles = new SortedDictionary<(EntityId, AttackContactPart), AttackTargetContact>();
            foreach (var contact in AttackTargetContact.Enumerate(eligibleCharacters, eligibleStructures, pattern))
            {
                var role = ResolveRole(selection.PrimaryCell, designated, additional, contact.OccupiedCells);
                var key = (contact.Key, contact.Part);
                if (role != AttackTargetRole.None && (!roles.ContainsKey(key) || role == AttackTargetRole.Primary))
                    roles[key] = contact.WithRole(role);
                yield return "SelectionTargetItem";
            }
            var result = new AttackTargetContact[roles.Count];
            int index = 0;
            foreach (var entry in roles.Values)
            {
                // 같은 소유자의 직접 피격을 주변 피해보다 먼저 전달한다. 같은 역할은 몸통이 먼저다.
                if (index > 0 && result[index - 1].Key == entry.Key &&
                    result[index - 1].Value == AttackTargetRole.Additional && entry.Value != AttackTargetRole.Additional)
                {
                    result[index] = result[index - 1];
                    result[index - 1] = entry;
                }
                else result[index] = entry;
                index++;
                yield return "SelectionTargetOutput";
            }
            completed(result);
            yield return "SelectionTargetsComplete";
        }

        internal static AttackTargetContact[] CollectDirect(AttackCellSelection selection,
            IReadOnlyList<CharacterCombatFacts> eligibleCharacters, IReadOnlyList<StructureCombatFacts> eligibleStructures,
            TailBossPatternState pattern)
        {
            if (selection == null)
                throw new ArgumentNullException(nameof(selection));
            var designated = new HashSet<CellCoord>();
            for (int i = 0; i < selection.DesignatedCells.Length; i++)
            {
                designated.Add(selection.DesignatedCells.Span[i]);
                { }
            }
            var additional = new HashSet<CellCoord>();
            for (int i = 0; i < selection.AdditionalCells.Length; i++)
            {
                additional.Add(selection.AdditionalCells.Span[i]);
                { }
            }
            var roles = new SortedDictionary<(EntityId, AttackContactPart), AttackTargetContact>();
            foreach (var contact in AttackTargetContact.Enumerate(eligibleCharacters, eligibleStructures, pattern))
            {
                var role = ResolveRole(selection.PrimaryCell, designated, additional, contact.OccupiedCells);
                var key = (contact.Key, contact.Part);
                if (role != AttackTargetRole.None && (!roles.ContainsKey(key) || role == AttackTargetRole.Primary))
                    roles[key] = contact.WithRole(role);
                { }
            }
            var result = new AttackTargetContact[roles.Count];
            int index = 0;
            foreach (var entry in roles.Values)
            {
                // 같은 소유자의 직접 피격을 주변 피해보다 먼저 전달한다. 같은 역할은 몸통이 먼저다.
                if (index > 0 && result[index - 1].Key == entry.Key &&
                    result[index - 1].Value == AttackTargetRole.Additional && entry.Value != AttackTargetRole.Additional)
                {
                    result[index] = result[index - 1];
                    result[index - 1] = entry;
                }
                else result[index] = entry;
                index++;
                { }
            }
            return (result);
            { }
        }

        public AttackTargetRole ResolveRole(AttackCellSelection selection, IReadOnlyList<CellCoord> occupiedCells)
        {
            if (selection == null)
                throw new ArgumentNullException(nameof(selection));
            if (occupiedCells == null)
                throw new ArgumentNullException(nameof(occupiedCells));
            return ResolveRole(selection.PrimaryCell,
                new HashSet<CellCoord>(selection.DesignatedCells.ToArray()),
                new HashSet<CellCoord>(selection.AdditionalCells.ToArray()), occupiedCells);
        }

        private static AttackTargetRole ResolveRole(CellCoord? primary, HashSet<CellCoord> designated,
            HashSet<CellCoord> additional, IReadOnlyList<CellCoord> occupiedCells)
        {
            AttackTargetRole role = AttackTargetRole.None;
            for (int i = 0; i < occupiedCells.Count; i++)
            {
                CellCoord cell = occupiedCells[i];
                if (primary.HasValue && cell == primary.Value)
                    return AttackTargetRole.Primary;
                if (designated.Contains(cell))
                    role = AttackTargetRole.Designated;
                else if (additional.Contains(cell) && role == AttackTargetRole.None)
                    role = AttackTargetRole.Additional;
            }
            return role;
        }
    }
}
