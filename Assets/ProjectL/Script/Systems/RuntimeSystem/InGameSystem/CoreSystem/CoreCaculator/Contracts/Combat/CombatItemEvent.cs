using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public enum ItemActivationKind
    {
        Unspecified,
        DamageMitigation,
        Healing,
        TemporaryEffect,
        Bind,
        LethalProtection,
        Shield,
        DefenseIncrease,
        BarrierGranted,
        SelfDamage,
        DefenseOverride,
        GoldBonus
    }

    public enum ItemEventStage
    {
        BeforeDamage,
        AfterDamage,
        AttackCompleted,
        Equipment,
        Lifecycle,
        FinalHealthLoss,
        FactionTurnEnd,
        VictorySettlement
    }

    public enum ItemEventReason
    {
        Activated,
        DuplicateEffect,
        Equipped,
        Unequipped,
        Replaced,
        ReturnedToHand,
        Death,
        // 폐기된 라운드 종료 이유의 번호 7은 재사용하지 않습니다(밤 삭제 설계 2026-11-10).
        BattleEnded = 8,
        DamageTaken = 9
    }

    /// <summary>계산을 끝낸 아이템 사실입니다. 체력 피해와 회복 사건은 기존 체력 사건으로 각각 기록합니다.</summary>
    public sealed class CombatItemEvent : CombatEvent
    {
        public ItemActivationKind ActivationKind { get; }
        public int ItemKey { get; }
        public EntityId HolderId { get; }
        public EntityId? TargetId { get; }
        public ItemEventStage Stage { get; }
        public ItemEventReason Reason { get; }
        public int AppliedMagnitude { get; }
        public int? OldItemKey { get; }
        public int? NewItemKey { get; }
        public CombatDamageKind? DamageKind { get; }
        public CombatDamageOrigin DamageOrigin { get; }
        public bool Activated => Reason == ItemEventReason.Activated || Reason == ItemEventReason.DuplicateEffect;
        public bool Consumed => Activated;
        internal bool IsHolderRecovery => Activated && ActivationKind == ItemActivationKind.Healing &&
            Stage is ItemEventStage.AfterDamage or ItemEventStage.AttackCompleted or ItemEventStage.FactionTurnEnd &&
            TargetId == HolderId;

        public CombatItemEvent(int itemKey, EntityId holderId, EntityId? targetId, ItemEventStage stage,
            ItemEventReason reason, int appliedMagnitude, int? oldItemKey, int? newItemKey, CombatDamageKind? damageKind = null,
            ItemActivationKind activationKind = ItemActivationKind.Unspecified)
            : this(itemKey, holderId, targetId, stage, reason, appliedMagnitude, oldItemKey, newItemKey, damageKind, activationKind, null)
        {
        }

        internal CombatItemEvent(int itemKey, EntityId holderId, EntityId? targetId, ItemEventStage stage,
            ItemEventReason reason, int appliedMagnitude, int? oldItemKey, int? newItemKey, CombatDamageKind? damageKind,
            ItemActivationKind activationKind, CombatDamageOrigin damageOrigin)
            : base(EventKind(stage))
        {
            if (!Enum.IsDefined(typeof(ItemActivationKind), activationKind)) throw new ArgumentOutOfRangeException(nameof(activationKind));
            if (stage is ItemEventStage.Equipment or ItemEventStage.Lifecycle && activationKind != ItemActivationKind.Unspecified)
                throw new ArgumentException("장착·폐기에는 발동 효과 종류가 없습니다.", nameof(activationKind));
            ActivationKind = activationKind;
            if (itemKey <= 0) throw new ArgumentOutOfRangeException(nameof(itemKey));
            if (holderId.IsEmpty) throw new ArgumentException("소지자 ID가 필요합니다.", nameof(holderId));
            if (targetId.HasValue && targetId.Value.IsEmpty)
                throw new ArgumentException("대상 ID는 유효한 값 또는 null이어야 합니다.", nameof(targetId));
            if (!Enum.IsDefined(typeof(ItemEventReason), reason)) throw new ArgumentOutOfRangeException(nameof(reason));
            if (appliedMagnitude < 0) throw new ArgumentOutOfRangeException(nameof(appliedMagnitude));
            if (oldItemKey <= 0) throw new ArgumentOutOfRangeException(nameof(oldItemKey));
            if (newItemKey <= 0) throw new ArgumentOutOfRangeException(nameof(newItemKey));
            if (damageKind.HasValue && !Enum.IsDefined(typeof(CombatDamageKind), damageKind.Value))
                throw new ArgumentOutOfRangeException(nameof(damageKind));
            if (damageOrigin != null && !damageKind.HasValue)
                throw new ArgumentException("피해 출처를 기록하려면 피해 종류가 필요합니다.", nameof(damageOrigin));
            if ((stage == ItemEventStage.FinalHealthLoss || activationKind == ItemActivationKind.LethalProtection) &&
                (stage != ItemEventStage.FinalHealthLoss || activationKind != ItemActivationKind.LethalProtection ||
                 targetId != holderId || appliedMagnitude == 0 || reason != ItemEventReason.Activated ||
                 !damageKind.HasValue || !CombatDamageKinds.SupportsAttackItems(damageKind.Value) ||
                 damageOrigin?.CreditedCharacterId == null))
                throw new ArgumentException("치명 피해 방지는 정산 직전의 적대 공격과 소지자에게 줄인 체력 손실이 필요합니다.");
            if ((stage == ItemEventStage.VictorySettlement || activationKind == ItemActivationKind.GoldBonus) &&
                (stage != ItemEventStage.VictorySettlement || activationKind != ItemActivationKind.GoldBonus ||
                 reason != ItemEventReason.Activated || targetId != holderId || appliedMagnitude == 0))
                throw new ArgumentException("승리 골드 보너스에는 소지자와 양수 지급량이 필요합니다.");

            if (stage == ItemEventStage.Lifecycle)
            {
                if (reason is not (ItemEventReason.Death or ItemEventReason.BattleEnded or ItemEventReason.DamageTaken) ||
                    oldItemKey != itemKey || newItemKey.HasValue || targetId.HasValue || appliedMagnitude != 0 || damageKind.HasValue)
                    throw new ArgumentException("폐기 사건은 기존 슬롯만 비우며 발동 효과를 포함하지 않습니다.");
            }
            else if (stage == ItemEventStage.Equipment)
            {
                bool validSlot = reason switch
                {
                    ItemEventReason.Equipped => !oldItemKey.HasValue && newItemKey == itemKey,
                    ItemEventReason.Unequipped or ItemEventReason.ReturnedToHand => oldItemKey == itemKey && !newItemKey.HasValue,
                    ItemEventReason.Replaced => oldItemKey.HasValue && newItemKey == itemKey && oldItemKey != newItemKey,
                    _ => false
                };
                if (!validSlot || targetId.HasValue || appliedMagnitude != 0 || damageKind.HasValue)
                    throw new ArgumentException("장착 사건의 사유와 이전·이후 슬롯이 일치해야 합니다.");
            }
            else if (stage == ItemEventStage.FactionTurnEnd)
            {
                bool selfDamage = activationKind == ItemActivationKind.SelfDamage;
                if (reason != ItemEventReason.Activated || targetId != holderId || oldItemKey != itemKey || newItemKey.HasValue ||
                    activationKind is not (ItemActivationKind.Healing or ItemActivationKind.Shield or ItemActivationKind.DefenseIncrease or
                        ItemActivationKind.BarrierGranted or ItemActivationKind.SelfDamage or ItemActivationKind.DefenseOverride) ||
                    (selfDamage ? damageKind != CombatDamageKind.ItemDamage || damageOrigin == null : damageKind.HasValue))
                    throw new ArgumentException("진영 턴 종료 발동에는 소지자, 소모 슬롯과 실제 효과가 필요합니다.");
            }
            else
            {
                if ((reason != ItemEventReason.Activated && reason != ItemEventReason.DuplicateEffect) ||
                    !targetId.HasValue || oldItemKey != itemKey || newItemKey.HasValue ||
                    (stage is ItemEventStage.AttackCompleted or ItemEventStage.VictorySettlement
                        ? damageKind.HasValue : !damageKind.HasValue))
                    throw new ArgumentException("발동 사건에는 대상·소모된 슬롯과 해당 단계의 피해 원인이 필요합니다.");
                if (reason == ItemEventReason.DuplicateEffect && (appliedMagnitude != 0 || stage == ItemEventStage.BeforeDamage))
                    throw new ArgumentException("중복 효과는 수치를 적용하지 않고 소모만 기록합니다.");
            }

            ItemKey = itemKey;
            HolderId = holderId;
            TargetId = targetId;
            Stage = stage;
            Reason = reason;
            AppliedMagnitude = appliedMagnitude;
            OldItemKey = oldItemKey;
            NewItemKey = newItemKey;
            DamageKind = damageKind;
            DamageOrigin = damageOrigin;
        }

        private static CombatEventKind EventKind(ItemEventStage stage)
        {
            return stage switch
            {
                ItemEventStage.BeforeDamage or ItemEventStage.AfterDamage or ItemEventStage.AttackCompleted or
                    ItemEventStage.FinalHealthLoss or ItemEventStage.FactionTurnEnd or ItemEventStage.VictorySettlement =>
                    CombatEventKind.ItemActivated,
                ItemEventStage.Equipment => CombatEventKind.ItemEquipmentChanged,
                ItemEventStage.Lifecycle => CombatEventKind.ItemDiscarded,
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
        }

        internal static CombatItemEvent DiscardedByDamage(int itemKey, EntityId holderId) =>
            new(itemKey, holderId, null, ItemEventStage.Lifecycle, ItemEventReason.DamageTaken, 0, itemKey, null);

        internal static CombatItemEvent GrantedShieldAtTurnEnd(int itemKey, EntityId holderId, int capacity) =>
            AtFactionTurnEnd(itemKey, holderId, ItemActivationKind.Shield, capacity);

        internal static CombatItemEvent AtFactionTurnEnd(int itemKey, EntityId holderId, ItemActivationKind activation,
            int magnitude, CombatDamageOrigin damageOrigin = null) =>
            new(itemKey, holderId, holderId, ItemEventStage.FactionTurnEnd, ItemEventReason.Activated, magnitude,
                itemKey, null, damageOrigin == null ? null : CombatDamageKind.ItemDamage, activation, damageOrigin);
    }
}
