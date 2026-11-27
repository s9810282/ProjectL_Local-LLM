using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.StageMap;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.StageMap
{
    public static class ChapterContinuationRules
    {
        /// <summary>
        /// 정의를 읽기 전에 판단하는 챕터 이어가기 진입 조건이다. 실행 경로(조정자의 진입·재검증)와 <see cref="Evaluate"/>가
        /// 같은 함수를 부르므로 조건과 실패 사유는 여기에만 둔다(설계 C1, 2026-11-22). 통과하면 None이다.
        /// </summary>
        public static ChapterContinuationFailureReason Admit(ChapterContinuationFacts facts)
        {
            if (facts == null) throw new ArgumentNullException(nameof(facts));
            if (facts.Outcome != RunOutcome.InProgress) return ChapterContinuationFailureReason.RunEnded;
            if (facts.HasBattle) return ChapterContinuationFailureReason.BattleRetained;
            if (facts.CurrentChapterKey != facts.RequestedChapterKey) return ChapterContinuationFailureReason.ChapterMismatch;
            if (!facts.HasSelection || facts.SelectedNodeId.IsEmpty || facts.SelectedStageKey.IsEmpty)
                return ChapterContinuationFailureReason.StageNotFound;
            if (facts.SelectedNodeId != facts.RequestedBossNodeId) return ChapterContinuationFailureReason.StageMismatch;
            if (!facts.SourceMapClear || !facts.SourceNodeClear) return ChapterContinuationFailureReason.ChapterNotCleared;
            if (!facts.IsCombatBoss) return ChapterContinuationFailureReason.InvalidBoss;
            if (!facts.MatchingVictory) return ChapterContinuationFailureReason.CompletionMismatch;
            return ChapterContinuationFailureReason.None;
        }

        public static ChapterContinuationResult Evaluate(ChapterContinuationFacts facts, ChapterContinuationDefinition definition)
        {
            var admission = Admit(facts);
            if (admission != ChapterContinuationFailureReason.None) return Reject(admission);
            if (definition == null) return Reject(ChapterContinuationFailureReason.DefinitionUnavailable);
            if (definition.ChapterKey != facts.RequestedChapterKey) return Reject(ChapterContinuationFailureReason.InvalidDefinition);
            if (definition.Kind == ChapterContinuationDefinitionKind.FinalChapter)
                return ChapterContinuationResult.FinishRun(facts.RequestedChapterKey, facts.SelectedNodeId, facts.SelectedStageKey);
            if (!facts.TargetRegistered) return Reject(ChapterContinuationFailureReason.TargetNotRegistered);
            if (facts.TargetClear) return Reject(ChapterContinuationFailureReason.TargetAlreadyCleared);
            return ChapterContinuationResult.SelectNext(facts.RequestedChapterKey, facts.SelectedNodeId, facts.SelectedStageKey, definition.NextChapterKey);
        }

        /// <summary>챕터 계속의 근거가 되는 완료가 해당 보스 노드의 승리(스테이지·챕터 클리어, 시도 계속)인지 판단한다.</summary>
        public static bool IsMatchingVictory(BattleCompletionChanges completion, int chapterKey, int nodeId, int stageKey)
            => completion != null && completion.Outcome.Outcome == StageOutcome.Victory &&
                completion.Progression.Accepted && completion.Progression.ClearStage && completion.Progression.ClearMap &&
                !completion.Progression.EndAttempt && completion.Progression.ChapterKey == chapterKey &&
                completion.Progression.NodeId.Value == nodeId && completion.Progression.StageKey.Value == stageKey;

        private static ChapterContinuationResult Reject(ChapterContinuationFailureReason reason) => ChapterContinuationResult.Reject(reason);
    }
}
