using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum TailBossPatternPhase
    {
        AwaitWarning,
        Warning,
        Exposed,
        Finished
    }

    /// <summary>꼬리 보스의 진행값이다. 꼬리 점유는 국면과 중심, 보스 생존에서 계산한다.</summary>
    public sealed class TailBossPatternState
    {
        public EntityId BossId { get; }
        public TailBossPatternPhase Phase { get; }
        public CellCoord? LockedCenter { get; }
        public uint ConsumedThresholdMask { get; }
        public bool PendingSweep { get; }
        public long? ExposureSequence { get; }
        public long LastProcessedControllerTurnSequence { get; }

        public TailBossPatternState(EntityId bossId, TailBossPatternPhase phase = TailBossPatternPhase.AwaitWarning,
            CellCoord? lockedCenter = null, uint consumedThresholdMask = 0, bool pendingSweep = false,
            long lastProcessedControllerTurnSequence = 0)
            : this(bossId, phase, lockedCenter, consumedThresholdMask, pendingSweep, lastProcessedControllerTurnSequence, null)
        {
        }

        public TailBossPatternState(EntityId bossId, TailBossPatternPhase phase, CellCoord? lockedCenter,
            uint consumedThresholdMask, bool pendingSweep, long lastProcessedControllerTurnSequence, long? exposureSequence)
        {
            if (bossId.IsEmpty) throw new ArgumentException("패턴에 결합된 보스 ID가 필요합니다.", nameof(bossId));
            if (!Enum.IsDefined(typeof(TailBossPatternPhase), phase)) throw new ArgumentOutOfRangeException(nameof(phase));
            if (lastProcessedControllerTurnSequence < 0) throw new ArgumentOutOfRangeException(nameof(lastProcessedControllerTurnSequence));
            if (lockedCenter.HasValue && phase is TailBossPatternPhase.AwaitWarning or TailBossPatternPhase.Finished)
                throw new ArgumentException("전조 대기 또는 종료 상태에는 고정 중심이 없어야 합니다.", nameof(lockedCenter));
            if (pendingSweep && (phase == TailBossPatternPhase.Finished || consumedThresholdMask == 0))
                throw new ArgumentException("휩쓸기 예약은 소모한 임계값이 있고 전투가 진행 중일 때만 유효합니다.", nameof(pendingSweep));

            bool exposesTail = phase == TailBossPatternPhase.Exposed && lockedCenter.HasValue;
            if (exposureSequence.HasValue && (!exposesTail || exposureSequence < 0 || exposureSequence > lastProcessedControllerTurnSequence))
                throw new ArgumentOutOfRangeException(nameof(exposureSequence));
            ExposureSequence = exposesTail ? exposureSequence ?? lastProcessedControllerTurnSequence : null;
            BossId = bossId;
            Phase = phase;
            LockedCenter = lockedCenter;
            ConsumedThresholdMask = consumedThresholdMask;
            PendingSweep = pendingSweep;
            LastProcessedControllerTurnSequence = lastProcessedControllerTurnSequence;
        }

        /// <summary>전투 종료 시 꼬리 노출과 예약을 지우고 통과한 임계값은 보존한다.</summary>
        public TailBossPatternState Finish() => Phase == TailBossPatternPhase.Finished ? this :
            new TailBossPatternState(BossId, TailBossPatternPhase.Finished, consumedThresholdMask: ConsumedThresholdMask,
                lastProcessedControllerTurnSequence: LastProcessedControllerTurnSequence);

        public bool SameValues(TailBossPatternState other) =>
            other != null && BossId == other.BossId && Phase == other.Phase && LockedCenter == other.LockedCenter &&
            ConsumedThresholdMask == other.ConsumedThresholdMask && PendingSweep == other.PendingSweep && ExposureSequence == other.ExposureSequence &&
            LastProcessedControllerTurnSequence == other.LastProcessedControllerTurnSequence;
    }
}
