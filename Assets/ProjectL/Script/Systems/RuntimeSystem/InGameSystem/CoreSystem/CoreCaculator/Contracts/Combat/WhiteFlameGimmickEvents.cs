using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>획득 또는 검은 불꽃이 지나간 칸의 접촉이다. 실제 상태 변화는 캐릭터 사건이 소유한다.</summary>
    public readonly struct WhiteFlameContact
    {
        public int FlameId { get; }
        public CellCoord Cell { get; }
        public EntityId RecipientId { get; }
        public bool IsPickup { get; }

        public WhiteFlameContact(int flameId, CellCoord cell, EntityId recipientId, bool isPickup)
        {
            if (flameId < 1) throw new ArgumentOutOfRangeException(nameof(flameId));
            if (recipientId.IsEmpty) throw new ArgumentException("불꽃 접촉 대상이 필요합니다.", nameof(recipientId));
            FlameId = flameId;
            Cell = cell;
            RecipientId = recipientId;
            IsPickup = isPickup;
        }
    }

    public sealed class CombatWhiteFlameEvent : CombatEvent, IStageGimmickStateChange, IEnvironmentRandomEvidence
    {
        public StageGimmickBoundary Boundary { get; }
        public WhiteFlameGimmickState Expected { get; }
        public WhiteFlameGimmickState Final { get; }
        public IReadOnlyList<WhiteFlameContact> Contacts { get; }
        public uint? ExpectedRandomState { get; }
        public uint? FinalRandomState { get; }
        StageGimmickState IStageGimmickStateChange.FinalGimmick => Final;

        public CombatWhiteFlameEvent(StageGimmickBoundary boundary, WhiteFlameGimmickState expected,
            WhiteFlameGimmickState final, IReadOnlyList<WhiteFlameContact> contacts, uint randomBefore, uint randomAfter)
            : base(CombatEventKind.WhiteFlameAdvanced)
        {
            Expected = expected ?? throw new ArgumentNullException(nameof(expected));
            Final = final ?? throw new ArgumentNullException(nameof(final));
            Contacts = Array.AsReadOnly((contacts ?? throw new ArgumentNullException(nameof(contacts))).ToArray());
            if (expected.Id != final.Id || expected.Flames.Count != final.Flames.Count ||
                boundary.Phase is not (StageGimmickBoundaryPhase.EndOccupancy or StageGimmickBoundaryPhase.Warning) ||
                (boundary.Phase == StageGimmickBoundaryPhase.Warning ? Contacts.Count != 0 : randomBefore != randomAfter))
                throw new ArgumentException("백색 불꽃의 단계 또는 이동 근거가 잘못되었습니다.");
            Boundary = boundary;
            ExpectedRandomState = randomBefore;
            FinalRandomState = randomAfter;
        }

        internal IEnumerable<CellCoord> AffectedCells()
        {
            for (int i = 0; i < Final.Flames.Count; i++)
            {
                var before = Expected.Flames[i];
                var after = Final.Flames[i];
                yield return after.Cell;
                if (Boundary.Phase == StageGimmickBoundaryPhase.Warning && after.Heading is CellCoord next)
                {
                    var path = WhiteFlameMember.Path(after.Cell, next);
                    yield return path.Middle;
                    yield return path.Destination;
                }
                else if (before.Cell != after.Cell && before.Heading is CellCoord moved)
                {
                    yield return before.Cell;
                    yield return WhiteFlameMember.Path(before.Cell, moved).Middle;
                }
            }
        }
    }
}
