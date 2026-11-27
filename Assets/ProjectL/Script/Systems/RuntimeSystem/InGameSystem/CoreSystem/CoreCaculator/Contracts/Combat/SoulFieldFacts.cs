using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    public sealed class SoulFieldFacts
    {
        public long Id { get; }
        public EffectOriginKey Origin { get; }
        public CellCoord Cell { get; }
        /// <summary>영혼이 사라질 때까지 남은 아군·적군 합산 진영 턴 종료 횟수.</summary>
        public int RemainingFactionTurns { get; }
        public int RemainingUnitTurns => RemainingFactionTurns;
        public int HealAmount { get; }

        public SoulFieldFacts(long id, EffectOriginKey origin, CellCoord cell,
            int remainingUnitTurns, int healAmount)
        {
            if (id < 1) throw new ArgumentOutOfRangeException(nameof(id));
            if (!origin.IsValid) throw new ArgumentException("영혼 출처가 필요합니다.", nameof(origin));
            if (remainingUnitTurns < 1) throw new ArgumentOutOfRangeException(nameof(remainingUnitTurns));
            if (healAmount < 0) throw new ArgumentOutOfRangeException(nameof(healAmount));
            Id = id;
            Origin = origin;
            Cell = cell;
            RemainingFactionTurns = remainingUnitTurns;
            HealAmount = healAmount;
        }

        public bool SameValues(SoulFieldFacts other) => other != null && Id == other.Id &&
            Origin == other.Origin && Cell == other.Cell && RemainingFactionTurns == other.RemainingFactionTurns &&
            HealAmount == other.HealAmount;
    }

    /// <summary>전장 영혼의 불변 입력/최종값. 보유 카드의 영혼 개수와 별개다.</summary>
    public sealed class SoulFieldSnapshot
    {
        public static SoulFieldSnapshot Empty { get; } = new SoulFieldSnapshot(1, Array.Empty<SoulFieldFacts>());
        public long NextSoulId { get; }
        public IReadOnlyList<SoulFieldFacts> Entries { get; }

        public SoulFieldSnapshot(long nextSoulId, IReadOnlyList<SoulFieldFacts> entries)
        {
            if (nextSoulId < 1) throw new ArgumentOutOfRangeException(nameof(nextSoulId));
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var copy = new SoulFieldFacts[entries.Count];
            var ids = new HashSet<long>();
            for (int i = 0; i < copy.Length; i++)
            {
                var entry = entries[i] ?? throw new ArgumentException("영혼 값에는 null을 넣을 수 없습니다.");
                if (entry.Id >= nextSoulId || !ids.Add(entry.Id))
                    throw new ArgumentException("영혼 ID가 중복되거나 발급 범위를 벗어났습니다.");
                copy[i] = entry;
            }
            Array.Sort(copy, (a, b) => a.Id.CompareTo(b.Id));
            NextSoulId = nextSoulId;
            Entries = Array.AsReadOnly(copy);
        }

        public bool SameValues(SoulFieldSnapshot other)
        {
            if (other == null || NextSoulId != other.NextSoulId || Entries.Count != other.Entries.Count)
                return false;
            for (int i = 0; i < Entries.Count; i++)
                if (!Entries[i].SameValues(other.Entries[i])) return false;
            return true;
        }
    }

    public sealed class SoulFieldChange
    {
        public SoulFieldSnapshot Expected { get; }
        public SoulFieldSnapshot Final { get; }

        public SoulFieldChange(SoulFieldSnapshot expected, SoulFieldSnapshot final)
        {
            Expected = expected ?? throw new ArgumentNullException(nameof(expected));
            Final = final ?? throw new ArgumentNullException(nameof(final));
            if (final.NextSoulId < expected.NextSoulId)
                throw new ArgumentException("전투 중 영혼 ID 발급 번호를 되감을 수 없습니다.");
        }
    }

    /// <summary>캐릭터 성장/체력과 전장 영혼 소비를 함께 반영할 제안.</summary>
    public sealed class SoulActionChanges
    {
        public CharacterChanges Characters { get; }
        public SoulFieldChange Field { get; }
        public IReadOnlyList<long> ConsumedSoulIds { get; }

        public SoulActionChanges(CharacterChanges characters, SoulFieldChange field,
            IReadOnlyList<long> consumedSoulIds)
            : this(characters, field, consumedSoulIds, null)
        {
        }

        internal SoulActionChanges(CharacterChanges characters, SoulFieldChange field,
            IReadOnlyList<long> consumedSoulIds, IReadOnlyList<CombatEvent> events, MovementUndoResult undo = null)
        {
            Characters = characters ?? throw new ArgumentNullException(nameof(characters));
            Field = field ?? throw new ArgumentNullException(nameof(field));
            if (consumedSoulIds == null) throw new ArgumentNullException(nameof(consumedSoulIds));
            var expectedIds = new HashSet<long>();
            var finalIds = new HashSet<long>();
            foreach (var entry in field.Expected.Entries) expectedIds.Add(entry.Id);
            foreach (var entry in field.Final.Entries) finalIds.Add(entry.Id);
            // 합성한 명령에서는 생성과 수집이 같은 결과 안에 있을 수 있다. 그 경우 중간 필드와 수집 사건으로 입증한다.
            if (events != null)
            {
                foreach (long id in consumedSoulIds)
                {
                    if (id < field.Expected.NextSoulId) continue;
                    IncludeCollectedDuringCommand(field, events, consumedSoulIds, expectedIds);
                    break;
                }
            }
            var seen = new HashSet<long>();
            var copy = new long[consumedSoulIds.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                long id = consumedSoulIds[i];
                if (!seen.Add(id) || !expectedIds.Contains(id) || finalIds.Contains(id))
                    throw new ArgumentException("소비한 영혼은 수집 전에 존재하고 최종 필드에는 없어야 합니다.");
                copy[i] = id;
            }
            ConsumedSoulIds = Array.AsReadOnly(copy);
            if (undo == null) ValidateGrowth(characters, copy.Length);
            else
            {
                var restored = undo.Moves.SelectMany(m => m.RemovedEffects).OfType<MovementRecoveryReceipt>()
                    .Where(r => r.Souls.Count > 0).ToArray();
                var growth = restored.GroupBy(r => r.OwnedId.Value).ToDictionary(g => g.Key, g => g.Sum(r => r.Souls.Count));
                var souls = restored.SelectMany(r => r.Souls).ToArray();
                if (copy.Length != 0 || growth.Count != characters.Souls.Count || characters.Souls.Any(c =>
                    !growth.TryGetValue(c.Id, out int n) || c.ExpectedCount - c.FinalCount != n) ||
                    souls.Any(s => expectedIds.Contains(s.Id) || !field.Final.Entries.Any(s.SameValues)) ||
                    field.Expected.Entries.Any(s => !field.Final.Entries.Any(s.SameValues)) ||
                    field.Final.Entries.Count != field.Expected.Entries.Count + souls.Length || field.Final.NextSoulId != field.Expected.NextSoulId)
                    throw new ArgumentException("이동 취소의 영혼·성장 복원이 영수증과 다릅니다.");
            }
        }

        private static void IncludeCollectedDuringCommand(SoulFieldChange field, IReadOnlyList<CombatEvent> events,
            IReadOnlyList<long> consumedIds, HashSet<long> expectedIds)
        {
            var current = field.Expected;
            int index = 0;
            foreach (var fact in events)
            {
                if (fact is not CombatSoulEvent soul) continue;
                if (!current.SameValues(soul.Field.Expected))
                    throw new ArgumentException("영혼 사건의 예상 필드가 직전 결과와 다릅니다.", nameof(events));
                if (soul.Kind == CombatEventKind.SoulsCollected)
                    _ = new SoulActionChanges(soul.Characters, soul.Field, soul.ConsumedIds);
                foreach (long id in soul.ConsumedIds)
                {
                    if (index >= consumedIds.Count || consumedIds[index] != id)
                        throw new ArgumentException("영혼 수집 순서가 명령 결과와 다릅니다.", nameof(events));
                    index++;
                    if (id >= field.Expected.NextSoulId) expectedIds.Add(id);
                }
                current = soul.Field.Final;
            }
            if (index != consumedIds.Count || !current.SameValues(field.Final))
                throw new ArgumentException("영혼 사건이 명령의 최종 필드와 소비 목록을 설명해야 합니다.", nameof(events));
        }

        private SoulActionChanges(CharacterChanges characters, SoulActionChanges settled)
        {
            Characters = characters ?? throw new ArgumentNullException(nameof(characters));
            Field = settled.Field;
            ConsumedSoulIds = settled.ConsumedSoulIds;
            ValidateGrowth(characters, ConsumedSoulIds.Count);
        }

        internal SoulActionChanges WithCharacters(CharacterChanges characters) => new SoulActionChanges(characters, this);

        private static void ValidateGrowth(CharacterChanges characters, int consumedCount)
        {
            long growth = 0;
            foreach (var soul in characters.Souls)
            {
                growth = checked(growth + soul.FinalCount - soul.ExpectedCount);
                bool linked = false;
                foreach (var character in characters.Characters)
                    if (character.Expected.OwnedId == soul.Id && character.Final.OwnedId == soul.Id)
                        linked = true;
                if (!linked) throw new ArgumentException("성장할 보유 카드의 캐릭터 변경이 필요합니다.");
            }
            if (growth != consumedCount)
                throw new ArgumentException("영혼 개수 증가는 소비한 영혼 수와 같아야 합니다.");
        }
    }
}
