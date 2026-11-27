using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 피격 자세를 유지하면서 같은 명중의 상태 표시만 함께 재생하는 규칙입니다. "피격 중 먼저 나와도 되는 상태"의 답은 이 인스턴스 하나입니다.
    /// </summary>
    /// <remarks>
    /// 세 곳이 같은 답을 씁니다: 피격 실행의 통과 규칙(<see cref="Passes"/>, 조각 실행 재생기의 막기 판정), 공격 Gate의 공격자 상태 표시(<c>CombatHitGate</c> 규칙 2),
    /// 순차 재생기의 앞지르기 질문(<see cref="IsOvertakable"/>·<see cref="CanOvertake"/> — 재생 계약 <see cref="ICombatEventPlayback"/>을 거쳐 묻습니다).
    /// "진행 중인 피격"은 사건 종류로 짐작하지 않고, 피격 시작(<c>CombatHitStart</c>)이 이 규칙을 준 피격 사건(<see cref="GiveTo"/>)만입니다.
    /// </remarks>
    internal sealed class CombatHitStatusPass : ICombatRunSubjectPass
    {
        private readonly HashSet<CombatEffectsEvent> _accents = new();
        // 이 규칙을 받은 피격 사건(결과의 원본)입니다. 순차 재생기가 그 사건이 진행 중일 때만 묻습니다.
        private readonly HashSet<CombatEvent> _carriers = new();

        internal void Begin(CombatResult result, CombatTraitFeedbackPlayback feedback)
        {
            Clear();
            foreach (CombatEvent item in result.Events)
            {
                if (item is not CombatEffectsEvent effects || !IsStatusEvent(effects)) continue;
                bool needsAction = false;
                for (int i = 0; i < effects.Traits.Count; i++)
                {
                    var row = feedback.RowOf(effects, i);
                    if (!row.Exists || row.Actions.Count == 0 && row.PositionSwap == null) continue;
                    needsAction = true;
                    break;
                }
                if (!needsAction) _accents.Add(effects);
            }
        }

        internal void Clear()
        {
            _accents.Clear();
            _carriers.Clear();
        }

        /// <summary>피격 조립에 이 통과 규칙을 주고, 그 피격 사건을 앞지르기를 허용하는 사건으로 기억합니다.</summary>
        /// <param name="hit">그 피격의 결과 원본 사건입니다(순차 재생기가 들고 있는 것과 같은 객체).</param>
        internal void GiveTo(CombatComposition composition, CombatEvent hit)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (hit is not CombatCharacterEvent)
                throw new ArgumentException("[CombatHitStatusPass] 피격 사건만 받습니다.", nameof(hit));
            composition.PassSubject(this);
            _carriers.Add(hit);
        }

        public bool Passes(CombatEvent item) =>
            item is CombatEffectsEvent effects ? _accents.Contains(effects) : IsStatusEvent(item);

        public bool IsCutBy(CombatEvent item) => false;
        public bool Cuttable => false;
        public bool ForbidsPose => false;

        /// <summary>진행 중인 그 사건을 뒤 사건이 앞지를 수 있는지입니다(이 규칙을 받은 피격인지). 순차 재생기가 그 장벽 너머를 볼지 정합니다.</summary>
        internal bool IsOvertakable(CombatEvent started) => started != null && _carriers.Contains(started);

        /// <summary>진행 중인 피격 <paramref name="started"/>를 뒤 사건 <paramref name="later"/>가 앞질러 시작해도 되는지입니다.</summary>
        internal bool CanOvertake(CombatEvent started, CombatEvent later)
        {
            if (!IsOvertakable(started) || later == null || !Passes(later) ||
                !CombatEventTypeTable.TryGetSubject(later, out var recipient) || ((CombatCharacterEvent)started).Final.EntityId != recipient)
                return false;
            // 피격·상태 둘 다 피해 근원이 있으면 같은 공격일 때만 겹칩니다. 어느 한쪽에 근원이 없으면(지형 피해, 근원 없는 상태) 그 피격 뒤의 상태로 보고 겹칩니다.
            // 그 사이의 다른 사건이 모두 끝나야 한다는 조건은 부르는 쪽(순차 재생 CanStart)이 지킵니다.
            if (!CombatEventSubjects.TryGetOriginKey(started, out var before)) return true;
            if (later is CombatItemEvent use && use.DamageOrigin is { AttackGroup: > 0 } origin)
                return before.AttackGroup == origin.AttackGroup && before.Credited == origin.CreditedCharacterId;
            return !CombatEventTypeTable.TryGetOrigins(later, out _) ||
                CombatEventSubjects.TryGetOriginKey(later, out var after) && before.Equals(after);
        }

        private static bool IsStatusEvent(CombatEvent item)
        {
            if (item is CombatTraitStateEvent state)
                return !state.Expected.StatusEffects.SameValues(state.Final.StatusEffects);
            if (item is CombatHuntersMarkEvent mark) return mark.Final != null;
            if (item is CombatItemEvent use)
                return use.Activated && use.Stage is ItemEventStage.BeforeDamage or ItemEventStage.AfterDamage &&
                    use.ActivationKind is ItemActivationKind.TemporaryEffect or ItemActivationKind.Bind or ItemActivationKind.Shield
                        or ItemActivationKind.DefenseIncrease or ItemActivationKind.BarrierGranted or ItemActivationKind.DefenseOverride;
            if (item is not CombatEffectsEvent effects || effects.Traits.Count == 0) return false;
            foreach (var trait in effects.Traits)
            {
                if (trait.TraitActivationKind is not (TraitActivationKind.StatusApplied or TraitActivationKind.ShieldGranted
                    or TraitActivationKind.AttackGranted or TraitActivationKind.ArmorBroken or TraitActivationKind.DefenseChanged
                    or TraitActivationKind.RangeChanged or TraitActivationKind.FocusStackApplied or TraitActivationKind.TauntSelected
                    or TraitActivationKind.HunterTargetSelected or TraitActivationKind.AttackDiscountArmed))
                    return false;
            }
            return true;
        }
    }
}
