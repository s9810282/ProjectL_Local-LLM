using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum LavaEruptionGimmickStep
    {
        Warning,
        CycleSkipped,
        Resolved
    }

    public sealed class CombatLavaEruptionEvent : CombatEvent, IStageGimmickStateChange, IEnvironmentRandomEvidence
    {
        public LavaEruptionGimmickStep Step { get; }
        public StageGimmickBoundary Boundary { get; }
        public LavaEruptionGimmickState Expected { get; }
        public LavaEruptionGimmickState Final { get; }
        public IReadOnlyList<CellCoord> CancelledCenters { get; }
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }
        StageGimmickState IStageGimmickStateChange.FinalGimmick => Final;

        public CombatLavaEruptionEvent(LavaEruptionGimmickStep step, StageGimmickBoundary boundary,
            LavaEruptionGimmickState expected, LavaEruptionGimmickState final, IReadOnlyList<CellCoord> cancelledCenters,
            uint? expectedRandomState = null, uint? finalRandomState = null) : base(CombatEventKind.LavaEruptionAdvanced)
        {
            Expected = expected ?? throw new ArgumentNullException(nameof(expected));
            Final = final ?? throw new ArgumentNullException(nameof(final));
            var cancelled = (cancelledCenters ?? throw new ArgumentNullException(nameof(cancelledCenters))).ToArray();
            bool plans = step is LavaEruptionGimmickStep.Warning or LavaEruptionGimmickStep.CycleSkipped;
            if (!Enum.IsDefined(typeof(LavaEruptionGimmickStep), step) || expected.Id != final.Id ||
                boundary.Phase != (plans ? StageGimmickBoundaryPhase.Warning : StageGimmickBoundaryPhase.Scheduled) ||
                plans != expectedRandomState.HasValue || plans != finalRandomState.HasValue ||
                cancelled.Distinct().Count() != cancelled.Length || cancelled.Any(c => !expected.WarnedCenters.Contains(c)) ||
                plans && cancelled.Length != 0)
                throw new ArgumentException("분출 경계·취소·난수 근거가 잘못되었습니다.");
            Step = step;
            Boundary = boundary;
            CancelledCenters = Array.AsReadOnly(cancelled);
            ExpectedRandomState = expectedRandomState;
            FinalRandomState = finalRandomState;
        }
    }

    public readonly struct LavaEruptionTarget
    {
        public EntityId RecipientId { get; }
        public CellCoord SourceCenter { get; }
        public LavaEruptionTarget(EntityId recipientId, CellCoord sourceCenter)
        {
            if (recipientId.IsEmpty) throw new ArgumentException("수신자가 필요합니다.", nameof(recipientId));
            RecipientId = recipientId;
            SourceCenter = sourceCenter;
        }
    }

    /// <summary>어느 유닛도 이동하기 전에 고정한 원래 수신자와 취소 지점이다.</summary>
    public sealed class CombatLavaEruptionActivationEvent : CombatEvent
    {
        public StageGimmickId GimmickId { get; }
        public StageGimmickBoundary Boundary { get; }
        public IReadOnlyList<CellCoord> CancelledCenters { get; }
        public IReadOnlyList<LavaEruptionTarget> Targets { get; }

        public CombatLavaEruptionActivationEvent(StageGimmickId gimmickId, StageGimmickBoundary boundary,
            IReadOnlyList<CellCoord> cancelledCenters, IReadOnlyList<LavaEruptionTarget> targets) : base(CombatEventKind.LavaEruptionActivated)
        {
            var copy = (targets ?? throw new ArgumentNullException(nameof(targets))).ToArray();
            var cancelled = (cancelledCenters ?? throw new ArgumentNullException(nameof(cancelledCenters))).ToArray();
            if (gimmickId.IsEmpty || boundary.Phase != StageGimmickBoundaryPhase.Scheduled ||
                copy.Any(t => t.RecipientId.IsEmpty) || !copy.Select(t => t.RecipientId).SequenceEqual(copy.Select(t => t.RecipientId).Distinct().OrderBy(id => id)) ||
                cancelled.Distinct().Count() != cancelled.Length)
                throw new ArgumentException("분출 발동 경계와 수신자 집합이 잘못되었습니다.");
            GimmickId = gimmickId;
            Boundary = boundary;
            CancelledCenters = Array.AsReadOnly(cancelled);
            Targets = Array.AsReadOnly(copy);
        }
    }

    /// <summary>원래 수신자의 발사와 도착 후 체력·공격 상태 결과다. 뒤따르는 일반 사건이 실제 변경을 소유한다.</summary>
    public sealed class CombatLavaEruptionLaunchEvent : CombatEvent, IEnvironmentRandomEvidence
    {
        public StageGimmickId GimmickId { get; }
        public CellCoord SourceCenter { get; }
        public EntityId RecipientId { get; }
        public CellCoord From { get; }
        public CellCoord? LandingCell { get; }
        public CellCoord? FinalCell { get; }
        public HealthStateSnapshot BeforeLoss { get; }
        public HealthStateSnapshot FinalHealth { get; }
        public int HealthLoss { get; }
        public LavaEruptionAttackStatus AttackStatus { get; }
        public int LandingChoiceCount { get; }
        public int LandingChoiceIndex { get; }
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }

        public CombatLavaEruptionLaunchEvent(StageGimmickId gimmickId, CellCoord sourceCenter, EntityId recipientId,
            CellCoord from, CellCoord? landingCell, CellCoord? finalCell, HealthStateSnapshot beforeLoss,
            HealthStateSnapshot finalHealth, int healthLoss, LavaEruptionAttackStatus attackStatus,
            int landingChoiceCount, int landingChoiceIndex, uint? expectedRandomState = null, uint? finalRandomState = null) : base(CombatEventKind.LavaEruptionLaunch)
        {
            if (gimmickId.IsEmpty || recipientId.IsEmpty || healthLoss < 0 || healthLoss > beforeLoss.CurrentHealth)
                throw new ArgumentException("분출 수신자 또는 생명력 손실 근거가 잘못되었습니다.");
            if (landingChoiceCount < 0 || (landingChoiceCount == 0 ? landingCell.HasValue || landingChoiceIndex != -1 :
                !landingCell.HasValue || landingChoiceIndex < 0 || landingChoiceIndex >= landingChoiceCount) ||
                (landingChoiceCount > 1) != expectedRandomState.HasValue || (landingChoiceCount > 1) != finalRandomState.HasValue)
                throw new ArgumentException("분출 착지 선택과 난수 근거가 잘못되었습니다.");
            GimmickId = gimmickId;
            SourceCenter = sourceCenter;
            RecipientId = recipientId;
            From = from;
            LandingCell = landingCell;
            FinalCell = finalCell;
            BeforeLoss = beforeLoss;
            FinalHealth = finalHealth;
            HealthLoss = healthLoss;
            AttackStatus = attackStatus;
            LandingChoiceCount = landingChoiceCount;
            LandingChoiceIndex = landingChoiceIndex;
            ExpectedRandomState = expectedRandomState;
            FinalRandomState = finalRandomState;
        }
    }
}
