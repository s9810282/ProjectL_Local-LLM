using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 용암 분출 표시입니다(용암 분출 View 설계 LE3, 계획 Tb.3). 경고는 강조 층 <see cref="FieldHighlightLayer.LavaEruptionWarning"/>(십자 다섯 칸씩)과
    /// 십자마다 가운데 표지 하나입니다(설계 Q-LE3 A). 어느 칸인지는 Core 상태(<see cref="LavaEruptionGimmickState.WarningCells"/>·<see cref="LavaEruptionGimmickState.WarnedCenters"/>)가 원본이고,
    /// 사건 재생이 사건 시점에 맞춘 표시를 결과 끝 <see cref="Render"/>가 Buffer 값으로 다시 맞춥니다(메테오·낙석과 같은 규칙).
    /// </summary>
    /// <remarks>표지 프리팹은 비워도 됩니다. 비우면 경고 칸 강조만 보입니다.</remarks>
    internal sealed class FieldLavaEruptionPresenter : ICombatLavaEruptionField
    {
        private readonly FieldView _field;
        private readonly FieldCellMarkers _marks;
        private readonly List<CellCoord> _centers = new();
        private readonly List<CellCoord> _cells = new();
        private readonly List<Vector3> _markPoints = new();
        private bool _isReleased;

        /// <summary>용암 분출 표현 설정입니다.</summary>
        public LavaEruptionVisualData Settings { get; }

        public IReadOnlyList<CellCoord> ShownCenters => _centers;

        internal FieldLavaEruptionPresenter(FieldView field, LavaEruptionVisualData settings)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (settings.WarningMarkPrefab != null)
                _marks = new FieldCellMarkers(field.CellsRoot, settings.WarningMarkPrefab, settings.WarningMarkSize,
                    settings.WarningMarkLift, FieldSortingOrders.LavaEruptionWarningMark);
        }

        /// <summary>진입·결과 끝에 Core 상태로 경고를 다시 맞춥니다. 분출 상태가 없으면 모두 끕니다.</summary>
        internal void Render(StageGimmickStateSet gimmicks, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (gimmicks == null) throw new ArgumentNullException(nameof(gimmicks));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            IReadOnlyList<StageGimmickState> entries = gimmicks.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] is LavaEruptionGimmickState eruption)
                {
                    ShowWarnings(eruption, mapper);
                    return;
                }
            }
            ClearWarnings();
        }

        public void ShowWarnings(LavaEruptionGimmickState state, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            _markPoints.Clear();
            for (int i = 0; i < state.WarnedCenters.Count; i++)
                _markPoints.Add(mapper.CellWarningToWorld(state.WarnedCenters[i]));
            // 표지가 인자를 먼저 검사해, 잘못된 호출이면 강조 층을 바꾸지 않습니다(메테오와 같은 순서).
            _marks?.ShowAt(_markPoints, mapper);
            _centers.Clear();
            _centers.AddRange(state.WarnedCenters);
            _cells.Clear();
            _cells.AddRange(state.WarningCells);
            if (_cells.Count == 0)
                _field.ClearLayer(FieldHighlightLayer.LavaEruptionWarning);
            else
                _field.SetLayerCells(FieldHighlightLayer.LavaEruptionWarning, _cells);
        }

        public void ClearWarnings()
        {
            ThrowIfReleased();
            Clear();
        }

        public Pose CellPose(CellCoord cell, FieldGridMapper mapper)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            return CombatCuePoints.CellPose(mapper, cell);
        }

        /// <summary>경고를 모두 끕니다. 전투가 바뀌면 이 경로로 지난 전투의 표시가 남지 않습니다.</summary>
        internal void Clear()
        {
            _centers.Clear();
            _cells.Clear();
            _markPoints.Clear();
            _field.ClearLayer(FieldHighlightLayer.LavaEruptionWarning);
            _marks?.Clear();
        }

        internal void Release()
        {
            if (_isReleased) return;
            _isReleased = true;
            Clear();
            _marks?.Release();
        }

        private void ThrowIfReleased()
        {
            if (_isReleased) throw new InvalidOperationException("[FieldLavaEruptionPresenter] 해제된 표시입니다.");
        }
    }
}
