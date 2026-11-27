using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills
{
    public enum PlayerSkillUpgradeFailureReason
    {
        None = 0,
        NoActiveRun,
        InBattle,
        InvalidMain,
        NoSkillConfigured,
        InvalidBranch,
        AlreadyUpgraded,
        SourceChanged,
        /// <summary>메인·스킬 조건은 맞지만 이번 Run에 강화 기회가 없다. 판정 순서는 <c>PlayerSkillUpgradeChanceRules.Admission</c>이 정한다.</summary>
        NoUpgradeChance
    }

    public sealed class PlayerSkillUpgradeAvailability
    {
        public RunId RunId { get; }
        public long RosterRevision { get; }
        public CharacterInstanceId MainId { get; }
        public PlayerSkillDefinition Definition { get; }
        public PlayerSkillUpgradeKey CurrentBranch { get; }
        /// <summary>이번 Run에 남은 강화 기회다. 화면 문구(어느 보스 보상인지)와 적용 때 기대 값으로 쓴다.</summary>
        public PlayerSkillUpgradeChance Chance { get; }
        /// <summary>강화 기회가 있고 지금 쓸 수 있다. 챕터 진행은 이 값이 참인 동안 다음 노드 진입을 막는다.</summary>
        public bool CanApply => FailureReason == PlayerSkillUpgradeFailureReason.None;
        public PlayerSkillUpgradeFailureReason FailureReason { get; }

        public PlayerSkillUpgradeAvailability(RunId runId, long rosterRevision, CharacterInstanceId mainId,
            PlayerSkillDefinition definition, PlayerSkillUpgradeKey currentBranch, PlayerSkillUpgradeFailureReason failureReason,
            PlayerSkillUpgradeChance chance)
        {
            if (rosterRevision < 0) throw new ArgumentOutOfRangeException(nameof(rosterRevision));
            RunId = runId;
            RosterRevision = rosterRevision;
            MainId = mainId;
            Definition = definition;
            CurrentBranch = currentBranch;
            FailureReason = failureReason;
            Chance = chance;
        }
    }

    public sealed class PlayerSkillUpgradeApplyResult
    {
        public bool Succeeded => FailureReason == PlayerSkillUpgradeFailureReason.None;
        public PlayerSkillUpgradeFailureReason FailureReason { get; }
        public RunId RunId { get; }
        public CharacterInstanceId MainId { get; }
        public PlayerSkillKey SkillKey { get; }
        public PlayerSkillUpgradeKey Branch { get; }
        public long RosterRevision { get; }

        public PlayerSkillUpgradeApplyResult(PlayerSkillUpgradeFailureReason failureReason, RunId runId,
            CharacterInstanceId mainId, PlayerSkillKey skillKey, PlayerSkillUpgradeKey branch, long rosterRevision)
        {
            if (rosterRevision < 0) throw new ArgumentOutOfRangeException(nameof(rosterRevision));
            FailureReason = failureReason;
            RunId = runId;
            MainId = mainId;
            SkillKey = skillKey;
            Branch = branch;
            RosterRevision = rosterRevision;
        }
    }
}
