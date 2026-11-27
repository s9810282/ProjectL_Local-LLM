using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class CombatStage1StompEvent : CombatEvent
    {
        internal Stage1RoarReservation LockedRoar { get; }
        public EntityId BossId => LockedRoar.BossId;
        public IReadOnlyList<StructureCombatFacts> Created { get; }

        internal CombatStage1StompEvent(Stage1RoarReservation lockedRoar, IEnumerable<StructureCombatFacts> created)
            : base(CombatEventKind.Stage1Stomp)
        {
            LockedRoar = lockedRoar ?? throw new ArgumentNullException(nameof(lockedRoar));
            Created = Array.AsReadOnly(created.ToArray());
        }
    }

    public sealed class CombatStage1DebrisRemovedEvent : CombatEvent
    {
        public CombatEvent Cause { get; }
        public IReadOnlyList<StructureCombatFacts> Removed { get; }

        private readonly CombatEvent[] _settlementTail;

        internal CombatStage1DebrisRemovedEvent(CombatEvent cause, IEnumerable<StructureCombatFacts> removed,
            IReadOnlyList<CombatEvent> precedingEvents)
            : base(CombatEventKind.Stage1DebrisRemoved)
        {
            Cause = cause ?? throw new ArgumentNullException(nameof(cause));
            Removed = Array.AsReadOnly(removed.ToArray());
            if (cause is CombatSoundWaveImpactEvent or CombatStage1RoarImpactEvent)
            {
                // 정산에서 실제 제거까지 지반 붕괴와 사망 효과 등이 발생할 수 있다.
                _settlementTail = precedingEvents.SkipWhile(e => !IsSettlement(e)).ToArray();
                if (_settlementTail.Length == 0 || _settlementTail.Any(e =>
                    e.Kind == CombatEventKind.EnemyPhaseEnded || e.Kind == CombatEventKind.Stage1Stomp))
                    throw new InvalidOperationException("패턴의 정산과 같은 결정에서 잔해를 제거해야 합니다.");
            }
        }

        internal bool FollowsSettlement(IReadOnlyList<CombatEvent> events) =>
            _settlementTail != null && events.SkipWhile(e => !IsSettlement(e)).Take(_settlementTail.Length + 1)
                .SequenceEqual(_settlementTail.Append(this));

        private bool IsSettlement(CombatEvent occurrence)
        {
            return occurrence is CombatSoundWaveSettledEvent wave && ReferenceEquals(wave.Impact, Cause) ||
                occurrence is CombatStage1RoarSettledEvent roar && ReferenceEquals(roar.Impact, Cause);
        }
    }
}
