using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field
{
    /// <summary>경고 칸 하나와 그 칸 대상이 밀리는 한 칸 방향(각 성분 -1·0·1, Core 값)입니다(보스 패턴 큰 화살표 설계 BA2).</summary>
    internal readonly struct FieldPushCell
    {
        internal FieldPushCell(CellCoord cell, CellCoord step)
        {
            Cell = cell;
            Step = step;
        }

        internal CellCoord Cell { get; }

        internal CellCoord Step { get; }
    }

    /// <summary>경고 칸을 화살표 묶음으로 나누는 방식입니다.</summary>
    internal enum FieldPushArrowSplit
    {
        /// <summary>같은 밀림 방향끼리 이어진 칸(가로·세로·대각 이웃)이 한 묶음입니다(꼬리 휩쓸기·포효).</summary>
        Connected = 0,
        /// <summary>같은 밀림 방향이고 같은 열인 이어진 칸이 한 묶음입니다(음파 — 열마다 화살표 하나).</summary>
        Column = 1,
    }

    /// <summary>
    /// 경고 칸을 밀림 방향 묶음으로 나눕니다(보스 패턴 큰 화살표 설계 BA2). 세 패턴(꼬리 휩쓸기·음파·포효)이 같은 규칙을 씁니다.
    /// 밀림 방향이 같으면 화살표 하나, 다르면 구역을 나눕니다(2026-11-27 사용자). 방향이 없는 칸(0, 0)은 화살표가 없어 뺍니다.
    /// 같은 칸이 두 번 오면 처음 것만 씁니다. 묶음 차례는 입력에서 처음 나온 칸의 차례입니다.
    /// </summary>
    /// <remarks>
    /// 순수 계산이고 매 프레임 하지 않습니다(경고 칸이 바뀔 때만). 목록·표는 처음 쓸 때 만들어 다시 씁니다.
    /// </remarks>
    internal sealed class FieldPushArrowGroups
    {
        private static readonly CellCoord[] Neighbors =
        {
            new(-1, -1), new(0, -1), new(1, -1),
            new(-1, 0), new(1, 0),
            new(-1, 1), new(0, 1), new(1, 1),
        };

        private readonly Dictionary<CellCoord, CellCoord> _steps = new();
        private readonly HashSet<CellCoord> _visited = new();
        private readonly Queue<CellCoord> _queue = new();
        private readonly List<CellCoord> _groupSteps = new();
        private readonly List<List<CellCoord>> _groupCells = new();

        /// <summary>마지막으로 나눈 묶음 수입니다.</summary>
        internal int Count { get; private set; }

        /// <summary>묶음의 밀림 방향입니다.</summary>
        internal CellCoord StepAt(int group) => _groupSteps[group];

        /// <summary>묶음의 칸입니다. 다음 <see cref="Build"/>까지만 유효합니다.</summary>
        internal IReadOnlyList<CellCoord> CellsAt(int group) => _groupCells[group];

        /// <summary>칸을 묶음으로 나눕니다. 지난 결과는 버립니다.</summary>
        internal void Build(IReadOnlyList<FieldPushCell> cells, FieldPushArrowSplit split)
        {
            _steps.Clear();
            _visited.Clear();
            _groupSteps.Clear();
            Count = 0;
            if (cells == null)
                return;

            for (int i = 0; i < cells.Count; i++)
            {
                FieldPushCell cell = cells[i];
                if (cell.Step.X == 0 && cell.Step.Y == 0)
                    continue;
                _steps.TryAdd(cell.Cell, cell.Step);
            }

            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord seed = cells[i].Cell;
                if (!_steps.TryGetValue(seed, out CellCoord step) || !_visited.Add(seed))
                    continue;

                List<CellCoord> group = NextGroupList();
                _groupSteps.Add(step);
                group.Add(seed);
                _queue.Enqueue(seed);
                while (_queue.Count > 0)
                {
                    CellCoord current = _queue.Dequeue();
                    for (int n = 0; n < Neighbors.Length; n++)
                    {
                        var next = new CellCoord(current.X + Neighbors[n].X, current.Y + Neighbors[n].Y);
                        if (split == FieldPushArrowSplit.Column && next.X != seed.X)
                            continue;
                        if (!_steps.TryGetValue(next, out CellCoord nextStep) || nextStep != step || !_visited.Add(next))
                            continue;
                        group.Add(next);
                        _queue.Enqueue(next);
                    }
                }
            }
        }

        // 다음 묶음의 칸 목록입니다. 지난번에 쓴 목록을 비워 다시 씁니다.
        private List<CellCoord> NextGroupList()
        {
            if (Count == _groupCells.Count)
                _groupCells.Add(new List<CellCoord>());
            List<CellCoord> list = _groupCells[Count++];
            list.Clear();
            return list;
        }
    }
}
