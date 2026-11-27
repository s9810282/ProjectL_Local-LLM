using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;

namespace ProjectL.Tool.Editor
{
    public sealed partial class CombatLayoutWindow
    {
        // 후보는 창에서만 살며 적용 전에는 SO 작업본, 초안, 선택 영역과 클립보드에 넣지 않습니다.
        private sealed class SoStartPlacement
        {
            public readonly bool WhiteFlame;
            public readonly CombatStageSoDocument Source;
            public readonly List<Vector2Int> Cells = new List<Vector2Int>();
            public bool Random;
            public int Count;
            public string Problem;

            public SoStartPlacement(bool whiteFlame, CombatStageSoDocument document)
            {
                WhiteFlame = whiteFlame;
                Source = document;
                Count = whiteFlame ? Mathf.Clamp(document.whiteFlame.flameCount, 1, WhiteFlameGimmickSpec.MaximumFlames) : 1;
                if (whiteFlame)
                {
                    Cells.AddRange(document.whiteFlame.startingCells);
                    Random = Cells.Count == 0;
                }
                else if (document.lavaChain.enabled) Cells.Add(document.lavaChain.initialHeadCell);
            }
        }

        [NonSerialized] private SoStartPlacement _soStartPlacement;
        private static readonly string[] SoFlameStartModes = { "직접 지정", "무작위" };
        private static readonly Vector2[] SoStartCorners =
        {
            new Vector2(-.5f, -.5f), new Vector2(.5f, -.5f),
            new Vector2(.5f, .5f), new Vector2(-.5f, .5f)
        };

        private void BeginSoStartPlacement(bool whiteFlame)
        {
            PrepareSoDraftProtection();
            if (!soDocument.IsOpen || !SoDraftEditable || soCatalog == null) return;
            if (_soStartPlacement == null || _soStartPlacement.WhiteFlame != whiteFlame)
            {
                if (GetSoWorkspace() == SoWorkspace.Layout) CancelSoWorkspaceInput();
                else SetSoWorkspace(SoWorkspace.Layout);
                _soInspectorSection = SoInspectorSection.GimmickLibrary;
                soDetailsScroll = Vector2.zero;
                _soStartPlacement = new SoStartPlacement(whiteFlame, soDocument);
            }
            _soMapPanel = SoMapPanel.Closed;
            _soMapControlsScroll = Vector2.zero;
            Repaint();
            GUIUtility.ExitGUI();
        }

        private void CancelSoStartPlacement() => _soStartPlacement = null;

        private void PickSoStartCell(Vector2Int cell)
        {
            var pending = _soStartPlacement;
            if (pending.Random)
            {
                pending.Problem = "시작 칸을 고르려면 ‘직접 지정’을 선택하세요.";
                return;
            }
            if (pending.WhiteFlame && pending.Cells.Contains(cell))
                pending.Problem = $"백염 후보에 이미 있는 칸입니다: {cell}";
            else if (pending.WhiteFlame && pending.Cells.Count >= pending.Count)
                pending.Problem = "필요한 칸을 모두 골랐습니다. 바꾸려면 끝 칸을 빼거나 후보를 비우세요.";
            else
            {
                if (!pending.WhiteFlame) pending.Cells.Clear();
                pending.Cells.Add(cell);
                pending.Problem = null;
            }
        }

