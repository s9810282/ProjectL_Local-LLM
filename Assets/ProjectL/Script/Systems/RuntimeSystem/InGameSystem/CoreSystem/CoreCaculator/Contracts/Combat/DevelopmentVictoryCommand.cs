#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>번호를 받은 개발 승리 명령의 현재 턴 자격과 종료 사유를 함께 확인한다.</summary>
    internal static class DevelopmentVictoryCommand
    {
        internal static string Rejection(CombatCommandInput input)
        {
            if (input.Kind != CombatCommandKind.DevelopmentVictory ||
                input.ProcessingKind != CombatProcessingKind.Command || input.CalculationObserver.HasValue)
                return "UnsupportedCommand";
            if (input.State.Phase == CombatFlowPhase.Finished)
                return "StageEnded";

            var turn = input.State.Turn;
            if (input.State.Phase != CombatFlowPhase.PlayerInput || turn.StagePhase != StagePhase.Combat ||
                turn.ControllerPhase != CombatControllerPhase.Player || !input.State.Rewards.ParticipantsCaptured)
                return "WrongPhase";
            if (input.BattleInstanceId <= 0 || turn.ControllerTurnSequence <= 0 ||
                input.ExpectedBattleInstanceId != input.BattleInstanceId ||
                input.ExpectedControllerTurnSequence != turn.ControllerTurnSequence)
                return "StaleTurn";
            return null;
        }

        internal static bool Matches(CombatCommandInput input, StageOutcomeSnapshot outcome) =>
            outcome.Outcome == StageOutcome.Victory && outcome.Reason == StageOutcomeReason.DevelopmentVictory &&
            Rejection(input) == null;
    }
}
#endif
