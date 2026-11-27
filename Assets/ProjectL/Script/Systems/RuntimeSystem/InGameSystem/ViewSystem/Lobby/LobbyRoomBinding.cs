using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// 씬에 배치한 방에서 시설을 모읍니다. 원본 프리팹 구성은 DB에서 검사합니다.
    /// </summary>
    internal static class LobbyRoomBinding
    {
        internal static IReadOnlyList<LobbyFacilityView> Create(Transform root, LobbyFacilityHoverData hover)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (hover == null) throw new ArgumentNullException(nameof(hover));
            var facilities = root.GetComponentsInChildren<LobbyFacilityView>(true);
            LobbyVisualPrefabRules.ValidateFacilities(root, facilities, root.name);
            hover.ValidateLabels(root.gameObject);
            return Array.AsReadOnly(facilities);
        }
    }
}
