using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    public static class MovementUndoCalculator
    {
        public static MovementUndoAvailability Evaluate(CombatCommandInput input) => EvaluateGroup(input, out _, out _);

        internal static MovementUndoAvailability EvaluateGroup(CombatCommandInput input, out MovementUndoCheckpoint selected,
            out CombatCommandTransition candidate)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            candidate = null;
            var failure = MovementEffectUndo.CheckRequest(input, out selected, checkRequestToken: true);
            if (failure != MovementUndoFailureReason.None) return new MovementUndoAvailability(failure);
            if (!MovementUndoPolicy.TryGetReturnGroup(input.State.MovementUndo, selected, out var returns))
                return new MovementUndoAvailability(MovementUndoFailureReason.ReturnWouldCauseEffect);
            if (returns.Count == 1)
                return MovementEffectUndo.RestoreMove(input, selected, true, out candidate);

            var undoInput = input.Kind == CombatCommandKind.UndoMove ? input :
                input.WithIntent(CombatCommandKind.UndoMove, default, default, null, null);
            var current = undoInput;
            var steps = new List<CombatCommandTransition>(returns.Count);
            foreach (var move in returns)
            {
                var memberInput = current.WithActor(move.ActorId);
                failure = MovementEffectUndo.CheckRequest(memberInput, out var checkpoint, checkRequestToken: false);
                if (failure != MovementUndoFailureReason.None) return new MovementUndoAvailability(failure);
                if (checkpoint.Movement != move.Movement)
                    return new MovementUndoAvailability(MovementUndoFailureReason.StaleToken);
                bool isLast = move.Movement == selected.Movement;
                var availability = MovementEffectUndo.RestoreMove(memberInput, checkpoint, isLast, out var step);
                if (!availability.CanUndo) return availability;
                steps.Add(step);
                // 뒤의 복원이 비운 칸과 바꾼 지형·영혼을 다음 복원의 입력으로만 사용한다.
                if (!isLast)
                    current = CombatCommandComposition.Project(MovementUndoPolicy.Reconcile(step));
            }
            candidate = CombatCommandComposition.Merge(undoInput, steps);
            return new MovementUndoAvailability(MovementUndoFailureReason.None, selected.MoveCommandNumber, selected.Anchor);
        }

        public static CombatCommandTransition Calculate(CombatCommandInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (input.Kind != CombatCommandKind.UndoMove) return CombatCommandCalculator.Reject(input, "UnsupportedCommand");
            var availability = EvaluateGroup(input, out var checkpoint, out var candidate);
            if (!availability.CanUndo) return CombatCommandCalculator.Reject(input, availability.Failure.ToString());
            if (input.ExpectedMoveCommandNumber != checkpoint.MoveCommandNumber)
                return CombatCommandCalculator.Reject(input, MovementUndoFailureReason.StaleToken.ToString());
            return candidate;
        }
    }
}
