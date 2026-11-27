using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>드래그 모델·프리뷰만 표시합니다. 보드 갱신 계약과 분리해 필요한 동작만 전달합니다.</summary>
    internal interface IArtifactDragPresenter
    {
        /// <param name="presentation">그 아티팩트의 연출입니다(없으면 null). 드래그 모델의 Idle에 씁니다. 같은 프리팹을 다른 연출이 쓸 수 있어 따로 받습니다(아티팩트 Drop·Idle 계획 TP-6).</param>
        void BeginDrag(GameObject prefab, ArtifactPresentationData presentation, int instanceId, bool placed);
        void MoveDragPivot(Vector3? localPosition, Rotation4 rotation);
        void ClearPreview();
        void ShowPreview(ArtifactPlacementPreview preview, int width, int height);
        void EndDrag();
    }
}
