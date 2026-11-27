using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 피해 근원 열쇠와, 근원 여럿을 열쇠 하나로 합치는 규칙입니다(동시 처리 설계 C1). 칸·이름으로 추측하지 않습니다.
    /// 사건의 주체와 근원 목록은 사건 형식 표(<see cref="CombatEventTypeTable.TryGetSubject"/>·<see cref="CombatEventTypeTable.TryGetOrigins"/>)가 답합니다(View 2라운드 W7-2).
    /// </summary>
    internal static class CombatEventSubjects
    {
        /// <summary>
        /// 피해 근원 열쇠입니다. 같은 행동 구간에서 열쇠가 같은 사건은 Core가 같은 순간으로 기록한 것입니다
        /// (공격 그룹 = 피해 하나마다 Core가 붙이는 번호, 가해자 = <c>CreditedCharacterId</c>).
        /// </summary>
        internal readonly struct OriginKey : IEquatable<OriginKey>
        {
            internal OriginKey(long attackGroup, EntityId? credited)
            {
                AttackGroup = attackGroup;
                Credited = credited;
            }

            internal long AttackGroup { get; }
            internal EntityId? Credited { get; }

            public bool Equals(OriginKey other) => AttackGroup == other.AttackGroup && Nullable.Equals(Credited, other.Credited);
            public override bool Equals(object obj) => obj is OriginKey other && Equals(other);
            public override int GetHashCode() => unchecked((AttackGroup.GetHashCode() * 397) ^ Credited.GetHashCode());
        }

        /// <summary>
        /// 그 사건의 피해 근원 열쇠입니다. 근원이 여럿이면 모두 같은 열쇠일 때만 그 열쇠이고, 섞이면 false(묶음 밖, 보수적)입니다.
        /// 공격 그룹 0(근원 미지정)도 false입니다.
        /// </summary>
        internal static bool TryGetOriginKey(CombatEvent item, out OriginKey key)
        {
            key = default;
            return CombatEventTypeTable.TryGetOrigins(item, out IReadOnlyList<CombatDamageOrigin> origins) && TryGetKey(origins, out key);
        }

        /// <summary>
        /// 가시 심장 반사 사건(반사 문맥이 있는 Artifact 사건)이면 그 문맥과 반사 피해를 받는 공격자입니다.
        /// 반사 사건의 발동이 정확히 하나이고 그 대상이 공격자인 것은 Core 사건 생성자(<c>CombatArtifactEvent</c>)와 <c>ThornHeartAttackScope</c>가 보장합니다.
        /// 반사 연쇄 규칙(<see cref="CombatReflectionChains"/>)이 이것으로 반사 사건을 알아보고, 동시 묶음(반사 대기)·반사 피해 앞당김 표시·역할 분류기는 그 연쇄를 씁니다.
        /// </summary>
        internal static bool TryGetThornHeartReflection(CombatEvent item, out ThornHeartReflectionContext reflection, out EntityId attacker)
        {
            if (item is CombatArtifactEvent artifact && artifact.Reflection != null)
            {
                reflection = artifact.Reflection;
                attacker = artifact.Activations[0].TargetId;
                return true;
            }
            reflection = null;
            attacker = default;
            return false;
        }

        /// <summary>그 캐릭터 사건이 이 반사가 공격자에게 준 피해인지입니다(대상 = 공격자, 피해 근원의 공격 그룹 = 반사 공격 그룹). 체력 변화 조건은 부르는 쪽이 정합니다.</summary>
        internal static bool IsReflectionDamage(CombatCharacterEvent damage, ThornHeartReflectionContext reflection, EntityId attacker)
        {
            if (damage == null) throw new ArgumentNullException(nameof(damage));
            if (reflection == null) throw new ArgumentNullException(nameof(reflection));
            return damage.Final.EntityId == attacker && TryGetOriginKey(damage, out OriginKey key) &&
                key.AttackGroup == reflection.ReflectionAttackGroup;
        }

        private static bool TryGetKey(IReadOnlyList<CombatDamageOrigin> origins, out OriginKey key)
        {
            key = default;
            if (origins == null || origins.Count == 0) return false;
            bool found = false;
            for (int i = 0; i < origins.Count; i++)
            {
                if (origins[i] == null || !TryGetKey(origins[i], out OriginKey next)) return false;
                if (found && !key.Equals(next)) return false;
                key = next;
                found = true;
            }
            return found;
        }

        private static bool TryGetKey(CombatDamageOrigin origin, out OriginKey key)
        {
            key = new OriginKey(origin.AttackGroup, origin.CreditedCharacterId);
            return origin.AttackGroup != 0;
        }
    }
}
