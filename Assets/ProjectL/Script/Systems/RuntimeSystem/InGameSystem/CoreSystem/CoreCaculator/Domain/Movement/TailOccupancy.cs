using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Movement
{
    internal static class TailOccupancy
    {
        /// <summary>진입 판정 시점의 보스 생존 사실로 꼬리 칸을 읽는다. 지형과 점유 원본을 바꾸지 않는다.</summary>
        internal static CellCoord? Cell(CombatCommandState state, IEnumerable<CharacterCombatFacts> characters)
            => TailBossGeometry.TryGetExposedTail(state.TailBossPattern, characters, out var cell) ? cell : (CellCoord?)null;
    }
}
