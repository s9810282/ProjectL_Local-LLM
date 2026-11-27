using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum CombatMovementAgency
    {
        Voluntary = 1,
        Forced = 2
    }

    /// <summary>실제 이동을 결정한 원인이다. 이동이 만든 특성 효과와는 구분한다.</summary>
    public sealed class CombatMovementCause
    {
        public CombatMovementAgency Agency { get; }
        public TraitKey? TraitKey { get; }
        internal CombatTailSweepEvent TailSweep { get; }
        internal CombatStage1RoarImpactEvent Stage1Roar { get; }
        internal StaticTerrainFact QuicksandEntry { get; }

        private CombatMovementCause(StaticTerrainFact entry) : this(CombatMovementAgency.Forced)
        {
            if (entry?.Kind != StaticTerrainKind.Quicksand)
                throw new ArgumentException("모래지옥 강제 이동에는 입구 지형이 필요합니다.", nameof(entry));
            QuicksandEntry = entry;
        }

        public static CombatMovementCause ForQuicksand(StaticTerrainFact entry) => new CombatMovementCause(entry);

        internal CombatMovementCause(CombatStage1RoarImpactEvent roar) : this(CombatMovementAgency.Forced)
        {
            Stage1Roar = roar ?? throw new ArgumentNullException(nameof(roar));
        }

        internal CombatMovementCause(CombatTailSweepEvent sweep) : this(CombatMovementAgency.Forced)
        {
            TailSweep = sweep ?? throw new ArgumentNullException(nameof(sweep));
        }

        public CombatMovementCause(CombatMovementAgency agency, TraitKey? traitKey = null)
        {
            if (!Enum.IsDefined(typeof(CombatMovementAgency), agency))
                throw new ArgumentOutOfRangeException(nameof(agency));
            if (traitKey.HasValue && (traitKey.Value == default(TraitKey) || !Enum.IsDefined(typeof(TraitKey), traitKey.Value)))
                throw new ArgumentOutOfRangeException(nameof(traitKey));
            Agency = agency;
            TraitKey = traitKey;
        }
    }
}
