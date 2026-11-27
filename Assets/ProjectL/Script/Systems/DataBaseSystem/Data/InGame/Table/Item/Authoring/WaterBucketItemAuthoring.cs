using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class WaterBucketItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int opposingTurnEnds = 2;
        [SerializeField, Range(1, 100)] private int shieldPercent = 50;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new WaterBucketItemSpec(opposingTurnEnds, shieldPercent);
            return (spec, $"상대 진영의 턴이 {spec.OpposingTurnEnds}번 끝나면 최대 체력의 {spec.ShieldPercent}%만큼 보호막을 얻습니다. 그 전에 피해로 체력을 잃으면 물양동이를 잃습니다.");
        }
    }
}
