using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>비전투 스테이지 화면의 부모 수명입니다. 자식 화면은 각자 열고 닫습니다.</summary>
    public sealed class StageScreenRootUI : UIBase
    {
        [SerializeField] private StageOfferUI shopUI;
        [SerializeField] private TrainingUI trainingUI;
        [SerializeField] private StageOfferUI recoveryUI;

        public StageScreenRootUI()
        {
            Policy = UIOpenPolicy.Parallel;
        }

        public override UIId ID => UIId.StageScreenRoot;

        internal StageOfferUI ShopScreen => shopUI;
        internal StageOfferUI RecoveryScreen => recoveryUI;

        /// <summary>공통 부모와 상점·회복 화면 구성을 검사합니다. 훈련소는 별도로 사용 가능 여부를 판정합니다.</summary>
        internal void ValidateComposition()
        {
            if (OwnerGroup != null || ParentID != UIId.None)
            {
                throw new InvalidOperationException("[StageScreenRootUI] 화면 부모는 독립 등록 루트여야 합니다.");
            }
            if (shopUI == null)
                throw new InvalidOperationException($"[StageScreenRootUI] {nameof(shopUI)} 연결이 필요합니다.");
            if (recoveryUI == null)
                throw new InvalidOperationException($"[StageScreenRootUI] {nameof(recoveryUI)} 연결이 필요합니다.");
            if (shopUI == recoveryUI || shopUI.ID != UIId.Shop || recoveryUI.ID != UIId.Recovery)
                throw new InvalidOperationException($"[StageScreenRootUI] {nameof(shopUI)}의 screenId는 Shop, {nameof(recoveryUI)}의 screenId는 Recovery여야 합니다.");
            ValidateChild(shopUI, nameof(shopUI));
            shopUI.Validate();
            ValidateChild(recoveryUI, nameof(recoveryUI));
            recoveryUI.Validate();
        }

        /// <summary>구성이 잘못된 훈련소는 연결하지 않습니다. 상점과 회복의 구성에는 영향을 주지 않습니다.</summary>
        internal TrainingUI FindAvailableTrainingScreen()
        {
            if (trainingUI == null || trainingUI.gameObject.scene != gameObject.scene ||
                trainingUI.transform == transform || !trainingUI.transform.IsChildOf(transform) || trainingUI.OwnerGroup != null)
            {
                StageUIConfigurationWarning.Report(this, "훈련소 (UIId.Training)",
                    "Inspector의 Training UI (trainingUI)에 같은 씬에서 StageScreenRoot 아래에 배치한 TrainingUI 컴포넌트를 연결하세요.");
                return null;
            }

            try
            {
                trainingUI.Validate();
                return trainingUI;
            }
            catch (InvalidOperationException error)
            {
                StageUIConfigurationWarning.Report(trainingUI, "훈련소 (UIId.Training)", error.Message);
                return null;
            }
        }

        private void ValidateChild(UIBase screen, string field)
        {
            if (screen.gameObject.scene != gameObject.scene || screen.transform.parent != transform ||
                screen.OwnerGroup != null || screen.ParentID != ID)
            {
                throw new InvalidOperationException(
                    $"[StageScreenRootUI] {field}는 같은 씬의 실제 자식이며 그룹 멤버가 아닌 독립 등록 자식이어야 합니다.");
            }
        }

        /// <summary>부모 표시 수명이 끝났음을 알립니다.</summary>
        internal event Action Hidden;

        protected override void OnUIHidden() => Hidden?.Invoke();
    }
}
