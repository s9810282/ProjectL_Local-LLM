using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>연발 접촉에 실제 HP 감소 숫자만 정수로 나눕니다. 체력 사실·피격·사망·접촉 수명은 소유하지 않습니다.</summary>
    /// <remarks>
    /// "출처의 각 탄이 맞히는 사건" 색인(<see cref="Begin"/>)은 이 한 곳입니다. 앞 탄의 접촉 피격(<see cref="CombatVolleyContactHits"/>)도
    /// <see cref="ContactEventsOf"/>로 같은 색인을 읽습니다.
    /// </remarks>
    internal sealed class CombatVolleyDamageNumbers
    {
        private readonly CombatUnitHudFeedback _hud;
        private readonly CombatStructureHitFeedback _structure;
        private readonly Func<CombatEvent, CombatEvent> _hitSource;
        private readonly Func<int> _generation;
        private readonly Dictionary<CombatEvent, List<CombatEvent>> _bySource = new();
        private readonly HashSet<CombatEvent> _split = new();
        // 사건마다 지금까지 먼저 보인 잃은 체력입니다(연발 탄별 숫자). 먼저 보인 체력 = 사건 전 체력 - 이 값(사건 뒤 체력 아래로는 안 감).
        private readonly Dictionary<CombatEvent, int> _shownLoss = new();

        internal CombatVolleyDamageNumbers(CombatUnitHudFeedback hud, CombatStructureHitFeedback structure,
            Func<CombatEvent, CombatEvent> hitSource, Func<int> generation)
        {
            _hud = hud ?? throw new ArgumentNullException(nameof(hud));
            _structure = structure ?? throw new ArgumentNullException(nameof(structure));
            _hitSource = hitSource ?? throw new ArgumentNullException(nameof(hitSource));
            _generation = generation ?? throw new ArgumentNullException(nameof(generation));
        }

        /// <summary>기존 공격 후속 대응표를 만든 뒤 호출합니다. 결과의 원본 사건 참조만 색인합니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            foreach (CombatEvent item in result.Events)
            {
                if (!CanSplit(item) || Loss(item) <= 0) continue;
                CombatEvent source = _hitSource(item);
                if (source == null) continue;
                if (!_bySource.TryGetValue(source, out var events))
                    _bySource.Add(source, events = new List<CombatEvent>());
                if (!events.Contains(item)) events.Add(item);
            }
        }

        /// <summary>복수 탄 조립에만 숫자 입구를 줍니다. 호출 순번은 중복 제거된 실제 접촉 순서입니다.</summary>
        internal Action<int> ContactNumbers(CombatEvent source, int count, int version)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count == 1 || !_bySource.TryGetValue(source, out var events)) return null;
            foreach (CombatEvent item in events)
                _split.Add(item);
            return index =>
            {
                if (version != _generation()) return;
                if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
                foreach (CombatEvent item in events)
                {
                    if (version != _generation() || !_split.Contains(item)) return;
                    int total = Loss(item);
                    int amount = total / count + (index < total % count ? 1 : 0);
                    ShowNumber(item, amount);
                }
            };
        }

        /// <summary>
        /// 범위 부채꼴(대상마다 닿는 시각이 다름)의 숫자 입구입니다(특수 공격 동작 계획 TP-12). 인자는 탄이 닿은 대상이고, 그 대상의 몇 번째 탄인지는 이 입구가 셉니다
        /// (대상마다 탄 <paramref name="count"/>발 — 이벤트 줄마다 한 발). 숫자 나누기 식은 <see cref="ContactNumbers"/>와 같습니다.
        /// 맞은 대상 목록 밖의 사건은 나누지 않아 지금처럼 전체 숫자가 납니다. 한 발이거나 맞힌 사건이 없으면 null입니다.
        /// </summary>
        /// <param name="targets">탄을 쏘는 대상입니다(공격 모양의 <c>AreaTargets</c>).</param>
        internal Action<EntityId> ContactNumbersFor(CombatEvent source, IReadOnlyList<EntityId> targets, int count, int version)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count == 1 || !_bySource.TryGetValue(source, out var events)) return null;
            var split = new List<CombatEvent>(events.Count);
            foreach (CombatEvent item in events)
            {
                if (!Contains(targets, TargetOf(item))) continue;
                _split.Add(item);
                split.Add(item);
            }
            if (split.Count == 0) return null;
            var shown = new Dictionary<EntityId, int>();
            return target =>
            {
                if (version != _generation()) return;
                shown.TryGetValue(target, out int index);
                if (index >= count) return;
                shown[target] = index + 1;
                foreach (CombatEvent item in split)
                {
                    if (TargetOf(item) != target) continue;
                    if (version != _generation() || !_split.Contains(item)) return;
                    int total = Loss(item);
                    ShowNumber(item, total / count + (index < total % count ? 1 : 0));
                }
            };
        }

        /// <summary>사건이 맞힌 대상입니다(캐릭터·건물). 다른 사건은 빈 대상입니다.</summary>
        internal static EntityId TargetOf(CombatEvent item) => item switch
        {
            CombatCharacterEvent character => (character.Final ?? character.Expected).EntityId,
            CombatStructureEvent structure => structure.Final.EntityId,
            _ => EntityId.Empty,
        };

        private static bool Contains(IReadOnlyList<EntityId> targets, EntityId target)
        {
            if (target.IsEmpty) return false;
            for (int i = 0; i < targets.Count; i++)
                if (targets[i] == target) return true;
            return false;
        }

        /// <summary>위치 보정 전 원본으로 중복을 막고, 분할하지 않은 사건은 기존 전체 숫자를 표시합니다.</summary>
        internal void ShowUnsplit(CombatCharacterEvent character, CombatEvent original)
        {
            if (!IsSplit(original))
                _hud.ShowDamage(character.Final.EntityId, Loss(character));
        }

        /// <summary>그 출처의 각 탄이 맞히는 사건(수치 피해로 체력이 준 유닛·건물)입니다. 없으면 빈 목록입니다. 이번 결과 동안만 뜻이 있습니다.</summary>
        internal IReadOnlyList<CombatEvent> ContactEventsOf(CombatEvent source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return _bySource.TryGetValue(source, out var events) ? events : Array.Empty<CombatEvent>();
        }

        /// <summary>원본 사건의 숫자가 탄별 표시로 연결됐는지입니다. 사실·피격 큐 해제와는 별개입니다.</summary>
        internal bool IsSplit(CombatEvent original) => _split.Contains(original);

        /// <summary>
        /// 그 피해 사건의 숫자를 사건보다 먼저(죽음의 손 밀림 시작) 전부 보이고, 체력 표시를 사건 뒤 체력·보호막으로 붙잡습니다(2026-11-18).
        /// 사건이 오면 사실이 같은 값이 되어 표시가 저절로 놓습니다.
        /// </summary>
        internal void ShowAhead(CombatCharacterEvent damage)
        {
            if (damage == null) throw new ArgumentNullException(nameof(damage));
            _hud.ShowDamage(damage.Final.EntityId, Loss(damage));
            _hud.HoldHealth(damage.Final.EntityId, damage.Final.Health.CurrentHealth, damage.Final.TraitEffects.ActiveShieldTotal);
        }

        internal void Clear()
        {
            _bySource.Clear();
            _split.Clear();
            _shownLoss.Clear();
        }

        private static bool CanSplit(CombatEvent item) => item switch
        {
            CombatCharacterEvent character => character.DamageCause == CombatDamageCause.NumericDamage,
            CombatStructureEvent structure => structure.DamageCause == CombatDamageCause.NumericDamage &&
                CombatStructureHitFeedback.CanShow(structure),
            _ => false,
        };

        // 캐릭터의 잃은 체력 원본은 피격 규칙 한 곳입니다(재구성은 사건 전 체력, 재구성 연출 설계 RE1).
        private static int Loss(CombatEvent item) => item switch
        {
            CombatCharacterEvent character => CombatCharacterHits.HealthLoss(character),
            CombatStructureEvent structure when structure.Kind == CombatEventKind.HealthChanged || structure.Kind == CombatEventKind.Died =>
                Math.Max(0, structure.Expected.Health.CurrentHealth - structure.Final.Health.CurrentHealth),
            _ => 0,
        };

        private void ShowNumber(CombatEvent item, int amount)
        {
            if (item is CombatCharacterEvent character)
            {
                _hud.ShowDamage(character.Final.EntityId, amount);
                // 탄별 숫자는 Core 사건보다 먼저 나므로 체력 표시도 그만큼 낮춰 둡니다(2026-11-18 사용자 "Akimbo 첫발에 HUD 감소 안 함").
                // 재구성 등 체력이 줄지 않는 사건은 사실이 그 값까지 내려오지 않아 붙잡으면 안 놓이므로 체력·사망 사건만입니다.
                if (character.Kind == CombatEventKind.HealthChanged || character.Kind == CombatEventKind.Died)
                {
                    _shownLoss.TryGetValue(item, out int shown);
                    shown += amount;
                    _shownLoss[item] = shown;
                    int held = Math.Max(character.Final.Health.CurrentHealth, character.Expected.Health.CurrentHealth - shown);
                    _hud.HoldHealth(character.Final.EntityId, held);
                }
            }
            else if (item is CombatStructureEvent structure)
                _structure.ShowDamage(structure, amount);
        }
    }
}
