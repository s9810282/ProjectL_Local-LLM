using System;
using System.Collections.Generic;

namespace ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation
{
    /// <summary>
    /// 유닛 하나의 전투 사건 클립 묶음 값입니다(클립 설계 AC1, 클립 칸 다시 짜기 설계 CS1). 칸은 이름 있는 둘(공격·피격)이고 열거형으로 두지 않습니다(계획 P2).
    /// 공격 칸은 공격 표시가 있는 유닛이면 필수이고(부트 규칙, 포효 설계 RA8), 피격 칸이 비면 피격은 코드 반응입니다. 보통 Idle은 여기 없고 프리팹 Animator의 컨트롤러가 원본입니다(설계 AC9).
    /// 상태 동작 줄(꼬리 보스 View 설계 TB23)은 그 상태가 켜진 동안만 바닥 Idle과 피격 동작을 바꿉니다.
    /// 특수 공격 줄(스킬·특성 전용 동작, 특수 공격 동작 설계 SA1)은 공격 칸이 있을 때만 있고, 고르기 원본은 <see cref="TryGetSpecialAttack"/>입니다.
    /// </summary>
    internal sealed class CombatUnitAnimationData
    {
        private static readonly IReadOnlyList<CombatSpecialAttackData> NoSpecialAttacks = Array.Empty<CombatSpecialAttackData>();
        private static readonly IReadOnlyList<CombatUnitMotionData> NoMotions = Array.Empty<CombatUnitMotionData>();
        private static readonly IReadOnlyList<CombatUnitStanceData> NoStances = Array.Empty<CombatUnitStanceData>();

        /// <param name="specialAttacks">특수 공격 줄입니다. 없으면(null) 빈 목록입니다. 같은 열쇠 두 줄·공격 칸 없는 특수 줄은 거절합니다(계획 TP-2·TP-3).</param>
        /// <param name="motions">패턴 동작 줄(공격·피격이 아닌 동작, 발구르기 등)입니다. 없으면(null) 빈 목록입니다. 같은 열쇠 두 줄은 거절합니다.</param>
        /// <param name="stances">상태 동작 줄(그 상태 동안의 바닥 Idle·피격, 꼬리 보스 View 설계 TB23)입니다. 없으면(null) 빈 목록입니다. 같은 열쇠 두 줄은 거절합니다.</param>
        /// <exception cref="ArgumentException">같은 열쇠 두 줄이거나 빈 줄이 있거나, 공격 칸 없이 특수 줄이 있을 때입니다.</exception>
        internal CombatUnitAnimationData(CombatClipAttackData attack, CombatClipMotion hit,
            IReadOnlyList<CombatSpecialAttackData> specialAttacks = null, IReadOnlyList<CombatUnitMotionData> motions = null,
            IReadOnlyList<CombatUnitStanceData> stances = null)
        {
            Attack = attack;
            Hit = hit;
            SpecialAttacks = Copy(specialAttacks, attack != null);
            Motions = CopyMotions(motions);
            Stances = CopyStances(stances);
        }

        /// <summary>상태 동작 줄입니다(설계 TB23). 없으면 빈 목록입니다. 고르기 원본은 <see cref="TryGetStance"/>입니다.</summary>
        internal IReadOnlyList<CombatUnitStanceData> Stances { get; }

        /// <summary>그 열쇠의 상태 동작 줄입니다. 열쇠가 없거나(None) 줄이 없으면 false이고, 부르는 쪽은 보통 Idle·보통 피격을 씁니다.</summary>
        internal bool TryGetStance(CombatUnitStanceKey key, out CombatUnitStanceData stance)
        {
            for (int i = 0; key != CombatUnitStanceKey.None && i < Stances.Count; i++)
            {
                if (Stances[i].Key != key) continue;
                stance = Stances[i];
                return true;
            }
            stance = null;
            return false;
        }

        private static IReadOnlyList<CombatUnitStanceData> CopyStances(IReadOnlyList<CombatUnitStanceData> rows)
        {
            if (rows == null || rows.Count == 0)
                return NoStances;
            var copy = new CombatUnitStanceData[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                copy[i] = rows[i] ?? throw new ArgumentException($"[CombatUnitAnimationData] 상태 동작 {i}번 줄이 비었습니다.", nameof(rows));
                for (int j = 0; j < i; j++)
                    if (copy[j].Key == copy[i].Key)
                        throw new ArgumentException(
                            $"[CombatUnitAnimationData] 상태 동작 {i}번 줄이 {j}번 줄과 같은 상태입니다({copy[i].Key}). 상태마다 한 줄만 둡니다.", nameof(rows));
            }
            return copy;
        }

