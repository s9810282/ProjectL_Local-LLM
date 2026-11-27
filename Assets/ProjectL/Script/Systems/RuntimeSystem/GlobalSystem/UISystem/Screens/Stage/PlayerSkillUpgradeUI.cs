using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>보스 클리어로 얻은 플레이어 스킬 강화의 갈래를 고르는 화면입니다.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSkillUpgradeUI : StageOfferScreenUI
    {
        public PlayerSkillUpgradeUI() => Policy = UIOpenPolicy.Parallel;

        public override UIId ID => UIId.PlayerSkillUpgrade;
        protected override bool RequiresScrollPresentation => true;

        internal override void Validate()
        {
            if (Layout is not PlayerSkillUpgradeLayout)
                throw new System.InvalidOperationException("[PlayerSkillUpgradeUI] 선택 후 확정할 PlayerSkillUpgradeLayout을 연결하세요.");
            base.Validate();
        }
    }
}
