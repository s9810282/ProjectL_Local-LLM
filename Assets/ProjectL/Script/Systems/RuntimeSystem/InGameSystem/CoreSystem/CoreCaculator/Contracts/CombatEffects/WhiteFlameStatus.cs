namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects
{
    /// <summary>보호와 고정 사거리는 획득 즉시 적용하고, 획득 이후 시작한 자기 진영 턴의 종료만 센다.</summary>
    public sealed class WhiteFlameStatus : AppliedStatus
    {
        public int RemainingOwnTurnEnds { get; }
        public bool HasStartedOwnTurn { get; }
        public override StatusEffectLifetimeKind Lifetime => StatusEffectLifetimeKind.NextOwnTurnWindow;

        public WhiteFlameStatus(EffectOriginKey origin) : this(origin, 2, false) { }

        private WhiteFlameStatus(EffectOriginKey origin, int remaining, bool started)
            : base(StatusEffectKey.WhiteFlame, origin)
        {
            RemainingOwnTurnEnds = remaining;
            HasStartedOwnTurn = started;
        }

        public WhiteFlameStatus BeginOwnTurn() => HasStartedOwnTurn ? this :
            new WhiteFlameStatus(Origin.Value, RemainingOwnTurnEnds, true);

        public WhiteFlameStatus EndOwnTurn() => !HasStartedOwnTurn ? this :
            RemainingOwnTurnEnds == 1 ? null : new WhiteFlameStatus(Origin.Value, RemainingOwnTurnEnds - 1, false);

        public override bool SameValues(AppliedStatus other) => other is WhiteFlameStatus status &&
            Origin == status.Origin && RemainingOwnTurnEnds == status.RemainingOwnTurnEnds && HasStartedOwnTurn == status.HasStartedOwnTurn;
    }
}
