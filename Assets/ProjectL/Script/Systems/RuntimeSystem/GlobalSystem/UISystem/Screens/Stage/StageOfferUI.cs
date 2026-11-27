using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>
    /// 이벤트 스테이지(용병·상점·훈련·회복) 공통 화면입니다. 상점·훈련소·회복은 입력 연결·잠금·열림 인수가
    /// 서로 부딪치지 않게 인스턴스를 나누고, 훈련소 디자인은 TrainingUI 프리팹에서 독립 편집합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StageOfferUI : StageOfferScreenUI
    {
        [Tooltip("이 인스턴스의 등록 ID입니다. 일반 상점은 Shop, 훈련소는 Training, 회복은 Recovery입니다.")]
        [SerializeField] private UIId screenId = UIId.Shop;

        public override UIId ID => screenId;
        public override UIId ParentID => UIId.StageScreenRoot;

        protected override bool RequiresScrollPresentation => true;

        // 이벤트·아이템 상점·용병 고용은 종이를 접고 맵을 둘러본 뒤 다시 펼 수 있습니다(비전투 팝업 접기 설계 D1).
        protected override bool RequiresMinimizeControl => true;

        internal void BindUnitOfferInfo(NonCombatUnitInfoUI detail)
        {
            if (ID != UIId.Shop || Layout is not StageOfferLayoutView offers)
                throw new InvalidOperationException($"[UIId.Shop] '{name}'의 layout은 상점의 StageOfferLayoutView여야 합니다.");
            offers.BindUnitOfferInfo(detail);
        }
    }
}
