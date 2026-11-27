using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 한 결과에서 같은 유닛의 밀림 걸음으로 바로 이어지는 피격 사건들입니다(넉백 피격 연출, 임시 — 2026-11-11 사용자 결정).
    /// 이 사건은 자세를 빌리는 피격 반응 대신 밀림과 함께 가는 피격(큐·클립만)을 내고 바로 완료해, 유닛이 맞는 순간 밀리기 시작합니다
    /// (2026-11-11 사용자 "피격과 동시에 밀림"). 젖힘은 밀림 걸음이 내고 도착 뒤 폅니다.
    /// 사건 Presenter가 결과 시작에 채우고 취소 때 비웁니다. 결과의 사건 참조(위치 보정 전 원본)로 묻습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// "바로 이어진다"는 그 유닛의 캐릭터 사건만 보아, 밀림 걸음 바로 앞의 같은 유닛 캐릭터 사건이 피격(<see cref="CombatCharacterHits.IsPushLeadInHit"/>)인 경우입니다.
    /// Core는 직접 피해를 모두 고정한 뒤 밀기 시작하므로(넉백 계산), 피해 있는 넉백의 대상은 피격 → 밀림 걸음 순서입니다.
    /// 밀리는 도중의 피해 뒤에 다음 걸음이 오면 그 걸음도 피격과 함께 이어집니다.
    /// </para>
    /// <para>
    /// 작렬(<see cref="TraitActivationKind.CrashImpactCollided"/>)로 날아가는 유닛도 같습니다(2026-11-24 사용자 "벽 바로 앞에서 박으면 몇 초 뒤에 터짐").
    /// 벽 바로 앞이라 0칸 날아가면 밀림 걸음이 없어 위 규칙이 잡지 못하므로, 같은 행동 구간에서 그 유닛의 피격 바로 뒤가 그 유닛의 부딪힘이면 그 피격도 밀림 앞 피격입니다.
    /// 보통 피격으로 두면 부딪힘 발동이 같은 유닛의 사건이라 피격 반응(피격 클립)이 끝날 때까지 기다려, 날아간 거리와 상관없이 늘 같은 시간 뒤에 부딪혔습니다.
    /// 또 부딪힘에 얽힌 유닛(날아간 유닛·부딪힌 유닛)의 밀림 앞 피격마다 그 부딪힘의 피해 근원 열쇠를 기억합니다(<see cref="TryGetCrashCollisions"/>).
    /// 그 피격의 실행은 부딪힘 피해가 시작하며 끊습니다(<see cref="CombatPushAlongsidePass.CutByCollisions"/>) — 끊지 않으면 부딪힘 피해가 첫 피격 실행(피격 클립)이 끝날 때까지
    /// 기다려, 가까운 벽에 닿아도 부딪힘 피해가 늘 같은 시간 뒤에 났습니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatKnockbackLeadIns
    {
        private readonly HashSet<CombatEvent> _leadIns = new();
        // 밀림 앞 피격 → 그 유닛이 얽힌 작렬 부딪힘의 피해 근원 열쇠들입니다. 작렬 부딪힘이 있는 결과에서만 찹니다.
        private readonly Dictionary<CombatEvent, List<CombatEventSubjects.OriginKey>> _crashCollisions = new();
        // 결과를 훑는 동안만 쓰는 작업 표입니다. 그 유닛의 마지막 캐릭터 사건(결과 전체)과, 지금 행동 구간 안의 마지막 캐릭터 사건·밀림 앞 피격입니다.
        private readonly Dictionary<EntityId, CombatCharacterEvent> _last = new();
        private readonly Dictionary<EntityId, CombatCharacterEvent> _segmentLast = new();
        private readonly Dictionary<EntityId, CombatCharacterEvent> _segmentLeadIns = new();

        /// <summary>결과 하나의 목록을 새로 채웁니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            try
            {
                foreach (CombatEvent item in result.Events)
                {
                    // 작렬 부딪힘의 피격·끊기는 한 행동 구간 안의 일입니다(공격 하나의 피격 → 날아감 → 부딪힘).
                    if (CombatEventTypeTable.IsActionStart(item))
                    {
                        _segmentLast.Clear();
                        _segmentLeadIns.Clear();
                    }
                    if (item is CombatEffectsEvent effects)
                    {
                        AddCrashCollisions(effects);
                        continue;
                    }
                    if (item is not CombatCharacterEvent character) continue;
                    EntityId id = character.Final.EntityId;
                    // 피격 직후 아이템 등으로 체력이 회복돼도 같은 행동의 다음 밀림은 원래 피격에 이어집니다.
                    if (CombatCharacterHits.IsHealthRecovery(character) && _segmentLast.TryGetValue(id, out var hit) &&
                        CombatCharacterHits.IsPushLeadInHit(hit))
                        continue;
                    // 밀림 = 스스로 하는 이동이 아닌 걸음입니다(넉백·충격 볼트·날려 감 등, 이동 종류 성질 원본 CombatMovementKinds).
                    if (character.Kind == CombatEventKind.Moved && !CombatMovementKinds.IsSelfDriven(CombatMovementKinds.Of(character)) &&
                        _last.TryGetValue(id, out CombatCharacterEvent before) && CombatCharacterHits.IsPushLeadInHit(before))
                    {
                        _leadIns.Add(before);
                        if (_segmentLast.TryGetValue(id, out CombatCharacterEvent inSegment) && ReferenceEquals(inSegment, before))
                            _segmentLeadIns[id] = before;
                    }
                    _last[id] = character;
                    _segmentLast[id] = character;
                }
            }
            finally
            {
                _last.Clear();
                _segmentLast.Clear();
                _segmentLeadIns.Clear();
            }
        }

        /// <summary>그 사건(결과의 원본)이 밀림 걸음으로 바로 이어지는 피격인지입니다.</summary>
        internal bool Contains(CombatEvent e) => e != null && _leadIns.Contains(e);

        /// <summary>
        /// 그 밀림 앞 피격(결과의 원본)의 유닛이 얽힌 작렬 부딪힘의 피해 근원 열쇠들입니다(클래스 설명). 없으면 거짓입니다.
        /// 밀림과 함께 가는 피격이 이 열쇠의 피격·사망 사건에 끊기는 통과 규칙을 고를 때 씁니다.
        /// </summary>
        internal bool TryGetCrashCollisions(CombatEvent leadIn, out IReadOnlyList<CombatEventSubjects.OriginKey> keys)
        {
            keys = null;
            if (leadIn == null || !_crashCollisions.TryGetValue(leadIn, out List<CombatEventSubjects.OriginKey> found))
                return false;
            keys = found;
            return true;
        }

        /// <summary>목록을 비웁니다(재생 취소·결과 시작).</summary>
        internal void Clear()
        {
            _leadIns.Clear();
            _crashCollisions.Clear();
        }

        // 작렬 부딪힘 발동입니다. Core는 대상 목록 맨 앞에 날아간 유닛, 다음에 부딪힌 유닛(있으면)을 두고, 결과 근원은 부딪힘 피해의 근원입니다
        // (CrashImpactCollision.ResolveSteps, TraitActivationKind.CrashImpactCollided 설명).
        private void AddCrashCollisions(CombatEffectsEvent effects)
        {
            for (int i = 0; i < effects.Traits.Count; i++)
            {
                TraitActivationSnapshot trait = effects.Traits[i];
                if (trait.TraitActivationKind != TraitActivationKind.CrashImpactCollided || trait.TargetIds.Count == 0 ||
                    trait.ResultOrigin == null || trait.ResultOrigin.AttackGroup == 0)
                    continue;
                EntityId flyer = trait.TargetIds[0];
                // 0칸 날아감: 밀림 걸음이 없어 위 규칙이 잡지 못한 피격입니다. 그 유닛의 구간 안 마지막 캐릭터 사건이 피격일 때만입니다
                // (걸음이 있었으면 마지막 사건은 걸음이고 그 앞 피격은 이미 목록에 있습니다).
                if (!_segmentLeadIns.ContainsKey(flyer) && _segmentLast.TryGetValue(flyer, out CombatCharacterEvent hit) &&
                    CombatCharacterHits.IsPushLeadInHit(hit))
                {
                    _leadIns.Add(hit);
                    _segmentLeadIns[flyer] = hit;
                }
                var key = new CombatEventSubjects.OriginKey(trait.ResultOrigin.AttackGroup, trait.ResultOrigin.CreditedCharacterId);
                for (int t = 0; t < trait.TargetIds.Count; t++)
                {
                    if (!_segmentLeadIns.TryGetValue(trait.TargetIds[t], out CombatCharacterEvent leadIn))
                        continue;
                    if (!_crashCollisions.TryGetValue(leadIn, out List<CombatEventSubjects.OriginKey> keys))
                        _crashCollisions.Add(leadIn, keys = new List<CombatEventSubjects.OriginKey>());
                    if (!keys.Contains(key))
                        keys.Add(key);
                }
            }
        }
    }
}
