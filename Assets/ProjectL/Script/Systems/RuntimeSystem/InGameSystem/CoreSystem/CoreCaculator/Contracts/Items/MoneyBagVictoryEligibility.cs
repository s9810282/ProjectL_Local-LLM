using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    internal static class MoneyBagVictoryEligibility
    {
        internal static (EntityId HolderId, int ItemKey, MoneyBagItemSpec Spec, int BonusGold)? FindHolder(
            IEnumerable<CharacterCombatFacts> holders, IReadOnlyList<ItemDefinition> definitions, int totalKillGold,
            IReadOnlyDictionary<EntityId, CharacterCombatFacts> finalCharacters = null)
        {
            CharacterCombatFacts winner = null;
            MoneyBagItemSpec winningSpec = null;
            foreach (var holder in holders)
            {
                // 게시 검증에서도 종료 정리 전 슬롯과 승리 시점의 위치·생존 상태로 같은 후보를 고른다.
                var atVictory = finalCharacters != null && finalCharacters.TryGetValue(holder.EntityId, out var final)
                    ? final : holder;
                if (atVictory.Area != CharacterRuntimeArea.Field || atVictory.Health.IsDead || atVictory.Owner != Owner.Player ||
                    holder.Items.EquippedItemKey is not int key ||
                    definitions.FirstOrDefault(item => item.Key == key)?.Effect is not MoneyBagItemSpec spec)
                    continue;

                if (winner == null || TakesPriority(holder, spec, winner, winningSpec))
                {
                    winner = holder;
                    winningSpec = spec;
                }
            }
            if (winner == null) return null;
            int eligibleGold = totalKillGold - winner.Items.MoneyBagKillGoldAtEquip;
            return (winner.EntityId, winner.Items.EquippedItemKey.Value, winningSpec, winningSpec.BonusGold(eligibleGold));
        }

        internal static bool IsEligibleOutcome(CombatCommandInput input, StageOutcomeSnapshot outcome)
        {
            if (outcome.Outcome != StageOutcome.Victory) return false;
            var objectiveReason = input.State.Objective.Kind == BattleObjectiveKind.DesignatedBossDefeated
                ? StageOutcomeReason.DesignatedBossDefeated : StageOutcomeReason.EnemyHeadquartersDestroyed;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DevelopmentVictoryCommand.Matches(input, outcome)) return true;
#endif
            return outcome.Reason == objectiveReason;
        }

        private static bool TakesPriority(CharacterCombatFacts holder, MoneyBagItemSpec spec,
            CharacterCombatFacts current, MoneyBagItemSpec currentSpec)
        {
            if (spec.Multiplier != currentSpec.Multiplier)
                return spec.Multiplier > currentSpec.Multiplier;
            if (holder.Items.MoneyBagKillGoldAtEquip != current.Items.MoneyBagKillGoldAtEquip)
                return holder.Items.MoneyBagKillGoldAtEquip < current.Items.MoneyBagKillGoldAtEquip;
            return holder.EntityId.CompareTo(current.EntityId) < 0;
        }
    }
}
