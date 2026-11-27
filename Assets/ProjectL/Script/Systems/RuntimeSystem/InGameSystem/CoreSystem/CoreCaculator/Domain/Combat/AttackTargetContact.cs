using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat
{
    /// <summary>피격 부위와 그 점유 칸을 같은 체력 소유자에 연결한다.</summary>
    internal readonly struct AttackTargetContact
    {
        internal EntityId Key { get; }
        internal AttackContactPart Part { get; }
        internal AttackTargetRole Value { get; }
        internal IReadOnlyList<CellCoord> OccupiedCells { get; }

        internal AttackTargetContact(EntityId owner, AttackContactPart part, IReadOnlyList<CellCoord> occupiedCells,
            AttackTargetRole role = AttackTargetRole.None)
        {
            Key = owner;
            Part = part;
            OccupiedCells = occupiedCells ?? throw new ArgumentNullException(nameof(occupiedCells));
            Value = role;
        }

        internal AttackTargetContact WithRole(AttackTargetRole role) => new(Key, Part, OccupiedCells, role);

        internal static IEnumerable<AttackTargetContact> Enumerate(IReadOnlyList<CharacterCombatFacts> characters,
            IReadOnlyList<StructureCombatFacts> structures, TailBossPatternState pattern)
        {
            foreach (var character in characters)
            {
                if (character == null) throw new ArgumentException("대상 사실은 null일 수 없습니다.", nameof(characters));
                yield return new AttackTargetContact(character.EntityId, AttackContactPart.Body, character.OccupiedCells);
                if (TailBossGeometry.TryGetExposedTail(pattern, character, out var tail))
                    yield return new AttackTargetContact(character.EntityId, AttackContactPart.Tail, Array.AsReadOnly(new[] { tail }));
            }
            foreach (var structure in structures)
            {
                if (structure == null) throw new ArgumentException("대상 사실은 null일 수 없습니다.", nameof(structures));
                yield return new AttackTargetContact(structure.EntityId, AttackContactPart.Body, structure.OccupiedCells);
            }
        }
    }
}
