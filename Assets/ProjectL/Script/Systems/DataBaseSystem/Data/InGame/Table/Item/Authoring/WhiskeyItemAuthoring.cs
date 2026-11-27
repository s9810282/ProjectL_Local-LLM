using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;
namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class WhiskeyItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int triggerHealthPercent = 50;
        [SerializeField, Min(1)] private int healPercent = 10;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new WhiskeyItemSpec(triggerHealthPercent, healPercent);
            return (spec, $"피해로 체력을 잃고 살아남았을 때, 남은 체력이 최대 체력의 {spec.TriggerHealthPercent}% 이하면 최대 체력의 {spec.HealPercent}%를 회복합니다.");
        }
    }
}
