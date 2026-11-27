using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 한 결과에서 죽음의 손 휩쓸기 대상의 피격을 밀리기 시작할 때 앞당겨 낼 사건들입니다(2026-11-18 사용자 "DeadHand도 넉백처럼 넉백과 동시에 데미지" → "피격을 앞당김").
    /// Core는 휩쓸기 밀림 → 공격 → 피해 순으로 사건을 내서(넉백은 피해 → 밀림), 그대로면 모두 밀린 뒤(밀림 묶음 끝 + 공격 맞는 순간)에야 피격이 나옵니다.
    /// 그래서 대상마다 첫 휩쓸기 걸음이 시작될 때 그 대상의 피해 사건으로 밀림과 함께 가는 피격(피격 칸 큐·피격 클립)과 피해 숫자를 내고,
    /// 나중에 오는 그 피해 사건은 사실만 반영합니다. 체력 바는 그 사건 때 줄어듭니다(밀림 걸음 사실은 피해 전 체력이라 먼저 줄이면 되돌아감).
    /// 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다. 결과의 사건 참조(위치 보정 전 원본)로 묻습니다.
    /// </summary>
    /// <remarks>
    /// 피해 사건 = 휩쓸기 머리 뒤 첫 행동 시작(그 공격 사건) 다음 행동 구간 안에서, 주체가 그 대상이고 피해 근원 가해자가 휩쓸기 행위자이며
    /// 밀림 앞 피격으로 셀 수 있는(<see cref="CombatCharacterHits.IsPushLeadInHit"/>, 죽지 않는 수치 피해) 첫 사건입니다.
    /// 죽는 대상·재구성은 앞당기지 않고 지금처럼 그 사건 때 냅니다. 대응을 못 찾으면 아무것도 바뀌지 않습니다.
    /// <para>
    /// 포착했지만 밀리지 않은 대상(밀림 걸음이 없음 — 막힘·밀림 면역 등)의 피해는 그 휩쓸기의 첫 밀림 걸음(결과 순서로 가장 앞)에 붙여 함께 냅니다.
    /// 그대로 두면 그 대상의 피해 사건이 밀림 묶음이 다 끝난 뒤에 와서, 밀린 대상보다 한참 늦게 맞았습니다(2026-11-23 사용자 "밀리는 적이 피격, 밀림이 종료 된 이후 밀리지 않는 적이 피격").
    /// 밀린 대상이 하나도 없으면 붙일 걸음이 없어 지금처럼 공격의 맞는 순간에 냅니다(기다릴 밀림도 없음).
    /// </para>
    /// </remarks>
    internal sealed class CombatSweepHits
    {
        // 걸음마다 그 걸음이 시작될 때 낼 피해 사건들입니다. 밀린 대상의 첫 걸음은 자기 피해 하나, 그 휩쓸기의 첫 걸음에는 밀리지 않은 대상들의 피해가 더해집니다.
        // 휩쓸기가 있는 결과에서만 목록을 만듭니다.
        private readonly Dictionary<CombatEvent, List<CombatCharacterEvent>> _byStep = new();
        // 걸음에 대응한 피해 사건입니다(한 피해 사건은 한 걸음에만). 실제로 앞당겨 낸 것만 _shownEarly에 옮깁니다.
        private readonly HashSet<CombatEvent> _mapped = new();
        private readonly HashSet<CombatEvent> _shownEarly = new();

        /// <summary>결과 하나의 목록을 새로 채웁니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is not CombatSweepEvent sweep) continue;
                int attack = NextActionStart(events, i + 1);
                if (attack < 0) continue;
                int end = NextActionStart(events, attack + 1);
                if (end < 0) end = events.Count;
                // 밀린 대상이 없으면 붙일 걸음이 없습니다 — 모든 피격이 지금처럼 공격의 맞는 순간에 납니다.
                CombatEvent firstStep = FindFirstStep(events, i + 1, attack, sweep, null);
                if (firstStep == null) continue;
                IReadOnlyList<EntityId> targets = sweep.Sweep.CapturedTargetIds;
                for (int t = 0; t < targets.Count; t++)
                {
                    // 밀리지 않은 대상은 그 휩쓸기의 첫 걸음에 붙입니다(밀린 대상과 같은 순간).
                    CombatEvent step = FindFirstStep(events, i + 1, attack, sweep, targets[t]) ?? firstStep;
                    CombatCharacterEvent damage = FindDamage(events, attack + 1, end, targets[t], sweep.Sweep.ActorId);
                    if (damage == null || !_mapped.Add(damage)) continue;
                    if (!_byStep.TryGetValue(step, out List<CombatCharacterEvent> damages))
                        _byStep.Add(step, damages = new List<CombatCharacterEvent>());
                    damages.Add(damage);
                }
            }
        }

        /// <summary>
        /// 그 걸음(결과의 원본)이 시작될 때 앞당겨 낼 피해 사건들을 꺼냅니다. 꺼낸 걸음은 이 결과에서 다시 나오지 않습니다.
        /// 목록은 꺼낸 쪽 것입니다(이 객체가 다시 쓰지 않음).
        /// </summary>
        internal bool TryTake(CombatEvent step, out IReadOnlyList<CombatCharacterEvent> damages)
        {
            if (step != null && _byStep.Remove(step, out List<CombatCharacterEvent> found))
            {
                damages = found;
                return true;
            }
            damages = null;
            return false;
        }

        /// <summary>꺼낸 피해 사건의 피격·숫자를 실제로 냈다고 적습니다. 내지 못했으면 부르지 않고, 그 사건은 지금처럼 피격으로 재생됩니다.</summary>
        internal void MarkShown(CombatCharacterEvent damage)
        {
            if (damage == null) throw new ArgumentNullException(nameof(damage));
            _shownEarly.Add(damage);
        }

        /// <summary>그 피해 사건(결과의 원본)의 피격·숫자를 밀림 시작 때 이미 냈는지입니다. 참이면 그 사건은 사실만 반영합니다.</summary>
        internal bool WasShownEarly(CombatEvent damage) => damage != null && _shownEarly.Contains(damage);

        /// <summary>목록을 비웁니다(재생 취소·결과 끝).</summary>
        internal void Clear()
        {
            _byStep.Clear();
            _mapped.Clear();
            _shownEarly.Clear();
        }

        private static int NextActionStart(IReadOnlyList<CombatEvent> events, int from)
        {
            for (int j = from; j < events.Count; j++)
            {
                if (CombatEventTypeTable.IsActionStart(events[j]))
                    return j;
            }
            return -1;
        }

        // 그 휩쓸기의 첫 밀림 걸음입니다. 대상이 null이면 누구의 걸음이든 첫 것입니다.
        private static CombatEvent FindFirstStep(IReadOnlyList<CombatEvent> events, int from, int before, CombatSweepEvent sweep, EntityId? target)
        {
            for (int j = from; j < before; j++)
            {
                if (CombatConcurrentGroups.IsSweepStep(events[j], sweep, out EntityId subject) && (target == null || subject == target.Value))
                    return events[j];
            }
            return null;
        }

        private static CombatCharacterEvent FindDamage(IReadOnlyList<CombatEvent> events, int from, int before, EntityId target, EntityId attacker)
        {
            for (int j = from; j < before; j++)
            {
                if (events[j] is not CombatCharacterEvent character || character.Final.EntityId != target) continue;
                if (!CombatCharacterHits.IsPushLeadInHit(character)) continue;
                if (!CombatEventTypeTable.TryGetOrigins(character, out IReadOnlyList<CombatDamageOrigin> origins)) continue;
                for (int k = 0; k < origins.Count; k++)
                {
                    if (origins[k]?.CreditedCharacterId is { } credited && credited == attacker)
                        return character;
                }
            }
            return null;
        }
    }
}
