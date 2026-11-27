using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public static class TailBossBodyAdmission
    {
        public static bool IsDefinition(UnitSpec unit) =>
            unit.Behavior.IsDebuffImmune && !unit.HasTrait(TraitKey.SoundWave) &&
            FixedBossBodyAdmission.HasFixedSquare(unit);

        internal static bool IsSquare(CellCoord anchor, IReadOnlyList<CellCoord> cells) =>
            FixedBossBodyAdmission.IsSquare(anchor, cells);
    }
}
