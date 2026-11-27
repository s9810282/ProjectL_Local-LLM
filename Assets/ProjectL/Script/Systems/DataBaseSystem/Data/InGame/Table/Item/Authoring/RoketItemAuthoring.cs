using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;
namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class RoketItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int triggerDamagePercent = 20;
        [SerializeField, Min(1)] private int reductionPercent = 50;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new RoketItemSpec(triggerDamagePercent, reductionPercent);
            return (spec, $"적의 일반 공격이나 스킬 공격으로 최대 체력의 {spec.TriggerDamagePercent}% 이상 피해를 받으면 받는 피해가 {spec.ReductionPercent}% 감소합니다.");
        }
    }
}
