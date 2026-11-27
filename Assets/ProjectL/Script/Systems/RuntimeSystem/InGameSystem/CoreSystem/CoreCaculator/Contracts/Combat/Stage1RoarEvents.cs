using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class CombatStage1RoarWarningEvent : CombatEvent
    {
        public Stage1RoarReservation Reservation { get; }

        /// <summary>
        /// 예고 순간의 상태에서 포효가 닿는 범위입니다(열 그림자, 음파 예고 끊기 설계 WR4). 충격과 같은 훑기(<c>Stage1PatternShadow</c>)가 채우고 예고 검증이 대조합니다.
        /// 예고 ~ 충격 사이에 바뀔 수 있으므로 그 뒤의 값은 예보 조회가 맡습니다. 맞는 칸은 늘 충격 사건이 정합니다.
        /// </summary>
        public Stage1PatternReach Reach { get; }

        /// <param name="reach">예고 순간 포효가 닿는 범위입니다. 없으면 모름(부채꼴 전체)입니다.</param>
        public CombatStage1RoarWarningEvent(Stage1RoarReservation reservation, Stage1PatternReach reach = null) : base(CombatEventKind.Stage1RoarWarning)
        {
            Reservation = reservation ?? throw new ArgumentNullException(nameof(reservation));
            if (!reservation.IsActive) throw new ArgumentException("포효 예고에는 활성 예약이 필요합니다.", nameof(reservation));
            Reach = reach ?? Stage1PatternReach.None;
            if (!Reach.FitsIn(reservation.Columns))
                throw new ArgumentException("포효 예고의 멈춘 칸이 부채꼴 열 밖입니다.", nameof(reach));
        }
    }

    public sealed class CombatStage1RoarImpactEvent : CombatEvent
    {
        public Stage1RoarReservation Reservation { get; }

        /// <summary>충격 순간 포효가 닿는 범위입니다(열 그림자, 설계 WR1·WR4). 대상을 고른 같은 훑기가 채우고 충격 검증이 대조합니다.</summary>
        public Stage1PatternReach Reach { get; }

        /// <param name="reach">충격 순간 포효가 닿는 범위입니다. 없으면 모름(부채꼴 전체)입니다.</param>
        public CombatStage1RoarImpactEvent(Stage1RoarReservation reservation, Stage1PatternReach reach = null) : base(CombatEventKind.Stage1RoarImpact)
        {
            Reservation = reservation ?? throw new ArgumentNullException(nameof(reservation));
            if (!reservation.IsActive) throw new ArgumentException("포효 정산에는 활성 예약이 필요합니다.", nameof(reservation));
            Reach = reach ?? Stage1PatternReach.None;
            if (!Reach.FitsIn(reservation.Columns))
                throw new ArgumentException("포효 충격의 멈춘 칸이 부채꼴 열 밖입니다.", nameof(reach));
        }
    }

    /// <summary>포효 충격부터 마지막 생존자 이동까지의 사건과 버팀에 쓰인 잔해를 묶는다.</summary>
    public sealed class CombatStage1RoarSettledEvent : CombatEvent
    {
        private readonly WeakReference<CombatCommandState> _sourceState;
        private readonly WeakReference<IReadOnlyList<CharacterCombatFacts>> _sourceCharacters;
        private readonly WeakReference<EnvironmentSemanticBindings> _sourceBindings;
        public CombatStage1RoarImpactEvent Impact { get; }
        public IReadOnlyList<EntityId> BracingDebrisIds { get; }
        internal IReadOnlyList<CombatEvent> Effects { get; }
        internal IReadOnlyList<(EntityId Recipient, CombatDamageOrigin Origin)> Hits { get; }
        internal int BaseDamage { get; }

        internal CombatStage1RoarSettledEvent(CombatCommandInput input, CombatStage1RoarImpactEvent impact,
            IEnumerable<CombatEvent> effects, IEnumerable<(EntityId, CombatDamageOrigin)> hits,
            int baseDamage, IEnumerable<EntityId> braces) : base(CombatEventKind.Stage1RoarSettled)
        {
            Impact = impact;
            BaseDamage = baseDamage;
            Effects = Array.AsReadOnly(effects.ToArray());
            Hits = Array.AsReadOnly(hits.ToArray());
            BracingDebrisIds = Array.AsReadOnly(braces.OrderBy(id => id).ToArray());
            _sourceState = new WeakReference<CombatCommandState>(input.State);
            _sourceCharacters = new WeakReference<IReadOnlyList<CharacterCombatFacts>>(input.Characters);
            _sourceBindings = new WeakReference<EnvironmentSemanticBindings>(input.EnvironmentBindings);
        }

        internal bool MatchesInput(CombatCommandInput input) =>
            _sourceState.TryGetTarget(out var state) && ReferenceEquals(state, input.State) &&
            _sourceCharacters.TryGetTarget(out var units) && ReferenceEquals(units, input.Characters) &&
            _sourceBindings.TryGetTarget(out var bindings) && ReferenceEquals(bindings, input.EnvironmentBindings);
    }
}
