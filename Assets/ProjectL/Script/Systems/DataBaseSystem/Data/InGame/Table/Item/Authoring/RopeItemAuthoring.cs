using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using UnityEngine;
namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Item.Authoring
{
    [System.Serializable]
    internal sealed class RopeItemAuthoring : ItemEffectAuthoring
    {
        [SerializeField, Min(1)] private int bindTurns = 1;

        public override (ItemEffectSpec Spec, string Description) Export()
        {
            var spec = new RopeItemSpec(bindTurns);
            return (spec, $"일반 공격이나 스킬 공격으로 직접 맞힌 적 중 살아남은 가장 가까운 적에게 {spec.BindTurns}턴 동안 속박을 부여합니다.");
        }
    }
}
