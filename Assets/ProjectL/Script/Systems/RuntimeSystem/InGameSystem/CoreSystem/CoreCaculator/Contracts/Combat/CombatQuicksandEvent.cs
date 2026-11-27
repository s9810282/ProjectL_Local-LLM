using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>한 참가자의 착지로 발생한 사건을 실제 실행 순서로 가리킵니다.</summary>
    public sealed class QuicksandArrival : CombatEvent
    {
        public EntityId ParticipantId { get; }
        public IReadOnlyList<CombatEvent> Events { get; }

        public QuicksandArrival(EntityId participantId, IReadOnlyList<CombatEvent> events)
            : base(CombatEventKind.QuicksandArrivalSettled)
        {
            if (participantId.IsEmpty) throw new ArgumentException("착지 참가자가 필요합니다.", nameof(participantId));
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (events.Any(e => e == null)) throw new ArgumentException("착지 사건에 null을 넣을 수 없습니다.", nameof(events));
            ParticipantId = participantId;
            Events = Array.AsReadOnly(events.ToArray());
        }
    }

    /// <summary>모래지옥에서 확정한 입구·출구, 두 배치의 이동과 착지 순서를 보관합니다.</summary>
    public sealed class CombatQuicksandEvent : CombatEvent, IEnvironmentRandomEvidence
    {
        public StaticTerrainFact Entry { get; }
        public StaticTerrainFact Exit { get; }
        public CombatCharacterEvent InitiatorMove { get; }
        public CombatCharacterEvent PartnerMove { get; }
        public IReadOnlyList<long> LegalExitSourceIds { get; }
        public int ChoiceIndex { get; }
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }
        public IReadOnlyList<QuicksandArrival> Arrivals { get; }

        public CombatQuicksandEvent(StaticTerrainFact entry, StaticTerrainFact exit,
            CombatCharacterEvent initiatorMove, CombatCharacterEvent partnerMove, IReadOnlyList<long> legalExitSourceIds,
            int choiceIndex, uint? expectedRandomState, uint? finalRandomState, IReadOnlyList<QuicksandArrival> arrivals)
            : base(CombatEventKind.QuicksandResolved)
        {
            Entry = entry ?? throw new ArgumentNullException(nameof(entry));
            Exit = exit ?? throw new ArgumentNullException(nameof(exit));
            InitiatorMove = initiatorMove ?? throw new ArgumentNullException(nameof(initiatorMove));
            PartnerMove = partnerMove;
            if (legalExitSourceIds == null) throw new ArgumentNullException(nameof(legalExitSourceIds));
            if (arrivals == null) throw new ArgumentNullException(nameof(arrivals));
            if (arrivals.Any(a => a == null)) throw new ArgumentException("착지 목록에 null을 넣을 수 없습니다.", nameof(arrivals));
            LegalExitSourceIds = Array.AsReadOnly(legalExitSourceIds.ToArray());
            ChoiceIndex = choiceIndex;
            ExpectedRandomState = expectedRandomState;
            FinalRandomState = finalRandomState;
            Arrivals = Array.AsReadOnly(arrivals.ToArray());
        }
    }
}
