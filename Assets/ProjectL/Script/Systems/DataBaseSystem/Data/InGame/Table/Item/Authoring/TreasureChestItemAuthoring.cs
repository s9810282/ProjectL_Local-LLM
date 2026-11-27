using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class TreasureChestItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Range(1, 100)] private int healPercent = 100;
        [SerializeField, Min(1)] private int defenseBonus = 5;
        [SerializeField, Min(1)] private int barrierCharges = 1;
        [SerializeField, Range(1, 100)] private int selfDamagePercent = 70;
        [SerializeField, Min(0)] private int defenseOverride = 0;
        [SerializeField, Min(0)] private int healWeight = 1;
        [SerializeField, Min(0)] private int defenseBonusWeight = 1;
        [SerializeField, Min(0)] private int barrierWeight = 1;
        [SerializeField, Min(0)] private int selfDamageWeight = 1;
        [SerializeField, Min(0)] private int defenseOverrideWeight = 1;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new TreasureChestItemSpec(healPercent, defenseBonus, barrierCharges, selfDamagePercent,
                defenseOverride, new[] { healWeight, defenseBonusWeight, barrierWeight, selfDamageWeight, defenseOverrideWeight });
            var outcomes = new[]
            {
                $"최대 체력의 {spec.HealPercent}%만큼 회복",
                $"전투가 끝날 때까지 물리 방어력 {spec.DefenseBonus} 증가",
                $"피해를 한 번씩 막는 방벽 {spec.BarrierCharges}회",
                $"최대 체력의 {spec.SelfDamagePercent}%만큼 자신에게 피해",
                $"전투가 끝날 때까지 최종 물리 방어력 {spec.DefenseOverride} 고정"
            };

            var availableOutcomes = new List<string>();
            for (int i = 0; i < outcomes.Length; i++)
            {
                int weight = spec.Weights[i];
                if (weight > 0)
                    availableOutcomes.Add($"{outcomes[i]} (가중치 {weight})");
            }

            return (spec, "자신의 진영 턴이 끝날 때 아래 효과 중 하나가 발동합니다.\n" + string.Join("\n", availableOutcomes));
        }
    }
}
