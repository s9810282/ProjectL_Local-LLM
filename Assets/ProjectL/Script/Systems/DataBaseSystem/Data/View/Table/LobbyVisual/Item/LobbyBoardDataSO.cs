using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item
{
    /// <summary>
    /// 로비 시작 방향과 시설별 서는 자리(바라보는 방향·멈출 거리)를 입력합니다.
    /// 시작 위치는 방 프리팹의 피벗, 서는 자리의 기준은 시설 오브젝트의 피벗입니다(로비 설계 §18).
    /// </summary>
    [CreateAssetMenu(fileName = "NewLobbyBoardData", menuName = "ProjectL/Database/View/LobbyBoardData")]
    internal sealed class LobbyBoardDataSO : DatabaseItem
    {
        [Header("시작 방향")]
        [Tooltip("로비에 들어올 때 바라보는 방향입니다(LobbyRoot 기준, R0 = +Z). 위치는 방 프리팹(Lobby)의 피벗입니다.")]
        [SerializeField] private Rotation4 startFacing = Rotation4.R0;
        [Header("시설 서는 자리")]
        [Tooltip("시설 종류마다 한 줄입니다. 서는 자리 = 시설 오브젝트 피벗에서 바라보는 방향의 반대로 멈출 거리만큼 떨어진 곳입니다.")]
        [SerializeField] private FacilityArrivalInput[] facilityArrivals =
        {
            new(LobbyFacilityKind.Artifact, Rotation4.R270, 2.5f),
            new(LobbyFacilityKind.StageEntry, Rotation4.R0, 2.6f),
            new(LobbyFacilityKind.Deck, Rotation4.R90, 5.2f)
        };

        public override IData GetData()
        {
            var arrivals = new List<KeyValuePair<LobbyFacilityKind, LobbyBoardData.Arrival>>(facilityArrivals.Length);
            // 직렬화 배열과 [Serializable] 원소는 Unity가 늘 채우므로 null은 검사하지 않습니다(로비 리팩토링 2차 설계 N-31).
            foreach (FacilityArrivalInput input in facilityArrivals)
                arrivals.Add(input.GetData());
            return new LobbyBoardData(startFacing, arrivals);
        }

        /// <summary>Inspector의 시설 종류·방향·멈출 거리를 읽기 전용 값으로 변환합니다.</summary>
        [Serializable]
        private sealed class FacilityArrivalInput
        {
            [SerializeField] private LobbyFacilityKind kind;
            [Tooltip("도착 뒤 바라보는 방향입니다. 시설 쪽을 고릅니다(R0 = +Z, R90 = +X, R180 = -Z, R270 = -X).")]
            [SerializeField] private Rotation4 facing;
            [Tooltip("시설 오브젝트 피벗에서 이만큼 떨어져 섭니다(LobbyRoot 단위, 0 이상).")]
            [SerializeField] private float stopDistance;

            internal FacilityArrivalInput(LobbyFacilityKind kind, Rotation4 facing, float stopDistance)
            {
                this.kind = kind;
                this.facing = facing;
                this.stopDistance = stopDistance;
            }

            internal KeyValuePair<LobbyFacilityKind, LobbyBoardData.Arrival> GetData() =>
                new(kind, new LobbyBoardData.Arrival(facing, stopDistance));
        }
    }
}
