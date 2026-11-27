using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Run
{
    /// <summary>
    /// Core가 판단한 액티브 스킬 강화 기회 부여다. 챕터 이어가기 준비가 칸 하나로 실어 나르고, 같은 거래에서 설치한다.
    /// </summary>
    /// <remarks>
    /// 판단은 Core(<c>PlayerSkillUpgradeChanceRules.ShouldGrant</c>)가 하고, 이 값은 비교할 원본만 담는다.
    /// 판단은 메인 기록(스킬 보유·아직 강화 안 함)과 지금 기회에 기대므로, 설치 전에 로스터 판 번호와 기회가 판단 때와 같아야 한다.
    /// </remarks>
    public sealed class PlayerSkillUpgradeChanceGrant
    {
        /// <summary>설치할 기회다. 비어 있지 않다.</summary>
        public PlayerSkillUpgradeChance Grant { get; }
        /// <summary>판단에 쓴 지금 기회다.</summary>
        public PlayerSkillUpgradeChance ExpectedCurrent { get; }
        /// <summary>판단에 쓴 로스터 판 번호다.</summary>
        public long ExpectedRosterRevision { get; }

        public PlayerSkillUpgradeChanceGrant(PlayerSkillUpgradeChance grant, PlayerSkillUpgradeChance expectedCurrent,
            long expectedRosterRevision)
        {
            if (grant.IsEmpty) throw new ArgumentException("부여할 기회가 필요합니다.", nameof(grant));
            if (expectedRosterRevision < 0) throw new ArgumentOutOfRangeException(nameof(expectedRosterRevision));
            Grant = grant;
            ExpectedCurrent = expectedCurrent;
            ExpectedRosterRevision = expectedRosterRevision;
        }
    }
}
