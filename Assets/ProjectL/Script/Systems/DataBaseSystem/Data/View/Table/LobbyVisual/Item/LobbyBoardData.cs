using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item
{
    /// <summary>
    /// 로비 시작 방향과 시설별 서는 자리(바라보는 방향·멈출 거리)의 읽기 전용 값입니다.
    /// 위치는 씬에 만든 방·시설의 피벗에서 View(<c>LobbyBoard</c>)가 계산합니다(로비 설계 §18 LS1·LS2).
    /// </summary>
    internal sealed class LobbyBoardData : IData
    {
        internal readonly struct Arrival
        {
            /// <summary>도착 뒤 바라보는 방향입니다(<c>WorldRoot</c> 기준, R0 = +Z).</summary>
            internal Rotation4 Facing { get; }

            /// <summary>시설 피벗에서 바라보는 방향의 반대로 떨어져 서는 거리입니다(유한, 0 이상, <c>WorldRoot</c> 단위).</summary>
            internal float StopDistance { get; }

            internal Arrival(Rotation4 facing, float stopDistance)
            {
                Facing = facing;
                StopDistance = stopDistance;
            }
        }

        private readonly Dictionary<LobbyFacilityKind, Arrival> _arrivals;

        /// <summary>로비에 들어올 때 바라보는 방향입니다. 위치는 방 프리팹의 피벗입니다.</summary>
        internal Rotation4 StartFacing { get; }

        /// <summary>
        /// 시설 종류 → 서는 자리 값 목록 하나입니다. 같은 종류가 두 번 들어오면 만들 때 예외입니다.
        /// 모든 종류가 있는지는 <see cref="Validate"/>가 봅니다(로비 리팩토링 2차 설계 M-13).
        /// </summary>
        internal LobbyBoardData(Rotation4 startFacing, IEnumerable<KeyValuePair<LobbyFacilityKind, Arrival>> arrivals)
        {
            if (arrivals == null) throw new ArgumentNullException(nameof(arrivals));
            StartFacing = startFacing;
            _arrivals = new Dictionary<LobbyFacilityKind, Arrival>();
            foreach (KeyValuePair<LobbyFacilityKind, Arrival> pair in arrivals)
            {
                if (!_arrivals.TryAdd(pair.Key, pair.Value))
                    throw Invalid("facilityArrivals", $"시설 '{pair.Key}'의 줄이 두 번 있습니다.");
            }
        }

        /// <summary>시설의 서는 자리 값입니다. <see cref="Validate"/>를 지난 값이면 모든 종류가 있습니다.</summary>
        internal Arrival ArrivalOf(LobbyFacilityKind kind)
        {
            if (!_arrivals.TryGetValue(kind, out Arrival arrival))
                throw new KeyNotFoundException($"[LobbyBoardData] 시설 '{kind}'의 서는 자리 줄이 없습니다.");
            return arrival;
        }

        internal void Validate()
        {
            if (!System.Enum.IsDefined(typeof(Rotation4), StartFacing))
                throw Invalid("startFacing", "방향은 정의된 Rotation4 값이어야 합니다.");
            foreach (LobbyFacilityKind kind in _arrivals.Keys)
            {
                if (!LobbyFacilityKinds.IsDefined(kind))
                    throw Invalid("facilityArrivals", $"정의되지 않은 시설 종류({(int)kind})입니다.");
            }
            foreach (LobbyFacilityKind kind in LobbyFacilityKinds.All)
            {
                if (!_arrivals.TryGetValue(kind, out Arrival arrival))
                    throw Invalid("facilityArrivals", $"시설 '{kind}'의 서는 자리 줄이 필요합니다.");
                string field = $"facilityArrivals({kind})";
                if (!System.Enum.IsDefined(typeof(Rotation4), arrival.Facing))
                    throw Invalid(field, "방향은 정의된 Rotation4 값이어야 합니다.");
                if (!float.IsFinite(arrival.StopDistance) || arrival.StopDistance < 0f)
                    throw Invalid(field, "멈출 거리는 유한한 0 이상의 값이어야 합니다.");
            }
        }

        private static InvalidOperationException Invalid(string field, string reason) =>
            new($"[LobbyBoardData] {field}: {reason}");
    }
}
