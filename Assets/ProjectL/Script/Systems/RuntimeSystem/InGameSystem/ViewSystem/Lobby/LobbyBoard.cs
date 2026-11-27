using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// 연결 때 씬의 시작·시설 기준과 배치판 SO 값으로 자세를 한 번 계산합니다.
    /// 서는 자리 식의 유일한 자리이며 씬 Anchor에는 쓰지 않습니다(로비 설계 §18 LS1·LS2).
    /// 연결 동안 <c>WorldRoot</c>·방·시설은 움직이지 않습니다.
    /// </summary>
    internal sealed class LobbyBoard
    {
        private readonly Dictionary<LobbyFacilityKind, Pose> _arrivals = new();

        /// <summary>시작 위치는 씬 기준점, 방향은 배치판 SO의 시작 방향입니다.</summary>
        internal Pose Start { get; }

        /// <param name="start">씬에 배치한 시작 기준입니다.</param>
        /// <param name="facilities">씬에서 모은 시설입니다. 종류마다 하나입니다.</param>
        internal LobbyBoard(LobbyBoardData layout, Transform worldRoot, Transform start,
            IReadOnlyList<LobbyFacilityView> facilities)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (worldRoot == null) throw new ArgumentNullException(nameof(worldRoot));
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (facilities == null) throw new ArgumentNullException(nameof(facilities));
            // 배치판 값은 DB 생성(LobbyVisualTable) 때 검사가 끝났습니다(로비 리팩토링 설계 LR5-3).
            Quaternion rootRotation = worldRoot.rotation;
            Vector3 origin = start.position;
            Start = Checked(origin, rootRotation * BoardRotation.Yaw(layout.StartFacing));
            foreach (LobbyFacilityKind kind in LobbyFacilityKinds.All)
                _arrivals.Add(kind, Calculate(layout.ArrivalOf(kind), Find(facilities, kind), origin.y, rootRotation));
        }

        internal Pose GetArrival(LobbyFacilityKind kind) => _arrivals.TryGetValue(kind, out Pose pose)
            ? pose
            : throw new InvalidOperationException($"[Lobby] 서는 자리를 대응할 시설 종류가 올바르지 않습니다({kind}).");

        // 시설 피벗의 XZ에서 바라보는 방향의 반대로 멈출 거리만큼 물러난 점입니다. 높이는 방 피벗 높이 하나입니다(설계 §18.5 P2·P3).
        // WorldRoot는 Y축 회전·축척 1만 허용하므로(LobbySceneLayout) 앞쪽 벡터는 이미 수평 단위 벡터입니다(로비 계획 TP-LS3).
        private static Pose Calculate(LobbyBoardData.Arrival arrival, LobbyFacilityView facility, float height, Quaternion rootRotation)
        {
            Quaternion rotation = rootRotation * BoardRotation.Yaw(arrival.Facing);
            Vector3 pivot = facility.transform.position;
            Vector3 position = new Vector3(pivot.x, height, pivot.z) - rotation * Vector3.forward * arrival.StopDistance;
            return Checked(position, rotation);
        }

        private static LobbyFacilityView Find(IReadOnlyList<LobbyFacilityView> facilities, LobbyFacilityKind kind)
        {
            for (int i = 0; i < facilities.Count; i++)
            {
                LobbyFacilityView facility = facilities[i];
                if (facility != null && facility.Kind == kind)
                    return facility;
            }
            throw new InvalidOperationException($"[Lobby] 씬에 배치한 방에 시설 '{kind}'이 없어 서는 자리를 계산할 수 없습니다.");
        }

        private static Pose Checked(Vector3 position, Quaternion rotation)
        {
            // DB는 입력 값만 검사합니다. 씬 피벗·월드 변환을 곱한 계산 결과는 넘칠 수 있어 여기서 봅니다(R2-d Codex 검수, N-19 중 이 검사는 남김).
            if (!ViewPrefabRules.IsFinite(position) || !ViewPrefabRules.IsFinite(rotation))
                throw new InvalidOperationException("[LobbyBoard] 계산한 월드 자세는 유한해야 합니다.");
            return new Pose(position, rotation);
        }
    }
}
