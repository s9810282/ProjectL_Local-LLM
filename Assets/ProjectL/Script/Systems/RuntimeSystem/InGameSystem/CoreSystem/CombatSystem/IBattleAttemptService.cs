using ProjectL.Framework.SystemBase;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem
{
    public enum DefeatChoice
    {
        RestartStage = 1,
        EndRun = 2
    }

    public enum BattleAttemptFailure
    {
        None,
        NoBattle,
        StaleBattle,
        RunEnded,
        AlreadyCompleted,
        DefeatDecisionRequired,
        NoPendingDefeat,
        PresentationPending,
        CheckpointUnavailable,
        InvalidChoice
    }

    public readonly struct BattleAttemptResult
    {
        public bool Accepted { get; }
        /// <summary>재시작 성공이면 새 전투, 종료 확정이면 종료한 전투의 번호다. 거절이면 0이다.</summary>
        public long BattleInstanceId { get; }
        public BattleAttemptFailure FailureReason { get; }

        internal BattleAttemptResult(long battleInstanceId)
        {
            Accepted = true;
            BattleInstanceId = battleInstanceId;
            FailureReason = BattleAttemptFailure.None;
        }

        internal BattleAttemptResult(BattleAttemptFailure failure)
        {
            Accepted = false;
            BattleInstanceId = 0;
            FailureReason = failure;
        }
    }

    /// <summary>현재 전투 시도에 대한 사용자 선택이다. 요청을 만든 시점의 전투 번호를 넘긴다.</summary>
    public interface IBattleAttemptService : IServiceModule
    {
        /// <summary>메뉴 입력을 정지하고 마지막 결과의 연출을 확인한 뒤 요청한다. 일반 패배 선택 대기 중이면 거절한다.</summary>
        BattleAttemptResult RestartCurrentBattle(long expectedBattleInstanceId);
        /// <summary>마지막 패배 연출을 확인한 뒤 한 번 선택한다. Run 종료가 수락되면 호출자가 기존 전투 정리를 진행한다.</summary>
        BattleAttemptResult ResolveOrdinaryDefeat(long expectedBattleInstanceId, DefeatChoice choice);
    }
}
