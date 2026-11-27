using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster
{
    /// <summary>새 Run을 시작하기 전 후보 하나의 기본 공격 사거리, 시작 특성, 등록 스킬이다.</summary>
    public sealed class RunStartMainCandidate
    {
        public RunStartMainCandidate(EntityKey key, int attackRange, IEnumerable<TraitKey> traits, PlayerSkillKey activeSkill)
        {
            if (traits == null) throw new ArgumentNullException(nameof(traits));
            Key = key;
            AttackRange = attackRange;
            Traits = Array.AsReadOnly(traits.ToArray());
            ActiveSkill = activeSkill;
        }

        public EntityKey Key { get; }
        public int AttackRange { get; }
        public IReadOnlyList<TraitKey> Traits { get; }
        public PlayerSkillKey ActiveSkill { get; }
    }

    /// <summary>로드아웃의 작성 기본 메인과 선택 가능한 후보를 담는 읽기 전용 응답이다.</summary>
    public sealed class RunStartMainOptions
    {
        public int LoadoutKey { get; }
        public EntityKey DefaultMainCharacterKey { get; }
        public IReadOnlyList<EntityKey> CandidateKeys { get; }
        /// <summary>Core 조회가 반환한 후보의 시작 정보다. 키만 받은 기존 생성자는 빈 목록을 제공한다.</summary>
        public IReadOnlyList<RunStartMainCandidate> Candidates { get; } = Array.Empty<RunStartMainCandidate>();

        public RunStartMainOptions(IReadOnlyList<RunStartMainCandidate> candidates, int loadoutKey, EntityKey defaultMainCharacterKey)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            Candidates = Array.AsReadOnly(candidates.OrderBy(candidate => candidate.Key).ToArray());
            CandidateKeys = Array.AsReadOnly(Candidates.Select(candidate => candidate.Key).ToArray());
            LoadoutKey = loadoutKey;
            DefaultMainCharacterKey = defaultMainCharacterKey;
        }

        public RunStartMainOptions(int loadoutKey, EntityKey defaultMainCharacterKey,
            IReadOnlyList<EntityKey> candidateKeys)
        {
            if (candidateKeys == null)
                throw new ArgumentNullException(nameof(candidateKeys));

            LoadoutKey = loadoutKey;
            DefaultMainCharacterKey = defaultMainCharacterKey;
            CandidateKeys = Array.AsReadOnly(candidateKeys.ToArray());
        }
    }
}
