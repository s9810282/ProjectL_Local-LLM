using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Definitions
{
    public sealed class SoundWaveTraitDefinition : TraitDefinition
    {
        public int Damage { get; }
        public int DistanceCells { get; }

        public SoundWaveTraitDefinition(int damage, int distanceCells) : base(TraitKey.SoundWave)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (distanceCells < 1) throw new ArgumentOutOfRangeException(nameof(distanceCells));
            Damage = damage;
            DistanceCells = distanceCells;
        }
    }
}