        private void DrawSoStartPlacementBar(CombatStageSoGrid grid)
        {
            var pending = _soStartPlacement;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var entry = pending.WhiteFlame ? SoWhiteFlameEntry : SoLavaChainEntry;
                Rect heading = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
                CombatStageSoTheme.DrawIcon(new Rect(heading.x, heading.y, heading.height, heading.height), entry.Icon, CombatStageSoTheme.Candidate);
                heading.xMin += heading.height + 4f;
                GUI.Label(heading, pending.WhiteFlame ? "백염 시작 위치 · 배치 후보" : "용암 사슬 머리 · 배치 후보", EditorStyles.boldLabel);
                if (pending.WhiteFlame)
                {
                    int count = EditorGUILayout.IntSlider("백염 수", pending.Count, 1, WhiteFlameGimmickSpec.MaximumFlames);
                    bool random = GUILayout.Toolbar(pending.Random ? 1 : 0, SoFlameStartModes, CombatStageSoTheme.CompactButton) == 1;
                    if (count != pending.Count || random != pending.Random)
                    {
                        pending.Problem = null;
                        pending.Count = count;
                        pending.Random = random;
                        Repaint();
                        GUIUtility.ExitGUI();
                    }
                }

                string cells = string.Join(" → ", pending.Cells.Select((cell, i) => $"{i + 1}. {cell}"));
                string guide = pending.Random ? $"무작위 후보 · {pending.Count}개. 지도에서 칸을 고르려면 ‘직접 지정’을 누르세요."
                    : pending.Cells.Count > 0 ? $"후보 {pending.Cells.Count}/{pending.Count} · {cells}"
                    : pending.WhiteFlame ? $"지도에서 서로 다른 {pending.Count}칸을 순서대로 고르세요." : "지도에서 사슬 머리 한 칸을 고르세요.";
                EditorGUILayout.LabelField(guide, EditorStyles.wordWrappedLabel);
                if (pending.WhiteFlame && !pending.Random && pending.Cells.Count > 0)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("끝 칸 빼기", CombatStageSoTheme.CompactButton)) { pending.Cells.RemoveAt(pending.Cells.Count - 1); pending.Problem = null; GUIUtility.ExitGUI(); }
                        if (GUILayout.Button("후보 비우기", CombatStageSoTheme.CompactButton)) { pending.Cells.Clear(); pending.Problem = null; GUIUtility.ExitGUI(); }
                    }
                }
                if (!string.IsNullOrEmpty(pending.Problem)) EditorGUILayout.HelpBox(pending.Problem, MessageType.Warning);
                EditorGUILayout.LabelField("시작 칸의 점선은 배치 후보, 실선은 확정 위치입니다. ‘배치 적용’ 뒤에 검사·저장하세요.", EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(grid == null || (!pending.Random && pending.Cells.Count != pending.Count)))
                    {
                        if (GUILayout.Button("배치 적용", CombatStageSoTheme.PrimaryButton)) { ApplySoStartPlacement(grid); GUIUtility.ExitGUI(); }
                    }
                    if (GUILayout.Button("취소 (Esc)", CombatStageSoTheme.Button)) { CancelSoStartPlacement(); GUIUtility.ExitGUI(); }
                }
            }
        }

        private void ApplySoStartPlacement(CombatStageSoGrid grid)
        {
            var pending = _soStartPlacement;
            PrepareSoDraftProtection();
            if (!SoDraftEditable || grid == null || pending == null || pending != _soStartPlacement || pending.Source != soDocument) return;
            List<Vector2Int> cells = pending.Random ? new List<Vector2Int>() : new List<Vector2Int>(pending.Cells);
            if (!pending.Random && cells.Count != pending.Count) return;
            var issue = pending.WhiteFlame
                ? CombatStageSoValidation.CheckWhiteFlameStarts(soDocument, grid, pending.Count, cells)
                : CombatStageSoValidation.CheckLavaChainStart(soDocument, grid, cells[0]);
            if (issue != null)
            {
                pending.Problem = issue.Message;
                return;
            }

            CancelSoStartPlacement();
            if (pending.WhiteFlame)
            {
                var flame = soDocument.whiteFlame;
                if (flame.enabled && flame.flameCount == pending.Count && cells.SequenceEqual(flame.startingCells)) return;
                SoChange("백염 시작 위치 적용", () =>
                {
                    flame.enabled = true;
                    flame.flameCount = pending.Count;
                    flame.startingCells = cells;
                });
            }
            else
            {
                var chain = soDocument.lavaChain;
                if (chain.enabled && chain.initialHeadCell == cells[0]) return;
                SoChange("용암 사슬 시작 칸 적용", () =>
                {
                    chain.enabled = true;
                    chain.initialHeadCell = cells[0];
                });
            }
        }

        // 사슬을 먼저 내보내 같은 칸의 백염 번호를 별도 줄에 놓습니다.
        private IEnumerable<(Vector2Int Cell, bool Flame, int Order, bool Candidate)> SoStartMarkers()
        {
            var pending = _soStartPlacement;
            if (pending != null && !pending.WhiteFlame && pending.Cells.Count > 0)
                yield return (pending.Cells[0], false, 1, true);
            else if (soDocument.lavaChain.enabled)
                yield return (soDocument.lavaChain.initialHeadCell, false, 1, false);

            bool editingFlame = pending != null && pending.WhiteFlame;
            if (editingFlame ? !pending.Random : soDocument.whiteFlame.enabled)
            {
                var cells = editingFlame ? pending.Cells : soDocument.whiteFlame.startingCells;
                for (int i = 0; i < cells.Count; i++) yield return (cells[i], true, i + 1, editingFlame);
            }
        }

        private Vector2Int? SoSharedStartCell()
        {
            Vector2Int? chainCell = null;
            foreach (var marker in SoStartMarkers())
            {
                if (!marker.Flame) chainCell = marker.Cell;
                else if (chainCell == marker.Cell) return chainCell;
            }
            return null;
        }

        private string SoStartMarkerTooltip(Vector2Int cell) => string.Join("\n", SoStartMarkers()
            .Where(marker => marker.Cell == cell)
            .Select(marker => (marker.Flame ? $"백염 시작 칸 {marker.Order}" : "용암 사슬 시작 칸")
                + (marker.Candidate ? " · 후보" : " · 확정")));

        // 두 지도에서 같은 칸 안의 상대 위치를 투영합니다. 후보는 점선, 적용한 위치는 실선입니다.
        private void DrawSoStartMarkers(CombatStageSoGrid grid, Rect bounds, Vector2Int? sharedCell, bool compact,
            Func<Vector2Int, Vector2, Vector2?> project)
        {
            foreach (var marker in SoStartMarkers())
            {
                if (!grid.Contains(marker.Cell)) continue;
                Color accent = marker.Candidate ? CombatStageSoTheme.Candidate : CombatStageSoTheme.Used;
                // 바깥 선택·타일 테두리는 남기고 안쪽에 시작 칸을 표시합니다.
                float inset = marker.Candidate ? .82f : .94f;
                float stroke = 2f;
                bool shared = marker.Cell == sharedCell;
                bool fitToCell = compact && _soFitGrid;
                Rect fitCell = default;
                if (fitToCell)
                {
                    if (!(project(marker.Cell, SoStartCorners[0]) is Vector2 lowLeft)
                        || !(project(marker.Cell, SoStartCorners[2]) is Vector2 highRight)) continue;
                    fitCell = Rect.MinMaxRect(lowLeft.x, highRight.y, highRight.x, lowLeft.y);
                    stroke = Mathf.Min(stroke, fitCell.width * .05f);
                    if (shared && marker.Flame) inset *= .76f;
                }
                using (new Handles.DrawingScope(accent))
                {
                    var previous = project(marker.Cell, SoStartCorners[3] * inset);
                    foreach (var corner in SoStartCorners)
                    {
                        var next = project(marker.Cell, corner * inset);
                        if (previous.HasValue && next.HasValue)
                            DrawSoStartEdge(previous.Value, next.Value, marker.Candidate, stroke);
                        previous = next;
                    }
                }

                if (fitToCell)
                {
                    DrawSoFitStartBadge(fitCell, marker.Flame, marker.Order, shared, accent);
                    continue;
                }
                if (!(project(marker.Cell, Vector2.zero) is Vector2 point) || !bounds.Contains(point)) continue;
                var text = new GUIContent(marker.Flame ? marker.Order.ToString() : "시작 칸");
                float height = compact ? 12f : 14f, iconSize = height - 2f;
                float width = iconSize + 4f + EditorStyles.miniLabel.CalcSize(text).x;
                float groupHeight = shared ? height * 2f : height;
                // 2D는 아래 오른쪽 ×n 자리를 남깁니다. 3D는 두 줄을 한 묶음으로 잘림 영역 안에 둡니다.
                float top = compact ? point.y + (shared ? 2f : 5f) - groupHeight : point.y - groupHeight * .5f;
                float y = Mathf.Clamp(top, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - groupHeight));
                if (shared && marker.Flame) y += height;
                var badge = new Rect(Mathf.Clamp(point.x - width * .5f, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - width)),
                    y, width, height);
                EditorGUI.DrawRect(badge, CombatStageSoTheme.Panel);
                CombatStageSoTheme.DrawIcon(new Rect(badge.x + 1f, badge.y + 1f, iconSize, iconSize),
                    marker.Flame ? SoWhiteFlameEntry.Icon : SoLavaChainEntry.Icon, accent);
                badge.xMin += iconSize + 3f;
                GUI.Label(badge, text, EditorStyles.miniLabel);
            }
        }

        // 맞춤 보기에서는 각 표식을 해당 칸 안에 넣고, 공유 칸은 사슬과 백염에 반씩 씁니다.
        private static void DrawSoFitStartBadge(Rect cell, bool flame, int order, bool shared, Color accent)
        {
            if (Event.current.type != EventType.Repaint) return;
            cell.xMin += 2f;
            cell.xMax -= 2f;
            cell.yMin += 2f;
            cell.yMax -= 2f;
            if (shared)
            {
                float middle = cell.center.x;
                if (flame) cell.xMin = middle;
                else cell.xMax = middle;
            }
            if (cell.width < 8f || cell.height < 8f) return;
            float iconSize = Mathf.Min(11f, Mathf.Min(cell.width, cell.height));
            Rect badge = new Rect(cell.center.x - iconSize * .5f, cell.center.y - iconSize * .5f, iconSize, iconSize);
            if (flame)
            {
                GUIContent number = new GUIContent(order.ToString());
                Vector2 textSize = EditorStyles.miniLabel.CalcSize(number);
                if (cell.width >= textSize.x && cell.height >= textSize.y)
                {
                    badge.size = textSize;
                    badge.center = cell.center;
                    EditorGUI.DrawRect(badge, CombatStageSoTheme.Panel);
                    GUI.Label(badge, number, EditorStyles.miniLabel);
                    return;
                }
            }
            EditorGUI.DrawRect(badge, CombatStageSoTheme.Panel);
            CombatStageSoTheme.DrawIcon(badge, flame ? SoWhiteFlameEntry.Icon : SoLavaChainEntry.Icon, accent);
        }

        private static void DrawSoStartEdge(Vector2 from, Vector2 to, bool candidate, float stroke)
        {
            if (!candidate)
            {
                Handles.DrawLine(from, to, stroke);
                return;
            }
            // 확대·축소해도 간격이 구별되도록 화면 길이로 나눕니다.
            int steps = Mathf.Clamp(Mathf.RoundToInt(Vector2.Distance(from, to) / 8f), 2, 32);
            for (int i = 0; i < steps; i++)
                Handles.DrawLine(Vector2.Lerp(from, to, (float)i / steps), Vector2.Lerp(from, to, (i + .58f) / steps), stroke);
        }
    }
}
