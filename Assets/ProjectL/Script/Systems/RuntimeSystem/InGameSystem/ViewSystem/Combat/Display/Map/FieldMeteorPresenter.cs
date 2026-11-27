using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 메테오 표시입니다(메테오 View 설계 MT2, 계획 Tb.4). 경고는 강조 층 <see cref="FieldHighlightLayer.MeteorWarning"/>과 운석마다 표지 하나,
    /// 불길은 강조 층 <see cref="FieldHighlightLayer.MeteorFlame"/>과 칸마다 지속 이펙트입니다(설계 Q-MT3 C). 어느 칸인지는 Core 상태가 원본이고,
    /// 사건 재생이 사건 시점에 맞춘 표시를 결과 끝 <see cref="Render"/>가 Buffer 값으로 다시 맞춥니다(낙석 RF2와 같은 규칙).
    /// </summary>
    /// <remarks>
    /// 표지 프리팹·불길 이펙트는 비워도 됩니다(설계 Q-MT7 A). 비우면 그 칸은 강조 층만 보입니다. 떨어지는 운석은 낙하 이펙트가 그리며 처리기가 냅니다(설계 MT3 2판).
    /// </remarks>
    internal sealed class FieldMeteorPresenter : ICombatMeteorField
    {
        private readonly FieldView _field;
        private readonly CombatEffectWindow _effects;
        private readonly FieldCellMarkers _marks;
        private readonly List<MeteorFootprint> _warnings = new();
        private readonly List<CellCoord> _warningCells = new();
        private readonly List<Vector3> _markPoints = new();
        private readonly Dictionary<CellCoord, CombatEffectHandle> _flameEffects = new();
        private readonly HashSet<CellCoord> _flameCells = new();
        private readonly HashSet<CellCoord> _wanted = new();
        private readonly List<CellCoord> _gone = new();
        private readonly List<CellCoord> _flameList = new();
        private bool _isReleased;

        /// <summary>메테오 표현 설정입니다.</summary>
        public MeteorVisualData Settings { get; }

        internal FieldMeteorPresenter(FieldView field, MeteorVisualData settings, CombatEffectWindow effects)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            // 표지는 선택입니다. 없으면 경고 칸 강조만 보입니다(설계 Q-MT7 A).
            if (settings.WarningMarkPrefab != null)
                _marks = new FieldCellMarkers(field.CellsRoot, settings.WarningMarkPrefab, settings.WarningMarkSize,
                    settings.WarningMarkLift, FieldSortingOrders.MeteorWarningMark);
        }

        /// <summary>진입·결과 끝에 Core 상태로 경고·불길을 다시 맞춥니다. 운석 상태가 없으면 모두 끕니다. 옛 충돌 이펙트는 다시 내지 않습니다.</summary>
        internal void Render(StageGimmickStateSet gimmicks, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (gimmicks == null) throw new ArgumentNullException(nameof(gimmicks));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            IReadOnlyList<StageGimmickState> entries = gimmicks.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] is MeteorGimmickState meteor)
                {
                    ShowWarnings(meteor.Warnings, mapper);
                    ShowFlames(meteor.Flames, mapper);
                    return;
                }
            }
            Clear();
        }

        public void ShowWarnings(IReadOnlyList<MeteorFootprint> footprints, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (footprints == null) throw new ArgumentNullException(nameof(footprints));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            _warnings.Clear();
            for (int i = 0; i < footprints.Count; i++)
                _warnings.Add(footprints[i] ?? throw new ArgumentException("운석 경고 목록에 빈 자리가 있습니다.", nameof(footprints)));
            DrawWarnings(mapper);
        }

        public void ClearWarning(MeteorFootprint footprint, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            // 사건이 들고 온 자리는 상태 객체와 다른 인스턴스일 수 있어 값으로 찾습니다.
            int index = _warnings.FindIndex(footprint.SameValues);
            if (index < 0)
                return;
            _warnings.RemoveAt(index);
            DrawWarnings(mapper);
        }

        public void ShowFlames(IReadOnlyList<MeteorFlameArea> flames, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (flames == null) throw new ArgumentNullException(nameof(flames));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            _wanted.Clear();
            for (int i = 0; i < flames.Count; i++)
            {
                IReadOnlyList<CellCoord> cells = (flames[i] ?? throw new ArgumentException("불길 목록에 빈 자리가 있습니다.", nameof(flames))).Footprint.Cells;
                for (int c = 0; c < cells.Count; c++)
                    _wanted.Add(cells[c]);
            }

            _gone.Clear();
            foreach (CellCoord cell in _flameCells)
                if (!_wanted.Contains(cell))
                    _gone.Add(cell);
            for (int i = 0; i < _gone.Count; i++)
            {
                _flameCells.Remove(_gone[i]);
                if (_flameEffects.Remove(_gone[i], out CombatEffectHandle effect))
                    effect.Recall();
            }

            foreach (CellCoord cell in _wanted)
                AddFlameCell(cell, mapper);
            DrawFlameLayer();
        }

        public void AddFlame(MeteorFootprint footprint, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            for (int i = 0; i < footprint.Cells.Count; i++)
                AddFlameCell(footprint.Cells[i], mapper);
            DrawFlameLayer();
        }

        public Pose LandingPose(MeteorFootprint footprint, FieldGridMapper mapper)
        {
            if (footprint == null) throw new ArgumentNullException(nameof(footprint));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            IReadOnlyList<CellCoord> cells = footprint.Cells;
            if (cells.Count == 0)
                throw new InvalidOperationException("[FieldMeteorPresenter] 칸이 없는 운석 자리입니다.");

            Vector3 up = mapper.WorldUp;
            Pose first = CombatCuePoints.CellPose(mapper, cells[0]);
            Vector3 sum = Vector3.zero;
            float top = float.NegativeInfinity;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 position = CombatCuePoints.CellPose(mapper, cells[i]).position;
                sum += position;
                top = Mathf.Max(top, Vector3.Dot(position, up));
            }
            // 가로는 칸 가운데들의 평균, 높이는 가장 높은 칸 표면입니다(고지대 위에 걸쳐도 운석이 땅에 묻히지 않게).
            Vector3 center = sum / cells.Count;
            center += up * (top - Vector3.Dot(center, up));
            return new Pose(center, first.rotation);
        }

        /// <summary>경고·불길을 모두 끕니다. 전투가 바뀌면 이 경로로 지난 전투의 표시가 남지 않습니다.</summary>
        internal void Clear()
        {
            _warnings.Clear();
            _warningCells.Clear();
            _field.ClearLayer(FieldHighlightLayer.MeteorWarning);
            _marks?.Clear();
            _markPoints.Clear();
            foreach (CombatEffectHandle effect in _flameEffects.Values)
                effect.Recall();
            _flameEffects.Clear();
            _flameCells.Clear();
            _field.ClearLayer(FieldHighlightLayer.MeteorFlame);
        }

        internal void Release()
        {
            if (_isReleased) return;
            _isReleased = true;
            Clear();
            _marks?.Release();
        }

        private void DrawWarnings(FieldGridMapper mapper)
        {
            _warningCells.Clear();
            _markPoints.Clear();
            for (int i = 0; i < _warnings.Count; i++)
            {
                IReadOnlyList<CellCoord> cells = _warnings[i].Cells;
                _warningCells.AddRange(cells);
                // 표지는 운석마다 하나, 운석 칸들의 가운데입니다(설계 Q-MT4 A). 한 변이 짝수여도 칸 경계가 아닌 정확한 가운데입니다.
                if (cells.Count > 0)
                    _markPoints.Add(MarkPoint(cells, mapper));
            }
            // 표지가 인자를 먼저 검사해, 잘못된 호출이면 강조 층을 바꾸지 않습니다(낙석과 같은 순서).
            _marks?.ShowAt(_markPoints, mapper);
            if (_warningCells.Count == 0)
                _field.ClearLayer(FieldHighlightLayer.MeteorWarning);
            else
                _field.SetLayerCells(FieldHighlightLayer.MeteorWarning, _warningCells);
        }

        // 운석 칸들의 칸 표시 높이 자리 평균입니다. 높이는 가장 높은 칸 표시 높이라 고지대에 걸쳐도 표지가 묻히지 않습니다.
        private static Vector3 MarkPoint(IReadOnlyList<CellCoord> cells, FieldGridMapper mapper)
        {
            Vector3 up = mapper.WorldUp;
            Vector3 sum = Vector3.zero;
            float top = float.NegativeInfinity;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 point = mapper.CellWarningToWorld(cells[i]);
                sum += point;
                top = Mathf.Max(top, Vector3.Dot(point, up));
            }
            Vector3 center = sum / cells.Count;
            return center + (up * (top - Vector3.Dot(center, up)));
        }

        private void AddFlameCell(CellCoord cell, FieldGridMapper mapper)
        {
            _flameCells.Add(cell);
            // 재생 취소로 창구가 이펙트를 모두 멈췄으면 다시 냅니다(하붑과 같은 규칙).
            if (_flameEffects.TryGetValue(cell, out CombatEffectHandle live) && live.IsLive)
                return;
            if (!Settings.HasFlameEffect)
            {
                _flameEffects.Remove(cell);
                return;
            }
            _flameEffects[cell] = _effects.Play(Settings.FlameEffect, FlamePose(cell, mapper), CombatEffectPlacement.Stay.AsHeld());
        }

        private void DrawFlameLayer()
        {
            if (_flameCells.Count == 0)
            {
                _field.ClearLayer(FieldHighlightLayer.MeteorFlame);
                return;
            }
            _flameList.Clear();
            _flameList.AddRange(_flameCells);
            _field.SetLayerCells(FieldHighlightLayer.MeteorFlame, _flameList);
        }

        private Pose FlamePose(CellCoord cell, FieldGridMapper mapper) =>
            CombatCuePoints.Apply(CombatCuePoints.CellPose(mapper, cell), Settings.FlamePositionOffset,
                Quaternion.Euler(Settings.FlameRotationOffset));

        private void ThrowIfReleased()
        {
            if (_isReleased) throw new InvalidOperationException("[FieldMeteorPresenter] 해제된 표시입니다.");
        }
    }
}
