using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Combat
{
    /// <summary>마지막 결과 재생 뒤 선택할 일반 패배다. 진행과 승패는 보관한 완료 제안에서 읽는다.</summary>
    public sealed class PendingBattleDefeat
    {
        internal BattleCompletionChanges Proposal { get; }
        public RunId RunId { get; }
        public long BattleInstanceId { get; }
        public int FinalResultSequence { get; }
        public int ChapterKey => Proposal.Progression.ChapterKey;
        public StageNodeId NodeId => Proposal.Progression.NodeId;
        public StageKey StageKey => Proposal.Progression.StageKey;
        public StageOutcome Outcome => Proposal.Outcome.Outcome;
        public StageOutcomeReason Reason => Proposal.Outcome.Reason;

        internal PendingBattleDefeat(BattleCompletionChanges proposal, RunId runId, long battleInstanceId,
            int finalResultSequence)
        {
            Proposal = proposal ?? throw new ArgumentNullException(nameof(proposal));
            if (!proposal.Outcome.IsOrdinaryDefeat())
                throw new InvalidOperationException("일반 패배만 선택 대기로 게시할 수 있습니다.");
            RunId = runId;
            BattleInstanceId = battleInstanceId;
            FinalResultSequence = finalResultSequence;
        }
    }
}
