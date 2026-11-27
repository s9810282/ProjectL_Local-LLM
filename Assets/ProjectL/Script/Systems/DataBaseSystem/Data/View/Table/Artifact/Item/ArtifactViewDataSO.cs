using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>아티팩트 표현 데이터를 입력하고 조회마다 새 읽기 전용 데이터를 만듭니다(DB 규칙 P2).</summary>
    [CreateAssetMenu(
        fileName = "ArtifactViewData",
        menuName = "ProjectL/Database/View/Artifact View Data")]
    public sealed class ArtifactViewDataSO : DatabaseItem
    {
        // 칸 이름은 옛 직렬화 경로 그대로라 에셋 값이 유지됩니다.
        [SerializeField]
        private Input artifactViewData = new();

        public override IData GetData() => artifactViewData.ToData();

        [Serializable]
        private sealed class Input
        {
            [Header("Identity")]
            [SerializeField, Min(0)]
            private int artifactId;

            [Header("UI")]
            [SerializeField]
            private string displayName;

            [SerializeField, TextArea(3, 8)]
            private string description;

            [SerializeField]
            private Sprite icon;

            [Header("World")]
            [Tooltip("아티팩트 판에 놓은 모델과 끄는 동안 보이는 모델의 프리팹입니다. 필수이며, 비우면 DB를 만들 때 예외입니다.")]
            [SerializeField]
            private GameObject prefab;

            [Tooltip("보유 목록에서 처음 꺼낼 때의 방향입니다. 모델과 점유 칸에 함께 적용됩니다.")]
            [SerializeField]
            private Rotation4 initialPlacementRotation = Rotation4.R0;

            [Header("Presentation")]
            [Tooltip("Idle·Drop 애니메이션과 드롭 이펙트 목록입니다(선택). 비우면 지금처럼 움직이지 않는 모델이고 드롭 이펙트도 없습니다. "
                + "클립을 넣은 연출이면 위 프리팹의 Animator 오브젝트에 ArtifactModelView가 하나 있어야 합니다.")]
            [SerializeField]
            private ArtifactPresentationSO presentation;

            internal ArtifactViewData ToData() => new(artifactId, displayName, description, icon, prefab,
                presentation != null ? presentation.ToData() : null, initialPlacementRotation);
        }
    }
}
