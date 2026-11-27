using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 사건 재생이 메테오 표시에 닿는 입구입니다(메테오 View 계획 Tb.3). 어느 칸인지는 늘 Core 운석 자리(<see cref="MeteorFootprint"/>)가 정하고,
    /// 표시 수명과 결과 끝 다시 맞추기는 표시 쪽이 맡습니다.
    /// </summary>
    internal interface ICombatMeteorField
    {
        /// <summary>메테오 표현 설정입니다.</summary>
        MeteorVisualData Settings { get; }

        /// <summary>경고 운석들을 이 목록으로 바꿉니다(칸 강조 + 운석마다 표지 하나). 빈 목록이면 경고를 모두 끈 것과 같습니다.</summary>
        void ShowWarnings(IReadOnlyList<MeteorFootprint> footprints, FieldGridMapper mapper);

        /// <summary>그 운석 하나의 경고만 끕니다(그 운석이 떨어졌거나 취소됨). 경고에 없으면 아무 일도 없습니다.</summary>
        void ClearWarning(MeteorFootprint footprint, FieldGridMapper mapper);

        /// <summary>불길을 이 목록으로 맞춥니다. 이미 켜진 칸은 그대로 두고, 빠진 칸만 거두고 새 칸만 냅니다(계획 TP-9).</summary>
        void ShowFlames(IReadOnlyList<MeteorFlameArea> flames, FieldGridMapper mapper);

        /// <summary>그 운석이 떨어진 자리에 불길을 더합니다. 이미 켜진 칸은 그대로입니다.</summary>
        void AddFlame(MeteorFootprint footprint, FieldGridMapper mapper);

        /// <summary>운석이 떨어지는 자리입니다. 위치 = 운석 칸들의 가운데(높이는 가장 높은 칸 표면), 회전 = 칸 자리 회전입니다(계획 TP-4). 낙하 이펙트·충돌 큐가 이 자리에 납니다.</summary>
        Pose LandingPose(MeteorFootprint footprint, FieldGridMapper mapper);
    }
}
