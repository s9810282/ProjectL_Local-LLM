using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks
{
    public sealed class RailwayGimmickSpec : StageGimmickSpec
    {
        public int FirstActivationAfterControllerTurns { get; }
        public int RepeatIntervalControllerTurns { get; }

        internal bool IsDue(long boundary) =>
            boundary >= FirstActivationAfterControllerTurns &&
            (boundary - FirstActivationAfterControllerTurns) % RepeatIntervalControllerTurns == 0;

        /// <summary>현재부터 다음 아군 조작 턴 전까지 처음 도착하는 열차의 진영 종료 누계입니다.</summary>
        public long? ReadWarningBoundary(CombatTurnFacts turn)
        {
            if (turn == null) throw new ArgumentNullException(nameof(turn));
            if (turn.StagePhase != StagePhase.Combat || turn.ControllerPhase == CombatControllerPhase.StartingPlayer)
                return null;

            long completed = turn.CompletedControllerTurnCount;
            if (completed < long.MaxValue && IsDue(completed + 1))
                return completed + 1;
            if (turn.ControllerPhase == CombatControllerPhase.Player && completed < long.MaxValue - 1 && IsDue(completed + 2))
                return completed + 2;
            return null;
        }

        public RailwayGimmickSpec(
            int firstActivationAfterControllerTurns,
            int repeatIntervalControllerTurns)
            : base(StageGimmickKey.Railway)
        {
            if (firstActivationAfterControllerTurns <= 0)
                throw new ArgumentOutOfRangeException(nameof(firstActivationAfterControllerTurns));
            if (repeatIntervalControllerTurns <= 0)
                throw new ArgumentOutOfRangeException(nameof(repeatIntervalControllerTurns));

            FirstActivationAfterControllerTurns = firstActivationAfterControllerTurns;
            RepeatIntervalControllerTurns = repeatIntervalControllerTurns;
        }
    }
}
