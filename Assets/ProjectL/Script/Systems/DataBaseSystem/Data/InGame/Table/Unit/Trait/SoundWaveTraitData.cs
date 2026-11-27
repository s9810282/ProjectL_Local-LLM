using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Trait
{
    public sealed class SoundWaveTraitData : UnitTraitData
    {
        public override TraitKey TraitKey => TraitKey.SoundWave;
        public int Damage { get; }
        public int DistanceCells { get; }

        public SoundWaveTraitData(int damage, int distanceCells)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (distanceCells < 1) throw new ArgumentOutOfRangeException(nameof(distanceCells));
            Damage = damage;
            DistanceCells = distanceCells;
        }

        public override void Validate()
        {
            if (Damage < 0 || DistanceCells < 1)
                throw new InvalidOperationException("음파 피해는 0 이상, 밀어내는 거리는 1 이상이어야 합니다.");
        }
    }
}
