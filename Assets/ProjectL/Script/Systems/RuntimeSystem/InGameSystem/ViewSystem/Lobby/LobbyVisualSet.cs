using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>씬에 배치한 캐릭터 시작 기준과 클릭 시설입니다.</summary>
    internal sealed class LobbyVisualSet
    {
        internal IReadOnlyList<LobbyFacilityView> Facilities { get; }
        internal Transform Start { get; }

        private LobbyVisualSet(Transform start, IReadOnlyList<LobbyFacilityView> facilities)
        {
            Start = start;
            Facilities = facilities;
        }

        internal static LobbyVisualSet Bind(Transform start, Transform facilitiesRoot, LobbyFacilityHoverData hover) =>
            new(start, LobbyRoomBinding.Create(facilitiesRoot, hover));
    }
}
