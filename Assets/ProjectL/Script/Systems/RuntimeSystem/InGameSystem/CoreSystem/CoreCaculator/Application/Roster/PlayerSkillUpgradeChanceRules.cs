using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Roster
{
    /// <summary>
    /// 액티브 스킬 강화 기회 규칙이다. 메인·스킬·갈래 규칙(<see cref="PlayerSkillUpgradeRules"/>) 위의 층이며 그 규칙을 바꾸지 않는다.
    /// </summary>
    public static class PlayerSkillUpgradeChanceRules
    {
        /// <summary>
        /// 메인 규칙 결과에 기회를 더한 강화 가능 여부다. 메인 규칙이 실패면 그 이유를 그대로, 아니면 기회가 없을 때
        /// <see cref="PlayerSkillUpgradeFailureReason.NoUpgradeChance"/>를 돌려준다.
        /// </summary>
        public static PlayerSkillUpgradeFailureReason Admission(PlayerSkillUpgradeFailureReason mainFailure,
            PlayerSkillUpgradeChance chance)
        {
            if (mainFailure != PlayerSkillUpgradeFailureReason.None) return mainFailure;
            return chance.IsEmpty ? PlayerSkillUpgradeFailureReason.NoUpgradeChance : PlayerSkillUpgradeFailureReason.None;
        }

        /// <summary>
        /// 보스 클리어로 기회를 줄지다. 가용성 결과(전투·Run·메인 규칙·기회·원본 변경을 합친 것)가 "기회만 없음"일 때만 준다.
        /// 스킬이 없거나 이미 강화했거나 기회가 이미 있으면 주지 않는다 — 쓸 수 없는 기회를 만들지 않는다.
        /// </summary>
        public static bool ShouldGrant(PlayerSkillUpgradeFailureReason availabilityFailure)
            => availabilityFailure == PlayerSkillUpgradeFailureReason.NoUpgradeChance;
    }
}
