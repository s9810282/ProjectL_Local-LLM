using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits
{
    public sealed class SoundWaveTraitSpec : TraitSpec
    {
        public int Damage { get; }
        public int DistanceCells { get; }

        public SoundWaveTraitSpec(int damage, int distanceCells) : base(TraitKey.SoundWave)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (distanceCells < 1) throw new ArgumentOutOfRangeException(nameof(distanceCells));
            Damage = damage;
            DistanceCells = distanceCells;
        }

        protected override bool SameValuesCore(TraitSpec other) =>
            other is SoundWaveTraitSpec wave && Damage == wave.Damage && DistanceCells == wave.DistanceCells;
    }
}