        /// <summary>패턴 동작 줄입니다(공격·피격·특수 공격이 아닌 동작). 없으면 빈 목록입니다. 고르기 원본은 <see cref="TryGetMotion"/>입니다.</summary>
        internal IReadOnlyList<CombatUnitMotionData> Motions { get; }

        /// <summary>그 열쇠의 패턴 동작입니다. 줄이 없으면 false이고, 부르는 쪽은 동작 없이 진행합니다(예: 발구르기는 사건 순간 바로).</summary>
        internal bool TryGetMotion(CombatUnitMotionKey key, out CombatClipMotion motion)
        {
            for (int i = 0; i < Motions.Count; i++)
            {
                if (Motions[i].Key != key) continue;
                motion = Motions[i].Motion;
                return true;
            }
            motion = null;
            return false;
        }

        private static IReadOnlyList<CombatUnitMotionData> CopyMotions(IReadOnlyList<CombatUnitMotionData> rows)
        {
            if (rows == null || rows.Count == 0)
                return NoMotions;
            var copy = new CombatUnitMotionData[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                copy[i] = rows[i] ?? throw new ArgumentException($"[CombatUnitAnimationData] 패턴 동작 {i}번 줄이 비었습니다.", nameof(rows));
                for (int j = 0; j < i; j++)
                    if (copy[j].Key == copy[i].Key)
                        throw new ArgumentException(
                            $"[CombatUnitAnimationData] 패턴 동작 {i}번 줄이 {j}번 줄과 같은 동작입니다({copy[i].Key}). 동작마다 한 줄만 둡니다.", nameof(rows));
            }
            return copy;
        }

        /// <summary>공격 칸입니다. 비어 있으면 null입니다(공격 표시가 있는 유닛은 부트 규칙이 막음).</summary>
        internal CombatClipAttackData Attack { get; }

        /// <summary>피격 칸입니다. 비어 있으면 null이고 피격은 코드 반응만 씁니다.</summary>
        internal CombatClipMotion Hit { get; }

        /// <summary>특수 공격 줄입니다(설계 SA1). 없으면 빈 목록입니다.</summary>
        internal IReadOnlyList<CombatSpecialAttackData> SpecialAttacks { get; }

        /// <summary>
        /// 이 열쇠의 특수 공격 줄입니다(설계 SA2 고르기 원본). 열쇠가 없거나(null — 일반 공격) 그 열쇠의 줄이 없으면 false이고, 공격은 공격 칸(<see cref="Attack"/>)을 씁니다.
        /// </summary>
        internal bool TryGetSpecialAttack(CombatSpecialAttackKey? key, out CombatSpecialAttackData special)
        {
            special = null;
            if (key == null)
                return false;
            for (int i = 0; i < SpecialAttacks.Count; i++)
            {
                if (!SpecialAttacks[i].Key.Equals(key.Value)) continue;
                special = SpecialAttacks[i];
                return true;
            }
            return false;
        }

        /// <summary>
        /// 이 열쇠에 쓸 공격 동작입니다(줄이 있으면 그 줄, 없으면 공격 칸 — 공격 칸이 없으면 null). 고른 줄은 <paramref name="special"/>에 줍니다(없으면 null).
        /// 유닛 표시 창구가 부르는 고르기 한 곳입니다(검토 SSOT).
        /// </summary>
        internal CombatClipAttackData AttackFor(CombatSpecialAttackKey? key, out CombatSpecialAttackData special) =>
            TryGetSpecialAttack(key, out special) ? special.Attack : Attack;

        private static IReadOnlyList<CombatSpecialAttackData> Copy(IReadOnlyList<CombatSpecialAttackData> rows, bool hasAttack)
        {
            if (rows == null || rows.Count == 0)
                return NoSpecialAttacks;
            if (!hasAttack)
                throw new ArgumentException("[CombatUnitAnimationData] 특수 공격 줄은 공격 칸이 있을 때만 둡니다(줄이 없는 공격이 돌아갈 일반 공격이 필요함).",
                    nameof(rows));
            var copy = new CombatSpecialAttackData[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                copy[i] = rows[i] ?? throw new ArgumentException($"[CombatUnitAnimationData] 특수 공격 {i}번 줄이 비었습니다.", nameof(rows));
                for (int j = 0; j < i; j++)
                {
                    if (copy[j].Key.Equals(copy[i].Key))
                        throw new ArgumentException(
                            $"[CombatUnitAnimationData] 특수 공격 {i}번 줄이 {j}번 줄과 같은 조건입니다({copy[i].Key}). 조건마다 한 줄만 둡니다.", nameof(rows));
                }
            }
            return copy;
        }
    }
}
