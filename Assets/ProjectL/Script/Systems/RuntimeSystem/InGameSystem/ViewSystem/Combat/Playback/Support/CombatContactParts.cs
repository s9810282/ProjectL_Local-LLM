using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 결과 안 공격이 대상의 어느 부위(몸·꼬리)를 맞혔는지입니다(꼬리 보스 View 계획 TP-12, Td.1). 결과 시작에 한 번 훑고, 피격 시작·접촉 몸이 여기 한 곳만 묻습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 근거는 Core 공개 접촉 사실뿐입니다 — 공격 사건·포효·스킬·추가 공격 결과의 <see cref="AttackHitResult.Contacts"/>(<see cref="AttackHitContactSnapshot.Part"/>).
    /// 피해 사건 쪽 부위 칸(<c>CombatDamageOrigin.ContactPart</c>)은 Core 안쪽이라 읽지 않고, 접촉의 피해 근원 열쇠(공격 그룹 + 가해자)와 받은 대상으로 피해 사건을 맞춥니다.
    /// </para>
    /// <para>일반 유닛은 몸 접촉 하나라 늘 "몸만"이고, 지금 동작과 같습니다. 꼬리는 꼬리 보스에게만 있습니다.</para>
    /// </remarks>
    internal sealed class CombatContactParts
    {
        [Flags]
        internal enum Parts
        {
            None = 0,
            Body = 1,
            Tail = 2,
        }

        private readonly Dictionary<(long Group, EntityId? Attacker, EntityId Target), Parts> _parts = new();

        /// <summary>결과의 공격 접촉을 처음부터 훑습니다. 결과 시작마다 부릅니다(지난 결과의 값은 버림).</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _parts.Clear();
            foreach (CombatEvent item in result.Events)
            {
                switch (item)
                {
                    case CombatAttackEvent attack:
                        AddHits(attack.Attack.Hits.Span);
                        break;
                    case CombatRoarEvent { Attack: not null } roar:
                        AddHits(roar.Attack.Value.Hits.Span);
                        break;
                    case CombatPlayerSkillAttackEvent skill:
                        AddHits(skill.Attack.Hits);
                        break;
                    case CombatEffectsEvent effects:
                        AddChildAttacks(effects.Traits);
                        break;
                }
            }
        }

        /// <summary>
        /// 그 피해 사건이 맞힌 부위입니다. 피해 근원 중 하나라도 접촉과 맞으면 그 접촉들의 부위를 합칩니다. 공격 접촉이 아닌 피해(기믹·패턴·반사 등)는 <see cref="Parts.None"/>입니다.
        /// </summary>
        internal Parts Of(CombatCharacterEvent damage)
        {
            if (damage?.Final == null || damage.DamageOrigins == null) return Parts.None;
            EntityId target = damage.Final.EntityId;
            Parts found = Parts.None;
            foreach (CombatDamageOrigin origin in damage.DamageOrigins)
            {
                if (origin != null && _parts.TryGetValue((origin.AttackGroup, origin.CreditedCharacterId, target), out Parts parts))
                    found |= parts;
            }
            return found;
        }

        /// <summary>그 공격 그룹·가해자의 공격이 그 대상의 꼬리만 맞혔는지입니다. 투사체 접촉 몸이 꼬리 쪽을 고를 때 씁니다(계획 Td.3).</summary>
        internal bool IsTailOnly(long attackGroup, EntityId? attacker, EntityId target) =>
            _parts.TryGetValue((attackGroup, attacker, target), out Parts parts) && parts == Parts.Tail;

        internal void Clear() => _parts.Clear();

        private void AddChildAttacks(IReadOnlyList<TraitActivationSnapshot> traits)
        {
            if (traits == null) return;
            for (int i = 0; i < traits.Count; i++)
            {
                if (traits[i]?.ChildAttack?.Hits is { } hits)
                    AddHits(hits);
            }
        }

        private void AddHits(ReadOnlySpan<AttackHitResult> hits)
        {
            for (int i = 0; i < hits.Length; i++)
                AddHit(hits[i]);
        }

        private void AddHits(IReadOnlyList<AttackHitResult> hits)
        {
            if (hits == null) return;
            for (int i = 0; i < hits.Count; i++)
                AddHit(hits[i]);
        }

        private void AddHit(in AttackHitResult hit)
        {
            if (hit.Contacts == null) return;
            for (int c = 0; c < hit.Contacts.Count; c++)
            {
                AttackHitContactSnapshot contact = hit.Contacts[c];
                if (contact?.Origin == null) continue;
                var key = (contact.Origin.AttackGroup, contact.Origin.CreditedCharacterId, hit.TargetId);
                Parts part = contact.Part == AttackContactPart.Tail ? Parts.Tail : Parts.Body;
                _parts[key] = _parts.TryGetValue(key, out Parts known) ? known | part : part;
            }
        }
    }
}
