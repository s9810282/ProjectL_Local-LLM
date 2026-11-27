using System;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>이미 부여된 보호 충전이 피해 한 번을 막았습니다.</summary>
    public sealed class CombatBarrierChargeConsumedEvent : CombatEvent
    {
        public EntityId RecipientId => Change.Final.EntityId;
        public EffectOriginKey EffectOrigin { get; }
        public CombatDamageOrigin DamageOrigin => Change.Origin;
        public int PreviousCharges { get; }
        public int RemainingCharges => PreviousCharges - 1;
        public int PreventedDamage { get; }
        internal CombatTraitStateEvent Change { get; }

        public CombatBarrierChargeConsumedEvent(CombatTraitStateEvent change, EffectOriginKey effectOrigin, int preventedDamage)
            : base(CombatEventKind.BarrierChargeConsumed)
        {
            if (preventedDamage < 1) throw new ArgumentOutOfRangeException(nameof(preventedDamage));
            Change = change ?? throw new ArgumentNullException(nameof(change));
            EffectOrigin = effectOrigin;
            PreventedDamage = preventedDamage;
            PreviousCharges = change.Expected.StatusEffects.Entries.OfType<BarrierChargeStatus>()
                .SingleOrDefault(s => s.Origin == effectOrigin)?.RemainingCharges ?? 0;
            int remaining = change.Final.StatusEffects.Entries.OfType<BarrierChargeStatus>()
                .SingleOrDefault(s => s.Origin == effectOrigin)?.RemainingCharges ?? 0;
            if (change.Origin == null || PreviousCharges < 1 || remaining != RemainingCharges)
                throw new ArgumentException("보호 충전 하나가 줄어든 피해 발생 및 상태 근거가 필요합니다.", nameof(change));
        }
    }
}
