using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots
{
    /// <summary>
    /// 회복 방문의 적용 기록이다. 금액·효과는 마지막 적용 하나(<see cref="AppliedOptionId"/>)의 값이고,
    /// <see cref="AppliedOptionIds"/>는 이번 방문에 적용한 모든 선택지다. 선택지마다 한 방문에 한 번 적용한다(2026-11-27).
    /// </summary>
    public sealed class RecoveryReceiptSnapshot
    {
        private static readonly RecoveryOptionId[] NoneApplied = Array.Empty<RecoveryOptionId>();

        /// <summary>마지막으로 적용한 선택지다.</summary>
        public RecoveryOptionId? AppliedOptionId { get; }
        /// <summary>이번 방문에 적용한 선택지 목록이다. 마지막 적용을 포함한다.</summary>
        public IReadOnlyList<RecoveryOptionId> AppliedOptionIds { get; }
        public int SpentAmount { get; }
        public int HealedAmount { get; }
        public int MaxHealthIncrease { get; }

        /// <param name="appliedOptionIds">이번 방문에 적용한 선택지들입니다. 비우면 마지막 적용 하나만 적용한 것으로 봅니다.</param>
        public RecoveryReceiptSnapshot(RecoveryOptionId? appliedOptionId, int spentAmount, int healedAmount, int maxHealthIncrease = 0,
            IReadOnlyList<RecoveryOptionId> appliedOptionIds = null)
        {
            if (appliedOptionId.HasValue && appliedOptionId.Value.IsEmpty)
                throw new ArgumentException("An applied option cannot have an empty ID.", nameof(appliedOptionId));
            if (spentAmount < 0) throw new ArgumentOutOfRangeException(nameof(spentAmount));
            if (healedAmount < 0) throw new ArgumentOutOfRangeException(nameof(healedAmount));
            if (maxHealthIncrease < 0) throw new ArgumentOutOfRangeException(nameof(maxHealthIncrease));
            if (healedAmount > 0 && maxHealthIncrease > 0)
                throw new ArgumentException("회복과 최대 체력 증가는 별도 구매여야 합니다.");
            if (!appliedOptionId.HasValue && (spentAmount != 0 || healedAmount != 0 || maxHealthIncrease != 0))
                throw new ArgumentException("Amounts must be zero when no option was applied.");

            AppliedOptionId = appliedOptionId;
            AppliedOptionIds = CopyApplied(appliedOptionId, appliedOptionIds);
            SpentAmount = spentAmount;
            HealedAmount = healedAmount;
            MaxHealthIncrease = maxHealthIncrease;
        }

        /// <summary>이번 방문에 이 선택지를 적용했는지다.</summary>
        public bool IsApplied(RecoveryOptionId id)
        {
            for (int i = 0; i < AppliedOptionIds.Count; i++)
                if (AppliedOptionIds[i] == id) return true;
            return false;
        }

        /// <summary>
        /// 적용 목록 규칙의 원본입니다(Buffer <c>CurrentRecoveryData</c>도 부름). 비면 마지막 적용 하나, 있으면 중복 없이 마지막을 포함해야 합니다.
        /// </summary>
        public static IReadOnlyList<RecoveryOptionId> CopyApplied(RecoveryOptionId? last, IReadOnlyList<RecoveryOptionId> applied)
        {
            if (applied == null || applied.Count == 0)
                return last.HasValue ? Array.AsReadOnly(new[] { last.Value }) : NoneApplied;
            if (!last.HasValue)
                throw new ArgumentException("적용 목록이 있으면 마지막 적용 선택지가 필요합니다.", nameof(applied));
            var seen = new HashSet<RecoveryOptionId>();
            var copy = new RecoveryOptionId[applied.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (applied[i].IsEmpty || !seen.Add(applied[i]))
                    throw new ArgumentException("적용 목록의 선택지가 비었거나 중복입니다.", nameof(applied));
                copy[i] = applied[i];
            }
            if (!seen.Contains(last.Value))
                throw new ArgumentException("적용 목록은 마지막 적용 선택지를 포함해야 합니다.", nameof(applied));
            return Array.AsReadOnly(copy);
        }
    }
}
