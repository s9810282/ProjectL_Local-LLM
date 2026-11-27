using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum StaticTerrainKind
    {
        HighGround = 1,
        Sandstorm = 2,
        Wall = 3,
        WeakGround = 4,
        Cliff = 5,
        FilledCliff = 6,
        Fumarole = 7,
        // 8은 폐기한 굳은 용암의 직렬화 값입니다.
        Quicksand = 9
    }

    /// <summary>정적 지형의 종류와 설정, 약한 지반의 누적 진입 상태를 보관하는 불변 사실이다.</summary>
    public sealed class StaticTerrainFact : MovementTileFact
    {
        public const string Key = "static-terrain";
        public StaticTerrainKind Kind { get; }
        public int EntryThreshold { get; }
        public long EntryCount { get; }
        public TurnEndTerrainDefinition EndOccupancy { get; }
        private readonly StaticTerrainFact _collapsedGround;
        public int RemainingEntries => Kind != StaticTerrainKind.WeakGround || EntryCount >= EntryThreshold
            ? 0 : EntryThreshold - (int)EntryCount;
        public bool PendingCollapse => Active && Kind == StaticTerrainKind.WeakGround && EntryCount >= EntryThreshold;
        public override bool TriggersArrivalRule => false;

        public StaticTerrainFact(long id, CellCoord cell, StaticTerrainKind kind, bool active,
            IReadOnlyList<Owner> knownTo, int entryThreshold = 0, long entryCount = 0,
            TurnEndTerrainDefinition endOccupancy = null)
            : base(id, cell, Key, 0, active, knownTo)
        {
            if (!Enum.IsDefined(typeof(StaticTerrainKind), kind))
                throw new ArgumentOutOfRangeException(nameof(kind));
            if (entryCount < 0)
                throw new ArgumentOutOfRangeException(nameof(entryCount));
            if (kind == StaticTerrainKind.WeakGround)
            {
                if (entryThreshold < 1)
                    throw new ArgumentOutOfRangeException(nameof(entryThreshold));
            }
            else if (entryThreshold != 0 || entryCount != 0)
            {
                throw new ArgumentException("약한 지반 이외의 지형에는 진입 한도와 누적 횟수를 지정할 수 없습니다.");
            }
            TurnEndTerrainDefinition.ValidateFor(kind, endOccupancy);
            Kind = kind;
            EntryThreshold = entryThreshold;
            EntryCount = entryCount;
            EndOccupancy = endOccupancy;
        }

        /// <summary>실제 캐릭터 진입 한 번을 누적하며 붕괴 처리는 행동 종료 경계에 맡긴다.</summary>
        public StaticTerrainFact RegisterEntry()
        {
            if (!Active || Kind != StaticTerrainKind.WeakGround)
                throw new InvalidOperationException("활성 약한 지반에만 진입 횟수를 누적할 수 있습니다.");
            return new StaticTerrainFact(Id, Cell, Kind, Active, KnownTo, EntryThreshold, checked(EntryCount + 1));
        }

        /// <summary>붕괴 예정 지반을 같은 식별자와 공개 범위를 가진 낭떠러지로 바꾼다.</summary>
        public StaticTerrainFact Collapse()
        {
            if (!PendingCollapse)
                throw new InvalidOperationException("붕괴 예정인 약한 지반만 낭떠러지로 바꿀 수 있습니다.");
            return new StaticTerrainFact(this);
        }

        // 자연 낭떠러지와 붕괴한 지반을 구분하고, 한도를 넘긴 마지막 진입까지 보존한다.
        private StaticTerrainFact(StaticTerrainFact pending)
            : this(pending.Id, pending.Cell, StaticTerrainKind.Cliff, pending.Active, pending.KnownTo)
        {
            _collapsedGround = pending;
        }

        internal StaticTerrainFact RemoveEntries(int count)
        {
            var ground = Kind == StaticTerrainKind.WeakGround ? this : _collapsedGround;
            if (ground == null || !ground.Active || count < 1 || ground.EntryCount < count) return null;
            var remaining = new StaticTerrainFact(Id, Cell, StaticTerrainKind.WeakGround, Active, KnownTo,
                ground.EntryThreshold, ground.EntryCount - count);
            return remaining.PendingCollapse ? remaining.Collapse() : remaining;
        }

        /// <summary>
        /// 이 약한 지반이 <paramref name="final"/>로 바뀌어도 되는지다.
        /// <paramref name="singleEntry"/>면 진입 한 번(+1)만, 아니면 같은 구성에서 누적이 늘어난 것을 허용한다.
        /// 붕괴 예정이면 낭떠러지로의 붕괴도 허용한다.
        /// Buffer의 지형 저장 검사가 부른다(옛 CombatStateBuffer.IsGroundSuccessor를 그대로 옮긴 것).
        /// </summary>
        public bool IsGroundSuccessor(StaticTerrainFact final, bool singleEntry)
        {
            if (!Active || Kind != StaticTerrainKind.WeakGround) return false;
            if (final.Kind == StaticTerrainKind.Cliff)
                return PendingCollapse && Collapse().SameValues(final);
            if (final.Kind != StaticTerrainKind.WeakGround || Id != final.Id || Cell != final.Cell ||
                Active != final.Active || !KnownTo.SequenceEqual(final.KnownTo) ||
                EntryThreshold != final.EntryThreshold || final.EntryCount <= EntryCount)
                return false;
            return !singleEntry || EntryCount < long.MaxValue && final.EntryCount == EntryCount + 1;
        }

        /// <summary>기둥에 메워진 낭떠러지는 같은 원본 ID와 공개 범위를 유지한다.</summary>
        public StaticTerrainFact FillCliff()
        {
            if (!Active || Kind != StaticTerrainKind.Cliff)
                throw new InvalidOperationException("활성 낭떠러지만 기둥으로 메울 수 있습니다.");
            return new StaticTerrainFact(Id, Cell, StaticTerrainKind.FilledCliff, Active, KnownTo);
        }

        public bool IsPillarFillSuccessor(StaticTerrainFact final) =>
            Active && Kind == StaticTerrainKind.Cliff && final != null && FillCliff().SameValues(final);

        internal StaticTerrainFact CoverFumarole()
        {
            if (!Active || Kind != StaticTerrainKind.Fumarole)
                throw new InvalidOperationException("잔해는 활성 분기공만 덮을 수 있습니다.");
            return new StaticTerrainFact(Id, Cell, Kind, false, KnownTo, endOccupancy: EndOccupancy);
        }

        internal bool IsCoveredFumaroleSuccessor(StaticTerrainFact next) =>
            Active && Kind == StaticTerrainKind.Fumarole && next != null && !next.Active && next.Kind == Kind &&
            next.Id == Id && next.Cell == Cell && SameEndOccupancy(next) && KnownTo.SequenceEqual(next.KnownTo);

        public override bool SameValues(MovementTileFact other) =>
            SameSourceValues(other) && other is StaticTerrainFact terrain && Kind == terrain.Kind &&
            EntryThreshold == terrain.EntryThreshold && EntryCount == terrain.EntryCount && SameEndOccupancy(terrain) &&
            (_collapsedGround == null ? terrain._collapsedGround == null : _collapsedGround.SameValues(terrain._collapsedGround));

        public bool IsTurnEndPlacement() => Kind is StaticTerrainKind.Fumarole or StaticTerrainKind.Quicksand;

        public override string SuccessorFailure(MovementTileFact final)
        {
            if (final is not StaticTerrainFact terrain) return IdentityChangeFailure;
            if (!IsTurnEndPlacement() && !terrain.IsTurnEndPlacement()) return null;
            return Kind == terrain.Kind && Id == terrain.Id && Cell == terrain.Cell && Active == terrain.Active &&
                SameEndOccupancy(terrain) ? null : IdentityChangeFailure;
        }

        public override MovementTileFact WithKnownTo(IReadOnlyList<Owner> knownTo) =>
            _collapsedGround == null ? new StaticTerrainFact(Id, Cell, Kind, Active, knownTo, EntryThreshold, EntryCount, EndOccupancy) :
            ((StaticTerrainFact)_collapsedGround.WithKnownTo(knownTo)).Collapse();

        private bool SameEndOccupancy(StaticTerrainFact other) =>
            EndOccupancy == null ? other.EndOccupancy == null : EndOccupancy.SameValues(other.EndOccupancy);
    }
}
