using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;

namespace ProjectL.Systems.ServiceKeys.Runtime.Buffer
{
    internal static class ItemDescriptionBufferKey
    {
        public static readonly SystemGroupKey<IItemDescriptionReadSink> Read = new(nameof(Read));
    }
}
