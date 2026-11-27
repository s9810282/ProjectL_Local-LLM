using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class LuckyCoinItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int survivalHealth = 1;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new LuckyCoinItemSpec(survivalHealth);
            return (spec, $"적의 일반 공격이나 스킬 공격으로 쓰러질 피해를 받으면, 체력을 최대 {spec.SurvivalHealth} HP 남기고 살아남습니다.");
        }
    }
}
