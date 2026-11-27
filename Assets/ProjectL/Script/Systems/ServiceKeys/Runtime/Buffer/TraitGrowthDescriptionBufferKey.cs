using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.TraitGrowthView;

namespace ProjectL.Systems.ServiceKeys.Runtime.Buffer
{
    internal static class TraitGrowthDescriptionBufferKey
    {
        public static readonly SystemGroupKey<ITraitGrowthDescriptionReadSink> Read = new(nameof(Read));
    }
}
