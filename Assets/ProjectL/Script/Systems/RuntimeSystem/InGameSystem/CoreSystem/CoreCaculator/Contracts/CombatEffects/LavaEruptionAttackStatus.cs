using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects
{
    /// <summary>다음 자기 진영 시작을 기다린 뒤 정해진 자기 진영 종료 횟수 동안 유지하는 분출 공격 배율이다.</summary>
    public sealed class LavaEruptionAttackStatus : AppliedStatus
    {
        public int MultiplierPercent { get; }
        public int WindowOwnTurns { get; }
        public int RemainingOwnTurnEnds { get; }
        public bool IsActive { get; }
        public override StatusEffectLifetimeKind Lifetime => StatusEffectLifetimeKind.NextOwnTurnWindow;

        public LavaEruptionAttackStatus(EffectOriginKey origin, int multiplierPercent, int windowOwnTurns,
            bool isActive = false, int? remainingOwnTurnEnds = null) : base(StatusEffectKey.LavaEruptionAttack, origin)
        {
            if (multiplierPercent <= 100) throw new ArgumentOutOfRangeException(nameof(multiplierPercent));
            if (windowOwnTurns < 1) throw new ArgumentOutOfRangeException(nameof(windowOwnTurns));
            int remaining = remainingOwnTurnEnds ?? windowOwnTurns;
            if (remaining < 1 || remaining > windowOwnTurns || !isActive && remaining != windowOwnTurns)
                throw new ArgumentOutOfRangeException(nameof(remainingOwnTurnEnds));
            MultiplierPercent = multiplierPercent;
            WindowOwnTurns = windowOwnTurns;
            RemainingOwnTurnEnds = remaining;
            IsActive = isActive;
        }

        public override bool SameValues(AppliedStatus other) => other is LavaEruptionAttackStatus status &&
            Origin == status.Origin && MultiplierPercent == status.MultiplierPercent && WindowOwnTurns == status.WindowOwnTurns &&
            RemainingOwnTurnEnds == status.RemainingOwnTurnEnds && IsActive == status.IsActive;
    }
}
