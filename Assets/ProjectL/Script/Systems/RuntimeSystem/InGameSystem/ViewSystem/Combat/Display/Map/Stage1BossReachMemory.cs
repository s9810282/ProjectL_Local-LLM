using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 1장 보스 경고 하나(음파 또는 포효)가 지금 보이는 (예약, 닿는 범위)와 그 경고를 그린 격자의 기억입니다(음파 예고 끊기 설계 WB5·WR5, 묶음 끝 검토 L4).
    /// 경고 표시(<see cref="FieldStage1BossPresenter"/>)가 음파·포효마다 하나씩 갖습니다. 값이 바뀌었는지를 돌려주고, 판 번호는 경고 표시가 둘을 합쳐 올립니다(검토 M1).
    /// </summary>
    /// <remarks>
    /// 예약 형식마다 활성 여부·같은 값·열 목록을 묻는 함수를 생성 때 한 번 받습니다(호출마다 할당 없음).
    /// 예약이 활성이 아니면 닿는 범위는 <see cref="Stage1PatternReach.None"/>, 격자는 없음으로 둡니다.
    /// </remarks>
    internal sealed class Stage1BossReachMemory<TReservation> where TReservation : class
    {
        private readonly TReservation _empty;
        private readonly Func<TReservation, bool> _isActive;
        private readonly Func<TReservation, TReservation, bool> _sameValues;
        private readonly Func<TReservation, IReadOnlyList<int>> _columns;
        private readonly string _name;

        /// <param name="name">예외 문구에 쓰는 패턴 이름입니다("음파"·"포효").</param>
        internal Stage1BossReachMemory(TReservation empty, Func<TReservation, bool> isActive, Func<TReservation, TReservation, bool> sameValues,
            Func<TReservation, IReadOnlyList<int>> columns, string name)
        {
            _empty = empty ?? throw new ArgumentNullException(nameof(empty));
            _isActive = isActive ?? throw new ArgumentNullException(nameof(isActive));
            _sameValues = sameValues ?? throw new ArgumentNullException(nameof(sameValues));
            _columns = columns ?? throw new ArgumentNullException(nameof(columns));
            _name = name ?? throw new ArgumentNullException(nameof(name));
            Reservation = empty;
        }

        /// <summary>지금 보이는 경고의 예약입니다. 없으면 빈 예약입니다.</summary>
        internal TReservation Reservation { get; private set; }

        /// <summary>지금 보이는 경고의 닿는 범위입니다.</summary>
        internal Stage1PatternReach Reach { get; private set; } = Stage1PatternReach.None;

        /// <summary>그 경고를 그린 격자입니다. 활성 경고를 그린 적이 없으면 null입니다(예보 답을 받을 준비가 됐는지).</summary>
        internal FieldGridMapper Mapper { get; private set; }

        /// <summary>그 예약에 대해 지금 보이는 닿는 범위입니다. 보이는 활성 경고의 예약과 같은 값이 아니면 <see cref="Stage1PatternReach.None"/>입니다.</summary>
        internal Stage1PatternReach ReachFor(TReservation reservation) => Holds(reservation) ? Reach : Stage1PatternReach.None;

        /// <summary>경고를 그 예약·닿는 범위로 그렸다고 기억합니다. 기억이 바뀌었으면 true입니다.</summary>
        internal bool Show(TReservation reservation, Stage1PatternReach reach, FieldGridMapper mapper)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (!reach.FitsIn(_columns(reservation)))
                throw new ArgumentException($"[FieldStage1BossPresenter] {_name}가 멈춘 칸이 예약 열 밖입니다.", nameof(reach));
            bool active = _isActive(reservation);
            return Set(reservation, active ? reach : Stage1PatternReach.None, active ? mapper : null);
        }

        /// <summary>
        /// 예보 답을 받습니다(계획 TP-6·TP-W12). 지금 보이는 활성 경고의 예약과 같은 값이어야 받고 true입니다. 닿는 범위가 달랐으면 <paramref name="changed"/>가 true입니다.
        /// 예약이 다르거나 아직 그린 경고가 없으면 false입니다.
        /// </summary>
        internal bool TryAccept(TReservation reservation, Stage1PatternReach reach, out bool changed)
        {
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (reach == null) throw new ArgumentNullException(nameof(reach));
            changed = false;
            if (!Holds(reservation) || Mapper == null)
                return false;
            if (Reach.SameValues(reach))
                return true;
            if (!reach.FitsIn(_columns(Reservation)))
                throw new ArgumentException($"[FieldStage1BossPresenter] {_name} 예보의 멈춘 칸이 예약 열 밖입니다.", nameof(reach));
            Reach = reach;
            changed = true;
            return true;
        }

        /// <summary>기억을 비웁니다. 기억이 바뀌었으면 true입니다.</summary>
        internal bool Forget() => Set(_empty, Stage1PatternReach.None, null);

        private bool Holds(TReservation reservation) =>
            reservation != null && _isActive(Reservation) && _sameValues(Reservation, reservation);

        private bool Set(TReservation reservation, Stage1PatternReach reach, FieldGridMapper mapper)
        {
            bool changed = !_sameValues(Reservation, reservation) || !Reach.SameValues(reach);
            Reservation = reservation;
            Reach = reach;
            Mapper = mapper;
            return changed;
        }
    }
}
