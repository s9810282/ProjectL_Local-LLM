using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Current
{
    /// <summary>
    /// 현재 회복 스테이지의 고정 선택지와 소비 기록이다. 선택지마다 한 방문에 한 번 적용하고(2026-11-27),
    /// 금액·효과 칸은 마지막 적용의 값이다.
    /// </summary>
    public sealed class CurrentRecoveryData
    {
        public CharacterInstanceId MainId { get; }
        public RecoveryEntryContext Context { get; }
        public IReadOnlyList<RecoveryOptionSpec> Options { get; }
        /// <summary>마지막으로 적용한 선택지다.</summary>
        public RecoveryOptionId? AppliedOptionId { get; }
        /// <summary>이번 방문에 적용한 선택지 목록이다. 마지막 적용을 포함한다.</summary>
        public IReadOnlyList<RecoveryOptionId> AppliedOptionIds { get; }
        public int PaidAmount { get; }
        public int HealedAmount { get; }
        public int MaxHealthIncrease { get; }

        internal CurrentRecoveryData(IReadOnlyList<RecoveryOptionSpec> options,
            RecoveryOptionId? applied = null, int paid = 0, int healed = 0, CharacterInstanceId mainId = default, int maxHealthIncrease = 0,
            IReadOnlyList<RecoveryOptionId> appliedOptions = null)
        {
            MainId = mainId;
            Options = CopyOptions(options);
            AppliedOptionId = applied;
            AppliedOptionIds = RecoveryReceiptSnapshot.CopyApplied(applied, appliedOptions);
            foreach (RecoveryOptionId id in AppliedOptionIds)
                if (!TryGetOption(id, out _))
                    throw new ArgumentException("적용한 회복 선택지가 이 방문의 선택지가 아닙니다.", nameof(appliedOptions));
            PaidAmount = paid;
            HealedAmount = healed;
            MaxHealthIncrease = maxHealthIncrease;
        }

        internal CurrentRecoveryData(IReadOnlyList<RecoveryOptionSpec> options, RecoveryEntryContext context,
            RecoveryOptionId? applied = null, int paid = 0, int healed = 0, CharacterInstanceId mainId = default, int maxHealthIncrease = 0,
            IReadOnlyList<RecoveryOptionId> appliedOptions = null)
            : this(options, applied, paid, healed, mainId, maxHealthIncrease, appliedOptions)
        {
            // 명시적으로 받은 문맥은 기본값을 포함해 모든 필드를 다시 검증한다.
            Context = new RecoveryEntryContext(context.EntryId, context.ChapterKey, context.NodeId, context.StageKey);
        }

        internal static IReadOnlyList<RecoveryOptionSpec> CopyOptions(IReadOnlyList<RecoveryOptionSpec> options)
        {
            if (options == null || options.Count == 0) throw new ArgumentException("회복 선택지가 필요합니다.");
            var ids = new HashSet<RecoveryOptionId>();
            var copy = new RecoveryOptionSpec[options.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (options[i] == null || !ids.Add(options[i].Id))
                    throw new ArgumentException("회복 선택지 ID가 중복되거나 비어 있습니다.");
                copy[i] = options[i];
            }
            return Array.AsReadOnly(copy);
        }

        public bool TryGetOption(RecoveryOptionId id, out RecoveryOptionSpec option)
        {
            foreach (var candidate in Options)
                if (candidate.Id == id) { option = candidate; return true; }
            option = null;
            return false;
        }

        /// <summary>이번 방문에 이 선택지를 적용했는지다.</summary>
        public bool IsApplied(RecoveryOptionId id)
        {
            for (int i = 0; i < AppliedOptionIds.Count; i++)
                if (AppliedOptionIds[i] == id) return true;
            return false;
        }

        // 회복이 실제로 효과가 있어야 한다는 규칙은 Core(CharacterRecoveryCalculator)가 소유한다. 여기서는 값 범위만 본다.
        // 같은 선택지는 한 방문에 한 번만 적용한다. 다른 선택지는 이어서 적용한다.
        internal CurrentRecoveryData WithRecovery(RecoveryOptionId id, int paid, int healed, int maxHealthIncrease = 0)
        {
            if (IsApplied(id) || !TryGetOption(id, out var option) ||
                option.Cost != paid || healed < 0 || maxHealthIncrease < 0)
                throw new InvalidOperationException("회복 선택지의 소비 상태가 맞지 않습니다.");
            var applied = new RecoveryOptionId[AppliedOptionIds.Count + 1];
            for (int i = 0; i < AppliedOptionIds.Count; i++) applied[i] = AppliedOptionIds[i];
            applied[applied.Length - 1] = id;
            return Context.EntryId.IsEmpty
                ? new CurrentRecoveryData(Options, id, paid, healed, MainId, maxHealthIncrease, applied)
                : new CurrentRecoveryData(Options, Context, id, paid, healed, MainId, maxHealthIncrease, applied);
        }
    }
}
