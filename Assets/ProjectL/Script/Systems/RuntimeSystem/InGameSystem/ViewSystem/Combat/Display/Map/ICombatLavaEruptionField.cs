using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 사건 재생이 용암 분출 표시에 닿는 입구입니다(용암 분출 View 계획 Tb.4). 어느 칸인지는 늘 Core 분출 상태(<see cref="LavaEruptionGimmickState"/>)가 정하고,
    /// 표시 수명과 결과 끝 다시 맞추기는 표시 쪽이 맡습니다.
    /// </summary>
    internal interface ICombatLavaEruptionField
    {
        /// <summary>용암 분출 표현 설정입니다.</summary>
        LavaEruptionVisualData Settings { get; }

        /// <summary>지금 보이는 경고 십자 가운데들입니다. 분출 순간 어느 십자가 터지는지를 처리기가 여기서 읽습니다.</summary>
        IReadOnlyList<CellCoord> ShownCenters { get; }

        /// <summary>경고를 그 상태로 바꿉니다(칸 강조 + 십자마다 가운데 표지). 경고가 없는 상태면 경고를 모두 끈 것과 같습니다.</summary>
        void ShowWarnings(LavaEruptionGimmickState state, FieldGridMapper mapper);

        /// <summary>경고를 모두 끕니다(분출 순간, 설계 Q-LE4 A).</summary>
        void ClearWarnings();

        /// <summary>분출 칸 하나의 자리입니다(칸 표면). 경고·분출 큐가 이 자리에 납니다.</summary>
        Pose CellPose(CellCoord cell, FieldGridMapper mapper);
    }
}
