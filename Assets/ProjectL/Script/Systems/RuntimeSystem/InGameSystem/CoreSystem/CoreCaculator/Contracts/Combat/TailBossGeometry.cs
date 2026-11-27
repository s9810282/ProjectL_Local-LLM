using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum AttackContactPart
    {
        Body = 0,
        Tail = 1
    }

    /// <summary>공격과 점유가 같은 패턴 사실에서 노출된 꼬리 칸을 읽는다.</summary>
    public static class TailBossGeometry
    {
        public static bool TryGetExposedTail(TailBossPatternState pattern, CharacterCombatFacts owner,
            out CellCoord cell)
        {
            cell = default;
            if (pattern?.Phase != TailBossPatternPhase.Exposed || !pattern.LockedCenter.HasValue ||
                owner == null || owner.EntityId != pattern.BossId || owner.Area != CharacterRuntimeArea.Field ||
                owner.Health.IsDead)
                return false;
            cell = pattern.LockedCenter.Value;
            return true;
        }

        public static bool TryGetExposedTail(TailBossPatternState pattern, IEnumerable<CharacterCombatFacts> characters,
            out CellCoord cell)
        {
            if (pattern?.Phase == TailBossPatternPhase.Exposed)
                foreach (var character in characters)
                    if (character.EntityId == pattern.BossId)
                        return TryGetExposedTail(pattern, character, out cell);
            cell = default;
            return false;
        }
    }
}
