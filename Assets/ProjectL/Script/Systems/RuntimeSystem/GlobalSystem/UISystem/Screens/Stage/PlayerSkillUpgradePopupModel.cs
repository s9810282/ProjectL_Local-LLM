using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>강화 후보와 나란히 표시할 현재 메인 스킬의 이름·그림·효과입니다.</summary>
    internal sealed class PlayerSkillUpgradePopupModel : StageOfferPopupModel
    {
        internal string SkillName { get; private set; } = string.Empty;
        internal string SkillDescription { get; private set; } = string.Empty;
        internal Sprite SkillIcon { get; private set; }
        internal string SkillTag { get; private set; } = string.Empty;

        internal void ResetContent(string subtitle, string skillName = "", string skillDescription = "",
            Sprite skillIcon = null, string skillTag = "")
        {
            Reset("스킬 강화", subtitle, string.Empty, false, false);
            SkillName = skillName ?? string.Empty;
            SkillDescription = skillDescription ?? string.Empty;
            SkillIcon = skillIcon;
            SkillTag = skillTag ?? string.Empty;
        }
    }
}
