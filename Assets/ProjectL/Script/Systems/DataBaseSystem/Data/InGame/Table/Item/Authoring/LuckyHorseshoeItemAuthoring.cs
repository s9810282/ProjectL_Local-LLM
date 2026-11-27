using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class LuckyHorseshoeItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Range(1, 100)] private int reductionPercent = 100;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new LuckyHorseshoeItemSpec(reductionPercent);
            return (spec, $"적의 일반 공격이나 스킬 공격으로 피해를 받을 때, 해당 타격의 피해를 {spec.ReductionPercent}% 줄입니다.");
        }
    }
}
