using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits
{
    /// <summary>음파 장착 표식이다. 피해와 거리는 전투 정의에서 읽는다.</summary>
    public sealed class SoundWaveTraitStatusSnapshot : TraitStatusSnapshot
    {
        public SoundWaveTraitStatusSnapshot() : base(TraitKey.SoundWave)
        {
        }
        public override bool SameValues(TraitStatusSnapshot other) => other is SoundWaveTraitStatusSnapshot;
    }
}
