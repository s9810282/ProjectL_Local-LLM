using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class SoupItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Range(1, 100)] private int healPercent = 30;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new SoupItemSpec(healPercent);
            return (spec, $"일반 공격이나 스킬 공격으로 적을 직접 맞히면, 그 적들이 실제로 잃은 체력 합계의 {spec.HealPercent}%만큼 체력을 회복합니다.");
        }
    }
}
