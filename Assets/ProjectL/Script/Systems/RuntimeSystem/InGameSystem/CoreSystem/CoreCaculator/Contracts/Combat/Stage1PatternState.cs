using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum Stage1RoarPhase
    {
        Wave, StompPending, AwaitingWarning, Warned
    }

    /// <summary>소비한 체력 경계와 준비 중인 포효를 보관한다. 현재 음파 열은 기존 음파 예약이 소유한다.</summary>
    public sealed class Stage1PatternState
    {
        internal const int UpperThresholdBit = 1;
        internal const int LowerThresholdBit = 2;
        public static Stage1PatternState Empty { get; } = new(0, Stage1RoarPhase.Wave, Stage1RoarReservation.Empty);
        public int ConsumedThresholdMask { get; }
        public Stage1RoarPhase Phase { get; }
        internal Stage1RoarReservation LockedRoar { get; }
        public Stage1RoarReservation Roar => Phase == Stage1RoarPhase.Warned ? LockedRoar : Stage1RoarReservation.Empty;

        private Stage1PatternState(int mask, Stage1RoarPhase phase, Stage1RoarReservation roar)
        {
            ConsumedThresholdMask = mask;
            Phase = phase;
            LockedRoar = roar;
        }

        public Stage1PatternState ObserveCrossings(int mask)
        {
            if ((mask & ~(UpperThresholdBit | LowerThresholdBit)) != 0) throw new ArgumentOutOfRangeException(nameof(mask));
            int consumed = mask | ConsumedThresholdMask;
            if (consumed == ConsumedThresholdMask) return this;
            return new Stage1PatternState(consumed, Phase == Stage1RoarPhase.Wave ? Stage1RoarPhase.StompPending : Phase, LockedRoar);
        }

        public Stage1PatternState AfterStomp(Stage1RoarReservation lockedRoar)
        {
            if (Phase != Stage1RoarPhase.StompPending) throw new InvalidOperationException("예약된 발구르기가 필요합니다.");
            if (lockedRoar == null) throw new ArgumentNullException(nameof(lockedRoar));
            if (!lockedRoar.IsActive) throw new ArgumentException("발구르기 때 확정한 포효 범위가 필요합니다.", nameof(lockedRoar));
            return new Stage1PatternState(ConsumedThresholdMask, Stage1RoarPhase.AwaitingWarning, lockedRoar);
        }

        public Stage1PatternState Advertise()
        {
            if (Phase != Stage1RoarPhase.AwaitingWarning)
                throw new InvalidOperationException("발구르기 다음 플레이어 턴에만 포효를 예고할 수 있습니다.");
            return new Stage1PatternState(ConsumedThresholdMask, Stage1RoarPhase.Warned, LockedRoar);
        }

        public Stage1PatternState FinishRoar()
        {
            if (Phase != Stage1RoarPhase.Warned) throw new InvalidOperationException("소비할 포효 예고가 없습니다.");
            return new Stage1PatternState(ConsumedThresholdMask, Stage1RoarPhase.Wave, Stage1RoarReservation.Empty);
        }

        public bool SameValues(Stage1PatternState other) => ReferenceEquals(this, other) ||
            other != null && ConsumedThresholdMask == other.ConsumedThresholdMask && Phase == other.Phase && LockedRoar.SameValues(other.LockedRoar);
    }
}
