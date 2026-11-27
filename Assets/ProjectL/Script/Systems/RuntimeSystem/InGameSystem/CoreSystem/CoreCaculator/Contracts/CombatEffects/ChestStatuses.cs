using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects
{
    public sealed class DefenseIncreaseStatus : AppliedStatus
    {
        public int Amount { get; }
        public override StatusEffectLifetimeKind Lifetime => StatusEffectLifetimeKind.BattleEnd;

        public DefenseIncreaseStatus(EffectOriginKey origin, int amount) : base(StatusEffectKey.DefenseIncrease, origin)
        {
            if (origin.Kind != EffectOwnerKind.Item) throw new ArgumentException("아이템 출처가 필요합니다.", nameof(origin));
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Amount = amount;
        }

        public override bool SameValues(AppliedStatus other) => other is DefenseIncreaseStatus status &&
            Origin == status.Origin && Amount == status.Amount;
    }

    public sealed class DefenseOverrideStatus : AppliedStatus
    {
        public int Value { get; }
        public override StatusEffectLifetimeKind Lifetime => StatusEffectLifetimeKind.BattleEnd;

        public DefenseOverrideStatus(EffectOriginKey origin, int value) : base(StatusEffectKey.DefenseOverride, origin)
        {
            if (origin.Kind != EffectOwnerKind.Item) throw new ArgumentException("아이템 출처가 필요합니다.", nameof(origin));
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            Value = value;
        }

        public override bool SameValues(AppliedStatus other) => other is DefenseOverrideStatus status &&
            Origin == status.Origin && Value == status.Value;
    }

    public sealed class BarrierChargeStatus : AppliedStatus
    {
        public int RemainingCharges { get; }
        public override StatusEffectLifetimeKind Lifetime => StatusEffectLifetimeKind.UntilReserveReturnOrDeath;

        public BarrierChargeStatus(EffectOriginKey origin, int remainingCharges) : base(StatusEffectKey.BarrierCharge, origin)
        {
            if (origin.Kind != EffectOwnerKind.Item) throw new ArgumentException("아이템 출처가 필요합니다.", nameof(origin));
            if (remainingCharges < 1) throw new ArgumentOutOfRangeException(nameof(remainingCharges));
            RemainingCharges = remainingCharges;
        }

        public override bool SameValues(AppliedStatus other) => other is BarrierChargeStatus status &&
            Origin == status.Origin && RemainingCharges == status.RemainingCharges;
    }
}
