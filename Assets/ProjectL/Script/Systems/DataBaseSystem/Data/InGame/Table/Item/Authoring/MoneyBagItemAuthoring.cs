using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class MoneyBagItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int multiplier = 2;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new MoneyBagItemSpec(multiplier);
            return (spec, $"필드에서는 직접 해제하거나 교체할 수 없습니다. 배치 중 소지자를 손패로 돌리면 가방으로 반환됩니다. 적 본부 또는 지정 보스 처치로 승리할 때 소지자가 필드에 살아 있으면, 장착 후 아군이 얻은 처치 골드가 {spec.Multiplier}배가 됩니다.");
        }
    }
}
