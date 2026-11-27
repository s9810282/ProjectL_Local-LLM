using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.MeshSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field
{
    /// <summary>
    /// 큰 화살표를 따로 그리고 지우는 보스 패턴 경고입니다(보스 패턴 큰 화살표 설계 BA4). 패턴마다 화살표 묶음이 따로라
    /// 같은 칸에 두 경고가 겹쳐도 둘 다 그립니다(색으로 구분, 설계 §4 TP-3).
    /// </summary>
    internal enum FieldPatternArrowChannel
    {
        /// <summary>2장 꼬리 보스 휩쓸기 범위입니다.</summary>
        TailSweep = 0,
        /// <summary>1장 보스 음파 예고입니다.</summary>
        SoundWave = 1,
        /// <summary>1장 보스 포효 예고입니다.</summary>
        Stage1Roar = 2,
    }

    /// <summary>큰 화살표 너비를 정하는 방식입니다(보스 패턴 큰 화살표 설계 §7.5).</summary>
    internal enum FieldPatternArrowSize
    {
        /// <summary>묶음 가로 폭 × 너비 비율, 최대 너비로 막습니다(꼬리 휩쓸기·음파 — 잘 보이되 덕지덕지하지 않게).</summary>
        Lane = 0,
        /// <summary>
        /// 범위 칸 안에만 놓습니다(포효). 밀림 방향 줄마다 칸이 이어진 구간을 겹쳐 모든 줄이 함께 덮는 통로를 구하고, 너비 = 통로 폭 × 범위 너비 비율입니다.
        /// 그 양옆에 칸 안에 드는 띠마다 화살표를 하나씩 더해 최대 셋입니다. 최대 너비로는 막지 않습니다
        /// (2026-11-27 사용자 "범위만큼" → "포효 효과 칸 안까지만" → "양옆으로 3개까지").
        /// </summary>
        Area = 1,
    }

    /// <summary>
    /// 보스 패턴 바닥 경고 위에 밀리는 방향을 큰 블록 화살표로 그립니다(보스 패턴 큰 화살표 설계 BA1~BA4). 칸을 밀림 방향 묶음으로 나누고
    /// (<see cref="FieldPushArrowGroups"/>), 묶음마다 화살표를 묶음 범위에 맞게 놓습니다(Lane 하나, Area 최대 셋). 모양 값은 필드 설정 표 한 곳, 색은 패턴 외형 표가 정합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 묶음 자리: 칸 가운데를 밀림 방향 축(가로·세로·대각)과 그 가로 축에 투영해, 처음 칸 뒤 가장자리 → 마지막 칸 앞 가장자리를 화살표 시작·끝으로
    /// (양 끝에서 <see cref="StageFieldViewData.PatternArrowEndInset"/>만큼 안쪽), 가로 축 가운데를 중심선으로 씁니다.
    /// 화살표 너비는 <see cref="FieldPatternArrowSize"/>가 정합니다: Lane = 묶음 가로 폭 × 너비 비율을 최대값으로 막음(플레이 중 잘 보이되 덕지덕지하지 않게, 설계 §4 TP-4),
    /// Area = 범위 칸 안의 통로 폭 × 범위 너비 비율(포효 — 화살표가 경고 칸 밖으로 나가지 않아 범위 끝 칸이 보임, 설계 §7.6), 양옆 띠에 최대 둘 더(§7.7).
    /// 높이는 묶음 칸 중 가장 높은 격자 높이(고지대) + 띄우는 높이입니다.
    /// </para>
    /// <para>
    /// 패턴 표시가 경고를 칠할 때마다 부릅니다(매 프레임 아님). 화살표 객체는 패턴마다 처음 필요할 때 만들어 다시 쓰고, 다시 그려도 메시를 새로 만들지 않습니다.
    /// 재질은 이동 경로 재질을 같이 씁니다(설계 §4 TP-1). 좌표는 필드 셀 루트 로컬입니다.
    /// </para>
    /// </remarks>
    internal sealed class FieldPatternArrows
    {
        private const string Name = "FieldPatternArrows";
        // 촉 길이가 화살표 길이에서 차지할 수 있는 최대 비율입니다. 짧은 묶음(한 칸)에서도 몸통이 남게 합니다.
        private const float MaxHeadShare = 0.6f;

        private readonly Transform _parent;
        private readonly Material _material;
        private readonly float _widthRatio;
        private readonly float _maxWidth;
        private readonly float _areaWidthRatio;
        private readonly float _shaftRatio;
        private readonly float _headRatio;
        private readonly float _outline;
        private readonly float _endInset;
        private readonly float _lift;
        private readonly IMeshSystemService _meshes;
        private readonly IColorSystemService _colors;
        private readonly FieldPushArrowGroups _groups = new();
        // 범위 안 화살표(Area)가 쓰는 칸 투영 값(x = 밀림 축, y = 가로 축)과, 그것을 줄로 나눈 결과(줄 = 밀림 축 값, 그 줄의 칸이 이어진 구간 목록)입니다.
        // 그릴 때마다 비우고 다시 씁니다.
        private readonly List<Vector2> _projected = new();
        private readonly List<Row> _rows = new();
        private readonly List<Vector2> _runs = new();
        // 이번에 그릴 화살표 자리입니다. 묶음마다 하나(Lane) 또는 최대 셋(Area)을 더합니다.
        private readonly List<Placement> _placements = new();
        private readonly List<FieldBlockArrow>[] _arrows;
        private GameObject _root;

        internal FieldPatternArrows(Transform parent, StageFieldViewData config, IMeshSystemService meshes, IColorSystemService colors)
        {
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            _material = config.MovementPathMaterial != null
                ? config.MovementPathMaterial
                : throw new ArgumentException("[FieldPatternArrows] 화살표 재질(이동 경로 재질)이 필요합니다.", nameof(config));
            _widthRatio = config.PatternArrowWidthRatio;
            _maxWidth = config.PatternArrowMaxWidth;
            _areaWidthRatio = config.PatternArrowAreaWidthRatio;
            _shaftRatio = config.PatternArrowShaftRatio;
            _headRatio = config.PatternArrowHeadRatio;
            _outline = config.PatternArrowOutline;
            _endInset = config.PatternArrowEndInset;
            _lift = config.PatternArrowLift;
            _meshes = meshes ?? throw new ArgumentNullException(nameof(meshes));
            _colors = colors ?? throw new ArgumentNullException(nameof(colors));
            var channels = (FieldPatternArrowChannel[])System.Enum.GetValues(typeof(FieldPatternArrowChannel));
            _arrows = new List<FieldBlockArrow>[channels.Length];
            for (int i = 0; i < _arrows.Length; i++)
                _arrows[i] = new List<FieldBlockArrow>();
        }

        /// <summary>화살표를 담을 부모를 만들고, 첫 화살표를 숨긴 채 만들어 재질 오류도 구성 때 확인합니다.</summary>
        internal void Build()
        {
            if (_root != null)
                throw new InvalidOperationException("[FieldPatternArrows] 이미 구성돼 있습니다.");
            _root = new GameObject(Name);
            _root.transform.SetParent(_parent, false);
            try
            {
                ArrowAt(FieldPatternArrowChannel.TailSweep, 0);
            }
            catch (Exception error)
            {
                try
                {
                    Release();
                }
                catch (Exception releaseError)
                {
                    throw new AggregateException("[FieldPatternArrows] 구성과 정리에 실패했습니다.", error, releaseError);
                }
                throw;
            }
        }

        /// <summary>
        /// 그 패턴의 화살표를 <paramref name="cells"/>로 다시 그립니다. 칸을 <paramref name="split"/> 방식으로 밀림 방향 묶음으로 나눠 묶음마다 놓고
        /// (Lane은 하나, Area는 가운데 하나 + 양옆에 칸 안에 드는 만큼 최대 둘), 남는 화살표는 숨깁니다. 칸이 없으면 모두 숨깁니다.
        /// 너비는 <paramref name="size"/> 방식으로 정합니다.
        /// </summary>
        internal void Show(FieldPatternArrowChannel channel, IReadOnlyList<FieldPushCell> cells, FieldPushArrowSplit split,
            FieldPatternArrowSize size, Color color, FieldGridMapper mapper)
        {
            if (mapper == null)
                throw new ArgumentNullException(nameof(mapper));
            if (_root == null)
                throw new InvalidOperationException("[FieldPatternArrows] 구성하기 전에 그릴 수 없습니다.");
            List<FieldBlockArrow> arrows = ArrowsOf(channel);

            _groups.Build(cells, split);
            float cellWidth = mapper.StepToLocal(CellCoord.Right).x;
            float cellLength = mapper.StepToLocal(CellCoord.Up).z;
            _placements.Clear();
            for (int g = 0; g < _groups.Count; g++)
                Place(_groups.StepAt(g), _groups.CellsAt(g), size, mapper, cellWidth, cellLength);
            for (int i = 0; i < _placements.Count; i++)
            {
                Placement placement = _placements[i];
                ArrowAt(channel, i).Show(placement.Start, placement.End, placement.HeadWidth, placement.ShaftWidth,
                    placement.HeadLength, _outline, color);
            }
            for (int i = _placements.Count; i < arrows.Count; i++)
                arrows[i].Clear();
        }

        /// <summary>그 패턴의 화살표를 모두 숨깁니다. 구성 전에도 안전합니다.</summary>
        internal void Clear(FieldPatternArrowChannel channel)
        {
            List<FieldBlockArrow> arrows = ArrowsOf(channel);
            for (int i = 0; i < arrows.Count; i++)
                arrows[i].Clear();
        }

        /// <summary>모든 화살표와 부모를 거둡니다. 일부 해제가 실패해도 나머지를 계속하고 실패를 모아 한 번 던집니다. 여러 번 불려도 안전합니다.</summary>
        internal void Release()
        {
            GameObject root = _root;
            _root = null;
            List<Exception> errors = null;
            for (int c = 0; c < _arrows.Length; c++)
            {
                List<FieldBlockArrow> arrows = _arrows[c];
                for (int i = 0; i < arrows.Count; i++)
                {
                    try
                    {
                        arrows[i].Dispose();
                    }
                    catch (Exception error)
                    {
                        (errors ??= new List<Exception>()).Add(error);
                    }
                }
                arrows.Clear();
            }
            if (root != null)
            {
                root.SetActive(false);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(root);
                else
                    UnityEngine.Object.DestroyImmediate(root);
            }
            if (errors != null)
                throw new AggregateException("[FieldPatternArrows] 해제 중 실패했습니다.", errors);
        }

        // 묶음 하나의 화살표 자리·크기를 _placements에 더합니다. Lane은 하나, Area는 가운데 하나 + 양옆 최대 둘입니다.
        // 묶음이 밀림 방향으로 너무 짧아 화살표가 안 들어가면 더하지 않습니다.
        private void Place(CellCoord step, IReadOnlyList<CellCoord> cells, FieldPatternArrowSize size, FieldGridMapper mapper,
            float cellWidth, float cellLength)
        {
            Vector3 forward = mapper.StepToLocal(step);
            forward.y = 0f;
            forward.Normalize();
            var across = new Vector3(forward.z, 0f, -forward.x);
            // 칸 하나가 두 축에 투영된 반폭입니다(대각 방향이면 칸 대각선 쪽으로 넓어짐).
            float halfAlong = (cellWidth * 0.5f * Mathf.Abs(forward.x)) + (cellLength * 0.5f * Mathf.Abs(forward.z));
            float halfAcross = (cellWidth * 0.5f * Mathf.Abs(across.x)) + (cellLength * 0.5f * Mathf.Abs(across.z));

            float minAlong = float.MaxValue;
            float maxAlong = float.MinValue;
            float minAcross = float.MaxValue;
            float maxAcross = float.MinValue;
            float height = float.MinValue;
            FieldSurfaceHeights surface = mapper.Surface;
            _projected.Clear();
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 center = mapper.CellCenterToLocal(cells[i]);
                float a = (center.x * forward.x) + (center.z * forward.z);
                float b = (center.x * across.x) + (center.z * across.z);
                minAlong = Mathf.Min(minAlong, a);
                maxAlong = Mathf.Max(maxAlong, a);
                minAcross = Mathf.Min(minAcross, b);
                maxAcross = Mathf.Max(maxAcross, b);
                height = Mathf.Max(height, surface.OverlayHeightAt(cells[i]));
                if (size == FieldPatternArrowSize.Area)
                    _projected.Add(new Vector2(a, b));
            }
            Vector3 lift = Vector3.up * (height + _lift);

            switch (size)
            {
                case FieldPatternArrowSize.Lane:
                {
                    float width = maxAcross - minAcross + (2f * halfAcross);
                    TryAdd(forward, across, lift, minAlong - halfAlong + _endInset, maxAlong + halfAlong - _endInset,
                        (minAcross + maxAcross) * 0.5f, Mathf.Min(width * _widthRatio, _maxWidth));
                    return;
                }
                case FieldPatternArrowSize.Area:
                    PlaceInside(forward, across, lift, step.X != 0 && step.Y != 0, halfAlong, halfAcross);
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(size), size, null);
            }
        }

        // 밀림 축 시작·끝, 가로 축 중심선, 촉 밑변 너비로 화살표 자리를 하나 더합니다. 길이나 촉이 0 이하면 더하지 않고 false입니다.
        private bool TryAdd(Vector3 forward, Vector3 across, Vector3 lift, float startAlong, float endAlong, float middle, float headWidth)
        {
            float length = endAlong - startAlong;
            float headLength = Mathf.Min(headWidth * _headRatio, length * MaxHeadShare);
            if (length <= 0f || headLength <= 0f)
                return false;
            _placements.Add(new Placement(
                (forward * startAlong) + (across * middle) + lift,
                (forward * endAlong) + (across * middle) + lift,
                headWidth, headWidth * _shaftRatio, headLength));
            return true;
        }

        /// <summary>
        /// 범위 안 화살표(Area)를 놓습니다(설계 §7.6·§7.7). 가운데 통로에 하나를 놓고, 그 양옆에 하나씩 더 놓습니다(최대 셋).
        /// 옆 화살표는 통로 가장자리에 바로 붙인 띠에 놓고, 띠 폭은 통로 폭부터 한 칸씩 줄여 가며 띠가 경고 칸 안에 드는 줄이 이어지고
        /// 화살표가 납작하지 않은(길이 ≥ 너비) 가장 넓은 것을 씁니다. 그런 띠가 없으면 그쪽 옆 화살표는 없습니다.
        /// 부채꼴이면 옆 화살표는 범위가 넓어지는 먼 줄에서만 나와 가운데보다 짧습니다.
        /// </summary>
        private void PlaceInside(Vector3 forward, Vector3 across, Vector3 lift, bool diagonal, float halfAlong, float halfAcross)
        {
            BuildRows(diagonal, halfAlong, halfAcross);
            float rowGap = (diagonal ? halfAlong : 2f * halfAlong) * 1.5f;
            // 가로·세로 밀림은 줄 끝 가장자리까지, 대각 밀림은 줄 가운데까지 씁니다(BuildRows 설명과 같은 이유).
            float reach = diagonal ? 0f : halfAlong;
            if (!TryFindCorridor(rowGap, halfAcross, out int first, out int last, out float low, out float high))
                return;
            float width = high - low;
            if (!TryAdd(forward, across, lift, _rows[first].Along - reach + _endInset, _rows[last].Along + reach - _endInset,
                    (low + high) * 0.5f, width * _areaWidthRatio))
                return;
            // 띠 폭을 줄이는 단위 = 가로 축 한 칸입니다(대각이면 구간을 칸 가운데로 재므로 반 칸 간격).
            float step = diagonal ? halfAcross : 2f * halfAcross;
            AddSideArrow(forward, across, lift, low, -1f, width, step, rowGap, reach);
            AddSideArrow(forward, across, lift, high, 1f, width, step, rowGap, reach);
        }

        // 통로 가장자리 edge에서 side(-1 = 아래쪽, 1 = 위쪽) 방향으로 붙인 띠에 옆 화살표를 하나 더합니다. 띠 폭은 maxWidth부터 step씩 줄이며 처음 맞는 것을 씁니다.
        private void AddSideArrow(Vector3 forward, Vector3 across, Vector3 lift, float edge, float side, float maxWidth, float step,
            float rowGap, float reach)
        {
            for (float width = maxWidth; width >= step - 0.001f; width -= step)
            {
                float laneLow = side < 0f ? edge - width : edge;
                float laneHigh = side < 0f ? edge : edge + width;
                if (!TryFindLaneRows(laneLow, laneHigh, rowGap, out int first, out int last))
                    continue;
                float headWidth = width * _areaWidthRatio;
                float startAlong = _rows[first].Along - reach + _endInset;
                float endAlong = _rows[last].Along + reach - _endInset;
                if (endAlong - startAlong < headWidth)
                    continue;
                if (TryAdd(forward, across, lift, startAlong, endAlong, (laneLow + laneHigh) * 0.5f, headWidth))
                    return;
            }
        }

        /// <summary>
        /// <see cref="_projected"/>의 칸을 밀림 축 값이 같은 줄로 나눕니다. 줄마다 칸이 가로로 이어진 구간을 <see cref="_runs"/>에 하나씩(x = 아래, y = 위) 넣습니다.
        /// </summary>
        /// <remarks>
        /// 가로·세로 밀림이면 칸은 사각형이라 구간 = 양 끝 칸의 바깥 가장자리입니다. 대각 밀림이면 칸이 마름모로 놓여 가장자리가 톱니라
        /// 구간 = 양 끝 칸의 가운데입니다(이웃 줄 마름모가 그 사이를 빈틈없이 채웁니다).
        /// </remarks>
        private void BuildRows(bool diagonal, float halfAlong, float halfAcross)
        {
            _rows.Clear();
            _runs.Clear();
            _projected.Sort(AlongOrder.Instance);
            float rowTolerance = halfAlong * 0.25f;
            float joinGap = 2f * halfAcross * 1.01f;
            float edge = diagonal ? 0f : halfAcross;
            int i = 0;
            while (i < _projected.Count)
            {
                float rowAlong = _projected[i].x;
                int end = i + 1;
                while (end < _projected.Count && _projected[end].x - rowAlong < rowTolerance)
                    end++;
                _projected.Sort(i, end - i, AcrossOrder.Instance);
                int runFirst = _runs.Count;
                int runStart = i;
                for (int k = i + 1; k <= end; k++)
                {
                    if (k < end && _projected[k].y - _projected[k - 1].y <= joinGap)
                        continue;
                    _runs.Add(new Vector2(_projected[runStart].y - edge, _projected[k - 1].y + edge));
                    runStart = k;
                }
                _rows.Add(new Row(rowAlong, runFirst, _runs.Count - runFirst));
                i = end;
            }
        }

        // 띠 [laneLow, laneHigh]가 칸이 이어진 구간 하나에 온전히 드는 줄이 끊김 없이 이어진 가장 긴 구간입니다(길이가 같으면 뒤쪽 = 촉 쪽).
        private bool TryFindLaneRows(float laneLow, float laneHigh, float rowGap, out int first, out int last)
        {
            const float tolerance = 0.001f;
            first = -1;
            last = -1;
            int runFirst = -1;
            for (int r = 0; r < _rows.Count; r++)
            {
                Row row = _rows[r];
                bool covered = false;
                for (int k = row.RunStart; k < row.RunStart + row.RunCount; k++)
                {
                    if (_runs[k].x <= laneLow + tolerance && _runs[k].y >= laneHigh - tolerance)
                    {
                        covered = true;
                        break;
                    }
                }
                if (!covered)
                {
                    runFirst = -1;
                    continue;
                }
                if (runFirst < 0 || row.Along - _rows[r - 1].Along > rowGap)
                    runFirst = r;
                if (first < 0 || r - runFirst >= last - first)
                {
                    first = runFirst;
                    last = r;
                }
            }
            return first >= 0;
        }

        /// <summary>
        /// 가운데 화살표가 지날 통로입니다(설계 §7.6). 시작(보스 쪽) 줄부터 줄마다 칸이 이어진 구간 중 지금 통로와 가장 많이 겹치는 것과 겹칩니다
        /// (시작 줄은 가장 넓은 구간). 통로가 <paramref name="minWidth"/>보다 좁아지거나 줄이 끊기면 그 앞 줄에서 멈춥니다.
        /// 첫 줄이 <paramref name="minWidth"/>보다 좁으면(대각 부채꼴 꼭지) 다음 줄부터 셉니다.
        /// </summary>
        private bool TryFindCorridor(float rowGap, float minWidth, out int first, out int last, out float low, out float high)
        {
            first = -1;
            last = -1;
            low = 0f;
            high = 0f;
            for (int r = 0; r < _rows.Count; r++)
            {
                Row row = _rows[r];
                if (first >= 0 && row.Along - _rows[last].Along > rowGap)
                    break;
                float bestLow = 0f;
                float bestHigh = 0f;
                float bestScore = float.MinValue;
                for (int k = row.RunStart; k < row.RunStart + row.RunCount; k++)
                {
                    Vector2 run = _runs[k];
                    float score = first >= 0 ? Mathf.Min(high, run.y) - Mathf.Max(low, run.x) : run.y - run.x;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestLow = run.x;
                        bestHigh = run.y;
                    }
                }
                if (first < 0)
                {
                    if (bestHigh - bestLow >= minWidth)
                    {
                        low = bestLow;
                        high = bestHigh;
                        first = r;
                        last = r;
                    }
                    continue;
                }
                float nextLow = Mathf.Max(low, bestLow);
                float nextHigh = Mathf.Min(high, bestHigh);
                if (nextHigh - nextLow < minWidth)
                    break;
                low = nextLow;
                high = nextHigh;
                last = r;
            }
            return first >= 0;
        }

        private List<FieldBlockArrow> ArrowsOf(FieldPatternArrowChannel channel)
        {
            int index = (int)channel;
            if (index < 0 || index >= _arrows.Length)
                throw new ArgumentOutOfRangeException(nameof(channel), channel, null);
            return _arrows[index];
        }

        // 그 패턴의 index번째 화살표입니다. 없으면 만듭니다(번호는 0부터 차례로 늘어남).
        private FieldBlockArrow ArrowAt(FieldPatternArrowChannel channel, int index)
        {
            List<FieldBlockArrow> arrows = ArrowsOf(channel);
            while (arrows.Count <= index)
                arrows.Add(new FieldBlockArrow(_root.transform, $"{Name}_{channel}_{arrows.Count}", _material, _meshes, _colors));
            return arrows[index];
        }

        // 밀림 축 값이 같은 칸 줄 하나입니다. 그 줄의 칸이 가로로 이어진 구간은 _runs[RunStart .. RunStart + RunCount)입니다.
        private readonly struct Row
        {
            internal Row(float along, int runStart, int runCount)
            {
                Along = along;
                RunStart = runStart;
                RunCount = runCount;
            }

            internal float Along { get; }
            internal int RunStart { get; }
            internal int RunCount { get; }
        }

        // 칸 투영 값을 밀림 축 → 가로 축 순으로 정렬하는 비교기입니다. 정렬마다 대리자를 새로 만들지 않게 하나씩 둡니다.
        private sealed class AlongOrder : IComparer<Vector2>
        {
            internal static readonly AlongOrder Instance = new();
            public int Compare(Vector2 left, Vector2 right) => left.x.CompareTo(right.x);
        }

        private sealed class AcrossOrder : IComparer<Vector2>
        {
            internal static readonly AcrossOrder Instance = new();
            public int Compare(Vector2 left, Vector2 right) => left.y.CompareTo(right.y);
        }

        private readonly struct Placement
        {
            internal Placement(Vector3 start, Vector3 end, float headWidth, float shaftWidth, float headLength)
            {
                Start = start;
                End = end;
                HeadWidth = headWidth;
                ShaftWidth = shaftWidth;
                HeadLength = headLength;
            }

            internal Vector3 Start { get; }
            internal Vector3 End { get; }
            internal float HeadWidth { get; }
            internal float ShaftWidth { get; }
            internal float HeadLength { get; }
        }
    }
}
