using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;
namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class LanternItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int defensePenalty = 5;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new LanternItemSpec(defensePenalty);
            return (spec, $"적의 일반 공격이나 스킬 공격에 맞고 살아남으면 전투가 끝날 때까지 공격자의 물리 방어력이 {spec.DefensePenalty} 감소합니다.");
        }
    }
}
