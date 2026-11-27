using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results
{
    public sealed class AttackHitContactSnapshot
    {
        private readonly PlayerSkills.PlayerSkillDamageBreakdown? _damage;
        /// <summary>이 접촉의 방어·상성 계산이다. 수치 계산이 없는 접촉은 비어 있다.</summary>
        public PlayerSkills.PlayerSkillDamageBreakdown? ReadDamage() => _damage;

        internal static PlayerSkills.PlayerSkillDamageBreakdown? DamageTotal(IReadOnlyList<AttackHitContactSnapshot> contacts)
        {
            PlayerSkills.PlayerSkillDamageBreakdown? total = null;
            if (contacts != null)
                foreach (var contact in contacts)
                    if (contact._damage is { } damage)
                        total = total.HasValue ? total.Value.Add(damage) : damage;
            return total;
        }

        internal AttackHitContactSnapshot WithDamage(PlayerSkills.PlayerSkillDamageBreakdown damage) => new(this, damage);

        private AttackHitContactSnapshot(AttackHitContactSnapshot contact, PlayerSkills.PlayerSkillDamageBreakdown damage)
        {
            DeliveryIndex = contact.DeliveryIndex;
            OriginalTargetId = contact.OriginalTargetId;
            Part = contact.Part;
            Cells = contact.Cells;
            Role = contact.Role;
            AppliedSplashPercent = contact.AppliedSplashPercent;
            Origin = contact.Origin;
            _damage = damage;
        }

        public int DeliveryIndex { get; }
        public EntityId OriginalTargetId { get; }
        public AttackContactPart Part { get; }
        public IReadOnlyList<CellCoord> Cells { get; }
        public AttackTargetRole Role { get; }
        public int AppliedSplashPercent { get; }
        public CombatDamageOrigin Origin { get; }
        public AttackHitContactSnapshot(int deliveryIndex, EntityId originalTargetId, AttackTargetRole role, int appliedSplashPercent, CombatDamageOrigin origin,
            AttackContactPart part = AttackContactPart.Body, IReadOnlyList<CellCoord> cells = null)
        {
            if (deliveryIndex < 0) throw new ArgumentOutOfRangeException(nameof(deliveryIndex));
            if (originalTargetId.IsEmpty) throw new ArgumentException(nameof(originalTargetId));
            if (role == AttackTargetRole.None || !Enum.IsDefined(typeof(AttackTargetRole), role)) throw new ArgumentOutOfRangeException(nameof(role));
            if (appliedSplashPercent < 0 || role != AttackTargetRole.Additional && appliedSplashPercent != 100) throw new ArgumentOutOfRangeException(nameof(appliedSplashPercent));
            if (origin == null || !origin.CreditedCharacterId.HasValue || origin.CreditedCharacterId.Value.IsEmpty || origin.AttackGroup <= 0)
                throw new ArgumentException("접촉에는 공격자와 양수 공격 그룹이 필요합니다.", nameof(origin));
            Cells = CopyCells(part, cells);
            Part = part;
            DeliveryIndex = deliveryIndex; OriginalTargetId = originalTargetId; Role = role; AppliedSplashPercent = appliedSplashPercent; Origin = origin;
        }
        internal static IReadOnlyList<CellCoord> CopyCells(AttackContactPart part, IReadOnlyList<CellCoord> cells)
        {
            if (!Enum.IsDefined(typeof(AttackContactPart), part)) throw new ArgumentOutOfRangeException(nameof(part));
            if (part == AttackContactPart.Tail && cells?.Count != 1)
                throw new ArgumentException("꼬리 접촉은 한 칸이어야 합니다.", nameof(cells));
            if (cells == null || cells.Count == 0) return Array.Empty<CellCoord>();
            var copy = cells.ToArray();
            if (copy.Any(cell => cell.X < 0 || cell.Y < 0) || copy.Distinct().Count() != copy.Length)
                throw new ArgumentException("접촉 칸에는 중복이나 음수 좌표가 올 수 없습니다.", nameof(cells));
            return Array.AsReadOnly(copy);
        }

        internal static IReadOnlyList<AttackHitContactSnapshot> Copy(IReadOnlyList<AttackHitContactSnapshot> contacts)
        {
            if (contacts == null) throw new ArgumentNullException(nameof(contacts));
            var copy = contacts.ToArray();
            if (copy.Any(c => c == null) || copy.Select(c => c.DeliveryIndex).Distinct().Count() != copy.Length)
                throw new ArgumentException("접촉 순번은 중복될 수 없습니다.", nameof(contacts));
            return Array.AsReadOnly(copy);
        }
    }
}
