using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>아티팩트를 화면에 표시하는 데 사용하는 데이터입니다. 조회마다 새로 만드는 읽기 전용 값입니다.</summary>
    /// <remarks>같은 폴더의 다른 Data처럼 internal입니다(로비 리팩토링 2차 설계 N-74).</remarks>
    internal sealed class ArtifactViewData : IData
    {
        /// <param name="presentation">Idle·Drop·드롭 이펙트 연출입니다. 없으면 null이고 지금처럼 움직이지 않는 모델입니다.</param>
        internal ArtifactViewData(int artifactId, string displayName, string description, Sprite icon, GameObject prefab,
            ArtifactPresentationData presentation = null, Rotation4 initialPlacementRotation = Rotation4.R0)
        {
            ArtifactId = artifactId;
            DisplayName = displayName;
            Description = description ?? string.Empty;
            Icon = icon;
            Prefab = prefab;
            Presentation = presentation;
            InitialPlacementRotation = initialPlacementRotation;
        }

        internal int ArtifactId { get; }
        internal string DisplayName { get; }
        internal string Description { get; }
        /// <summary>아티팩트 팝업 보유 목록 아이콘입니다. 비워 두면 목록에서 점유 칸 모양을 표시합니다.</summary>
        internal Sprite Icon { get; }
        /// <summary>아티팩트 판·끌기 표시에 쓰는 모델입니다. 필수입니다(로비 재평가 R-M-03).</summary>
        internal GameObject Prefab { get; }
        /// <summary>보유 목록에서 집을 때 적용하는 초기 배치 방향입니다.</summary>
        internal Rotation4 InitialPlacementRotation { get; }
        /// <summary>Idle·Drop·드롭 이펙트 연출입니다(아티팩트 Drop·Idle 설계 §3.1). 없으면 null입니다.</summary>
        internal ArtifactPresentationData Presentation { get; }

        internal void Validate()
        {
            if (ArtifactId < 0)
            {
                throw new InvalidOperationException(
                    "[ArtifactViewData] ArtifactId는 0 이상이어야 합니다.");
            }

            if (string.IsNullOrWhiteSpace(DisplayName))
            {
                throw new InvalidOperationException(
                    $"[ArtifactViewData] 표시 이름이 필요합니다. ID: {ArtifactId}");
            }

            ViewPrefabRules.RequirePrefabAsset(Prefab, $"[ArtifactViewData] ID {ArtifactId} 프리팹");
            // 클립이 있는 연출만 재생할 Animator 자리가 필요합니다. 이펙트만 있는 연출·연출 없음은 프리팹을 보지 않습니다(설계 §3.3·§7.3).
            if (Presentation != null && Presentation.HasClip && ArtifactModelView.FindIn(Prefab) == null)
            {
                throw new InvalidOperationException(
                    $"[ArtifactViewData] ID {ArtifactId}: 연출에 클립이 있는데 프리팹 '{Prefab.name}'에 ArtifactModelView가 없습니다. Animator 오브젝트에 붙이세요.");
            }
        }
    }
}
