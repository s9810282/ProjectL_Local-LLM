using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait
{
    /// <summary>음파의 피해와 밀어낼 칸 수를 입력한다.</summary>
    [Serializable]
    internal sealed class SoundWaveTraitAuthoring : UnitTraitAuthoring
    {
        [SerializeField, Min(0)] private int damage = 5;
        [SerializeField, Min(1)] private int distanceCells = 2;

        internal override UnitTraitData ToData() => new SoundWaveTraitData(damage, distanceCells);
    }
}
