using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.Definitions;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Traits.States;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.Traits
{
    internal sealed class SoundWaveTraitDefinitionFactory : ITraitDefinitionFactory
    {
        public TraitKey TraitKey => TraitKey.SoundWave;
        public Type SpecType => typeof(SoundWaveTraitSpec);
        public Type DefinitionType => typeof(SoundWaveTraitDefinition);

        public TraitDefinition BuildDefinition(TraitSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (spec is not SoundWaveTraitSpec wave)
                throw new ArgumentException("음파 특성 명세가 필요합니다.", nameof(spec));
            return new SoundWaveTraitDefinition(wave.Damage, wave.DistanceCells);
        }
    }

    internal sealed class SoundWaveRuntimeStateFactory : ITraitRuntimeStateFactory
    {
        public TraitKey TraitKey => TraitKey.SoundWave;
        public Type DefinitionType => typeof(SoundWaveTraitDefinition);
        public Type RuntimeStateType => typeof(SoundWaveRuntimeState);

        public TraitRuntimeState BuildRuntimeState(TraitDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (definition is not SoundWaveTraitDefinition)
                throw new ArgumentException("음파 특성 정의가 필요합니다.", nameof(definition));
            return new SoundWaveRuntimeState();
        }
    }
}
