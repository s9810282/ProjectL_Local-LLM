using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>팝업에 그릴 아이템 하나의 값입니다. Presenter는 이 값만 보고 그립니다(아티팩트 팝업 계획 D17).</summary>
    internal readonly struct ArtifactPopupItem
    {
        internal int InstanceId { get; }
        /// <summary>배치 아이템은 보드 절대 셀, Pool 아이템은 정의 기준 로컬 셀입니다. 다시 회전·이동하지 않습니다.</summary>
        internal IReadOnlyList<CellCoord> Cells { get; }
        internal GameObject ModelPrefab { get; }
        internal Rotation4 Rotation { get; }
        /// <summary>Idle·Drop·드롭 이펙트 연출입니다(아티팩트 Drop·Idle 설계 §6). 없으면 null이고 움직이지 않는 모델입니다.</summary>
        internal ArtifactPresentationData Presentation { get; }

        internal ArtifactPopupItem(int instanceId, IReadOnlyList<CellCoord> cells,
            GameObject modelPrefab, Rotation4 rotation = Rotation4.R0, ArtifactPresentationData presentation = null)
        {
            InstanceId = instanceId;
            Cells = cells ?? throw new ArgumentNullException(nameof(cells));
            ModelPrefab = modelPrefab != null ? modelPrefab : throw new ArgumentNullException(nameof(modelPrefab));
            Rotation = rotation;
            Presentation = presentation;
        }
    }

    /// <summary>팝업에 그릴 보드 전체의 값입니다. 크기는 Buffer의 현재 크기입니다(D6).</summary>
    internal sealed class ArtifactPopupBoard
    {
        internal int Width { get; }
        internal int Height { get; }
        internal IReadOnlyList<ArtifactPopupItem> PlacedItems { get; }
        internal IReadOnlyList<ArtifactPopupItem> PoolItems { get; }

        internal ArtifactPopupBoard(int width, int height,
            IReadOnlyList<ArtifactPopupItem> placedItems, IReadOnlyList<ArtifactPopupItem> poolItems)
        {
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width));
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height));
            Width = width;
            Height = height;
            PlacedItems = placedItems ?? throw new ArgumentNullException(nameof(placedItems));
            PoolItems = poolItems ?? throw new ArgumentNullException(nameof(poolItems));
        }
    }
}
