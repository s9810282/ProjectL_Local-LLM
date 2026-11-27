using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>등록된 선택 화면이 자식 레이아웃에 위임하는 표시와 입력입니다.</summary>
    public abstract class StageOfferLayoutBase : MonoBehaviour
    {
        internal abstract ScrollPanelPresentation ScrollPresentation { get; }
        /// <summary>접기·펴기 위젯입니다. 접기를 쓰지 않는 레이아웃은 null입니다(필수 여부는 소유 화면이 검사).</summary>
        internal virtual ScrollPopupMinimizeControl MinimizeControl => null;
        internal virtual void TryPrepare(UIBase owner) => Prepare(owner);
        internal abstract void Prepare(UIBase owner);
        internal abstract void Validate();
        internal abstract void SetVisible(bool visible);
        internal abstract void BindInput(IStageOfferInput input);
        internal virtual void BindHover(IUITextPresentation text) { }
        internal abstract void Render(StageOfferPopupModel model);
        internal abstract void SetInteractable(bool interactable);
        internal abstract void FocusFirstCard();
    }
}
