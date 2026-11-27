using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 장애물 타수의 표시 규칙 한 곳입니다(기둥·플랫폼 View 설계 PP2, 2판 Q-PP3 B). 장애물은 체력이 아니라 타수(남은/필요)로 보이고,
    /// 구조물 사실의 <c>Health</c>는 장애물에서 생존(1/1·0/1)만이라 쓰지 않습니다. 일반 구조물은 지금 체력 그대로입니다.
    /// HUD 체력 바·체력 숫자·피격 숫자("-N")·공격 미리보기 예상 값이 이 규칙을 부릅니다.
    /// </summary>
    internal static class CombatObstacleHits
    {
        /// <summary>타수로 보이는 장애물인지입니다(Core가 타수 내구도를 준 구조물).</summary>
        internal static bool IsObstacle(StructureCombatFacts structure) =>
            (structure ?? throw new ArgumentNullException(nameof(structure))).ObstacleDurability != null;

        /// <summary>표시할 지금 값입니다. 장애물 = 남은 타수, 그 밖 = 지금 체력입니다.</summary>
        internal static int Current(StructureCombatFacts structure) =>
            IsObstacle(structure) ? structure.ObstacleDurability.RemainingHits : structure.Health.CurrentHealth;

        /// <summary>표시할 최대 값입니다. 장애물 = 필요 타수, 그 밖 = 최대 체력입니다.</summary>
        internal static int Maximum(StructureCombatFacts structure) =>
            IsObstacle(structure) ? structure.ObstacleDurability.RequiredHits : structure.Health.MaxHealth;

        /// <summary>타수 바뀜 사건 하나에서 잃은 타수입니다(피해 0 맞음도 1타). 0 이하면 숫자를 내지 않습니다.</summary>
        internal static int LostBy(CombatObstacleDurabilityEvent e)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            ObstacleDurabilitySnapshot before = e.Expected.ObstacleDurability;
            ObstacleDurabilitySnapshot after = e.Final.ObstacleDurability;
            if (before == null || after == null) return 0;
            return before.RemainingHits - after.RemainingHits;
        }

        /// <summary>
        /// 공격 미리보기의 예상 값을 타수로 바꿉니다. Core 미리보기는 장애물 예상 체력을 생존(0/1)으로만 주므로, 파괴 예상이면 0, 아니면 한 타 줄어든 값(최소 1)입니다.
        /// 여러 타를 한 번에 잃는 공격은 결과 재생이 실제 타수를 보입니다.
        /// </summary>
        internal static int PreviewOf(int projectedHealth, int remainingHits) =>
            projectedHealth <= 0 ? 0 : Math.Max(1, remainingHits - 1);
    }
}
