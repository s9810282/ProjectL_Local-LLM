using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 전투 설치 때 미리 만들 유닛 표시 수와 고스트 키입니다(씬 표시 나누기 설계 DS6, GC 끊김 설계 GH6·계획 TP-6).
    /// </summary>
    /// <remarks>
    /// 셀 캐릭터(살아 있고 제외되지 않은 것 — 필드·손패·적 대기 모두)는 여기 한 곳에서 정하고, 고스트는 그중 플레이어 캐릭터 키만 셉니다.
    /// 적 본부 증원 풀의 키는 준비 때 이미 고정돼 있으므로 키별 최대 필드 적 수까지만 더합니다.
    /// 전투 중 소환되는 유닛은 키를 미리 몰라 넣지 않습니다. 미리 만들기 호출 차례(유닛 → 고스트 → 사건 Presenter)는 표시가 지킵니다.
    /// 가시 폭탄 부착물은 셀 캐릭터 중 가시 폭탄 특성을 가진 유닛이 있으면 하나입니다(가시 폭탄 View 인계 D6). 증원 풀은 키만 있어 특성을 보지 않습니다.
    /// 구조물은 따로 셉니다(구조물 HUD 자리로 만들어야 해서). 지금은 셀 캐릭터 중 음파 특성을 가진 유닛(1장 보스)이 있으면 발구르기 잔해 2개입니다
    /// (1장 보스 패턴 View 설계 SW8 — 첫 발구르기 끊김을 막음. Core 잔해 수는 베끼지 않고, 넘치면 그때 만듦). 설계 문구는 "필드에 음파 보스"이지만
    /// 셀 캐릭터 전체(손패·적 대기 포함)를 봅니다 — 보스는 필드에만 있어 결과가 같고, 셀 캐릭터 규칙을 하나로 둡니다(묶음 끝 검토 ⑨).
    /// </remarks>
    internal sealed class CombatPrewarmPlan
    {
        // 음파 보스가 있을 때 미리 만들 발구르기 잔해 수입니다(설계 SW8).
        private const int Stage1DebrisCount = 2;

        private readonly Dictionary<EntityKey, int> _counts;
        private readonly Dictionary<EntityKey, int> _structureCounts;
        private readonly List<EntityKey> _playerKeys;

        private CombatPrewarmPlan(Dictionary<EntityKey, int> counts, Dictionary<EntityKey, int> structureCounts, List<EntityKey> playerKeys,
            int thornBombAttachments)
        {
            _counts = counts;
            _structureCounts = structureCounts;
            _playerKeys = playerKeys;
            ThornBombAttachments = thornBombAttachments;
        }

        /// <summary>키별로 미리 만들 유닛 표시 수입니다.</summary>
        internal IReadOnlyDictionary<EntityKey, int> Counts => _counts;

        /// <summary>키별로 미리 만들 구조물 표시 수입니다(구조물 HUD 자리, 지금은 1장 보스 잔해만).</summary>
        internal IReadOnlyDictionary<EntityKey, int> StructureCounts => _structureCounts;

        /// <summary>미리 만들 유닛 표시의 키입니다(사건 Presenter가 공격 연출 값을 고르는 데 씀).</summary>
        internal IReadOnlyCollection<EntityKey> Keys => _counts.Keys;

        /// <summary>고스트를 미리 만들 플레이어 캐릭터 키입니다(처음 나온 차례).</summary>
        internal IReadOnlyList<EntityKey> PlayerKeys => _playerKeys;

        /// <summary>미리 만들 가시 폭탄 부착물 수입니다(0 또는 1).</summary>
        internal int ThornBombAttachments { get; }

        internal static CombatPrewarmPlan From(IReadOnlyList<CharacterData> characters, NexusReinforcementSpec reinforcements)
        {
            if (characters == null) throw new ArgumentNullException(nameof(characters));
            var counts = new Dictionary<EntityKey, int>();
            var playerKeys = new List<EntityKey>();
            bool hasThornBomb = false;
            bool hasSoundWave = false;
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterData character = characters[i];
                if (character.Health.IsDead || character.Area == CharacterRuntimeArea.Excluded)
                    continue;
                EntityKey key = character.CharacterKey;
                counts[key] = counts.TryGetValue(key, out int count) ? count + 1 : 1;
                if (character.Owner == Owner.Player && !playerKeys.Contains(key))
                    playerKeys.Add(key);
                if (!hasThornBomb)
                    hasThornBomb = HasThornBomb(character);
                if (!hasSoundWave)
                    hasSoundWave = CombatStage1BossCells.HasSoundWave(character);
            }
            if (reinforcements != null)
            {
                for (int i = 0; i < reinforcements.Pool.Count; i++)
                {
                    NexusReinforcementEntry entry = reinforcements.Pool[i];
                    int prepared = counts.TryGetValue(entry.UnitKey, out int count) ? count : 0;
                    counts[entry.UnitKey] = prepared + Math.Min(entry.Count, reinforcements.FieldEnemyLimit);
                }
            }
            var structureCounts = new Dictionary<EntityKey, int>();
            if (hasSoundWave)
                structureCounts.Add(EntityKey.Structure_Stage1Debris, Stage1DebrisCount);
            return new CombatPrewarmPlan(counts, structureCounts, playerKeys, hasThornBomb ? 1 : 0);
        }

        private static bool HasThornBomb(CharacterData character)
        {
            ReadOnlySpan<TraitStatusSnapshot> traits = character.Stats.TraitStatuses.Span;
            for (int i = 0; i < traits.Length; i++)
            {
                if (traits[i].Key == TraitKey.ThornBomb)
                    return true;
            }
            return false;
        }
    }
}
