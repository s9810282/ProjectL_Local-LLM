using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects
{
    public sealed class FireStatus : AppliedStatus
    {
        public int Damage => 2;
        public int RemainingAffectedSideStarts { get; }
        public override StatusEffectLifetimeKind Lifetime => StatusEffectLifetimeKind.AffectedSideTurnStarts;

        public FireStatus(EffectOriginKey origin, int remainingAffectedSideStarts) : base(StatusEffectKey.Fire, origin)
        {
            if (remainingAffectedSideStarts < 1) throw new ArgumentOutOfRangeException(nameof(remainingAffectedSideStarts));
            RemainingAffectedSideStarts = remainingAffectedSideStarts;
        }

        /// <summary>잔여 횟수가 같으면 새 출처로 갱신하고, 기존 화상이 더 길면 유지한다.</summary>
        public bool CanReplace(FireStatus previous) => previous == null || RemainingAffectedSideStarts >= previous.RemainingAffectedSideStarts;

        public override bool SameValues(AppliedStatus other) => other is FireStatus status &&
            Origin == status.Origin && RemainingAffectedSideStarts == status.RemainingAffectedSideStarts;
    }
}
