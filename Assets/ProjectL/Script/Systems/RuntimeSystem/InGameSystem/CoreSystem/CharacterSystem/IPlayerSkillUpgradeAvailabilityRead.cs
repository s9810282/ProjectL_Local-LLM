using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem
{
    /// <summary>
    /// 액티브 스킬 강화를 지금 할 수 있는지 읽는 좁은 계약이다. 챕터 진행(보스 클리어 부여·노드 진입 막기)이 쓴다.
    /// </summary>
    public interface IPlayerSkillUpgradeAvailabilityRead
    {
        /// <summary>
        /// 전투·Run·메인 규칙·강화 기회·원본 변경을 합친 결과다. <see cref="PlayerSkillUpgradeAvailability.CanApply"/>면 기회가 있고 지금 쓸 수 있다.
        /// </summary>
        PlayerSkillUpgradeAvailability ReadPlayerSkillUpgradeAvailability();
    }
}
