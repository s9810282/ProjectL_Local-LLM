using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public static class FixedBossBodyAdmission
    {
        private const int Side = 3;

        internal static bool HasFixedSquare(UnitSpec unit) =>
            unit.Role == UnitRole.Regular && unit.OwnerEligibility != UnitOwnerEligibility.PlayerOnly &&
            !unit.Behavior.CanMoveVoluntarily && !unit.Behavior.CanBasicAttack && unit.Behavior.IsForcedMovementImmune &&
            unit.FootprintWidth == Side && unit.FootprintHeight == Side &&
            IsSquare(CellCoord.Zero, unit.FootprintLocalCells.ToArray());

        internal static bool IsSoundWaveBoss(UnitSpec unit) =>
            unit.HasTrait(TraitKey.SoundWave) && !unit.HasTrait(TraitKey.Roar) && unit.OwnerEligibility == UnitOwnerEligibility.EnemyOnly &&
            unit.CategoryKey == CategoryKey.Boss && HasFixedSquare(unit);

        public static bool SupportsDefinition(UnitSpec unit) =>
            TailBossBodyAdmission.IsDefinition(unit) || IsSoundWaveBoss(unit);

        // 정사각형 전체를 채우므로 회전 후에도 기준 칸과 점유 집합은 같다.
        internal static bool IsSquare(CellCoord anchor, IReadOnlyList<CellCoord> cells)
        {
            if (cells.Count != Side * Side) return false;
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    if (!cells.Contains(anchor + new CellCoord(x, y))) return false;
            return true;
        }

        internal static bool SupportsFieldUnit(CombatCommandInput input, CharacterCombatFacts unit)
        {
            bool tailBoss = input.State.TailBossPattern?.BossId == unit.EntityId;
            bool designated = input.State.Objective.TargetEntityId == unit.EntityId;
            if (!tailBoss && unit.OccupiedCells.Count == 1)
                return !designated || !input.Profiles.Any(p => p.Definition.Key == unit.CharacterKey && p.IsSoundWaveBoss);
            if (unit.Owner != Owner.Enemy || !unit.Anchor.HasValue || !IsSquare(unit.Anchor.Value, unit.OccupiedCells))
                return false;

            if (tailBoss)
                return input.Battle?.TailBossPatternSpec != null && input.Profiles.Any(p =>
                    !p.OwnedId.HasValue && p.Definition.Key == unit.CharacterKey &&
                    !p.IsSoundWaveBoss && p.Definition.FootprintLocalCells.Length == Side * Side);

            return designated && input.State.TailBossPattern == null && input.Profiles.Any(p =>
                !p.OwnedId.HasValue && p.Definition.Key == unit.CharacterKey && p.IsSoundWaveBoss);
        }
    }
}
