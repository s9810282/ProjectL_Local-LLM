using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class MovementUndoState
    {
        public static MovementUndoState Empty { get; } = new MovementUndoState(Array.Empty<MovementUndoCheckpoint>());
        public IReadOnlyList<MovementUndoCheckpoint> Checkpoints { get; }
        internal IReadOnlyList<MovementDeparture> Departures { get; }

        public MovementUndoState(IReadOnlyList<MovementUndoCheckpoint> checkpoints)
            : this(checkpoints, Array.Empty<MovementDeparture>()) { }

        internal MovementUndoState(IReadOnlyList<MovementUndoCheckpoint> checkpoints, IReadOnlyList<MovementDeparture> departures)
        {
            if (checkpoints == null) throw new ArgumentNullException(nameof(checkpoints));
            var copy = checkpoints.ToArray();
            if (copy.Any(c => c == null) || copy.Select(c => c.ActorId).Distinct().Count() != copy.Length)
                throw new ArgumentException("이동 취소 기록은 null이나 중복 개체를 포함할 수 없습니다.", nameof(checkpoints));
            Checkpoints = Array.AsReadOnly(copy.OrderBy(c => c.ActorId).ToArray());
            Departures = Array.AsReadOnly(departures.ToArray());
        }

        public bool TryGet(EntityId actorId, out MovementUndoCheckpoint checkpoint)
        {
            checkpoint = Checkpoints.SingleOrDefault(c => c.ActorId == actorId);
            return checkpoint != null;
        }

        public bool SameValues(MovementUndoState other) => other != null && Checkpoints.Count == other.Checkpoints.Count &&
            Checkpoints.Zip(other.Checkpoints, (a, b) => a.SameValues(b)).All(same => same) &&
            Departures.Count == other.Departures.Count &&
            Departures.Zip(other.Departures, (a, b) => a.SameValues(b)).All(same => same);

        internal MovementUndoState WithCheckpoints(IReadOnlyList<MovementUndoCheckpoint> checkpoints) =>
            checkpoints.Count == 0 ? Empty : new MovementUndoState(checkpoints, Departures);

        public MovementUndoState WithoutAffected(CombatChangeEvidence evidence)
        {
            if (evidence == null) throw new ArgumentNullException(nameof(evidence));
            if (evidence.Kind == CombatChangeEvidenceKind.Lifecycle) return Empty;
            var retained = Checkpoints.Where(c => !evidence.UsedMovements.Contains(c.Movement) && !c.Participants.Any(p => evidence.AffectedEntityIds.Contains(p.EntityId) ||
                evidence.ChangedSourceCells.Contains(p.Restoration.To)) && !c.Effects.Any(e =>
                    e is MovementTrailReceipt trail && evidence.ChangedSourceIds.Contains(trail.CreatedSource.Id) ||
                    e is MovementWeakGroundReceipt ground && evidence.ChangedSourceIds.Contains(ground.ExpectedSource.Id) ||
                    evidence.CharacterChanges.Any(change => change.Final.EntityId == e.RecipientId && !e.MatchesGuard(change.Final)))).ToArray();
            return retained.Length == Checkpoints.Count ? this : WithCheckpoints(retained);
        }
    }

    /// <summary>출발 당시의 이동력 입력과 실사용 거리입니다. 취소한 흔적만 출처 목록에서 지웁니다.</summary>
    internal sealed class MovementDeparture
    {
        internal MovementEffectId Movement { get; }
        internal int DistanceSpent { get; }
        internal (int BaseRange, int RampageBonus, int Slow) AllowanceInputs { get; }
        internal IReadOnlyList<(long Id, int Bonus)> Sources { get; }

        internal MovementDeparture(MovementEffectId movement, int distanceSpent, (int, int, int) allowanceInputs,
            IEnumerable<(long, int)> sources)
        {
            Movement = movement;
            DistanceSpent = distanceSpent;
            AllowanceInputs = allowanceInputs;
            Sources = Array.AsReadOnly(sources.ToArray());
        }

        internal MovementDeparture WithoutSources(ISet<long> removed) =>
            Sources.Any(s => removed.Contains(s.Id))
                ? new MovementDeparture(Movement, DistanceSpent, AllowanceInputs, Sources.Where(s => !removed.Contains(s.Id))) : this;

        internal bool SameValues(MovementDeparture other) => other != null && Movement == other.Movement &&
            DistanceSpent == other.DistanceSpent && AllowanceInputs == other.AllowanceInputs && Sources.SequenceEqual(other.Sources);
    }
}
