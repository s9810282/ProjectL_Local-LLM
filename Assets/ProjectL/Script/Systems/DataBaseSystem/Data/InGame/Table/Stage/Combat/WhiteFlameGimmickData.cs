using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat
{
    public sealed class WhiteFlameGimmickData
    {
        public WhiteFlameGimmickSpec Spec { get; }

        public WhiteFlameGimmickData(int flameCount, IReadOnlyList<CellCoord> startingCells)
        {
            Spec = new WhiteFlameGimmickSpec(flameCount, startingCells);
        }
    }
}
