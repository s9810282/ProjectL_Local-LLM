using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    // 이동 플랫폼 편집입니다(기둥·플랫폼 View 계획 — 맵 에디터). 값 규칙은 Core MovingPlatformSpec이 원본이고(작업본 TrySpec),
    // 저장 검사는 복제본 GetData가 같은 계약으로 막습니다. 여기는 판 안·서로 겹침처럼 전투 진입 전에 바로 보일 것만 봅니다.
    public sealed partial class CombatLayoutWindow
    {
        private static readonly Color PlatformColor = new Color(.72f, .5f, .28f), PlatformRouteColor = new Color(.55f, .42f, .3f);
        private const string SoPlatformPaletteKey = "gimmick:platform";
        // 패널에서 고른 플랫폼 번호입니다(맵 강조·도구 줄). -1이면 고른 것이 없습니다.
        [SerializeField] private int soSelectedPlatform = -1;

        // 맵 도구로 누른 칸에 새 플랫폼을 놓습니다. 기본 = 길이 2 가로 모양, 가로 경로(시작 위치에서 오른쪽으로 갈 수 있는 만큼 최대 3칸), 오른쪽 진행.
        // 판 오른쪽 끝이면 왼쪽으로 경로를 잡습니다. 경로·길이·방향은 '기믹 → 이동 플랫폼'에서 고칩니다.
        private void PlaceSoPlatform(Vector2Int cell, CombatStageSoGrid grid)
        {
            const int length = 2;
            if (!grid.Contains(cell) || !grid.Contains(cell + new Vector2Int(length - 1, 0)))
            {
                SetSoNotice("플랫폼(길이 2)이 판 밖으로 나가 놓을 수 없습니다. 오른쪽 끝에서 한 칸 안쪽을 누르세요.", MessageType.Warning);
                return;
            }
            int lastAnchorX = grid.Columns - length;
            int end = Mathf.Min(cell.x + 3, lastAnchorX);
            int start = cell.x;
            if (end == start) start = Mathf.Max(0, cell.x - 3);
            if (end == start)
            {
                SetSoNotice("이 판은 가로로 움직일 자리가 없습니다. 플랫폼을 놓은 뒤 세부 설정에서 세로 경로로 바꾸세요.", MessageType.Warning);
                return;
            }
            var platform = new CombatStageSoPlatform
            {
                sourceId = soDocument.NextSourceId(),
                length = length,
                shapeAxis = 1,
                routeStart = new Vector2Int(start, cell.y),
                routeEnd = new Vector2Int(end, cell.y),
                initialAnchor = cell,
                initialSign = 1,
            };
            if (platform.TrySpec(out string problem) == null)
            {
                SetSoNotice("플랫폼 값이 맞지 않아 놓지 않았습니다: " + problem, MessageType.Warning);
                return;
            }
            SoChange("이동 플랫폼 놓기", () => soDocument.platforms.Add(platform));
            soSelectedPlatform = soDocument.platforms.Count - 1;
            SetSoNotice($"플랫폼 #{platform.sourceId}를 놓았습니다. 경로 끝·길이·방향은 '이동 플랫폼 설정'에서 고칩니다.", MessageType.Info);
        }

        // 플랫폼 도구 줄입니다: 개수, 고른 플랫폼, 설정 바로가기.
        private void DrawSoPlatformToolBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"이동 플랫폼: {soDocument.platforms.Count}개", EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                if (GUILayout.Button("이동 플랫폼 설정", CombatStageSoTheme.CompactButton, GUILayout.ExpandWidth(false))) OpenSoGimmickSettings(SoPlatformEntry);
                GUILayout.FlexibleSpace();
            }
        }

        // 기믹 패널의 이동 플랫폼 묶음입니다. 플랫폼마다 길이·모양 축·경로 두 끝·시작 위치·처음 방향을 고칩니다.
        private void DrawSoPlatforms(CombatStageSoDocument document)
        {
            GUILayout.Space(6);
            DrawSoGimmickHeading(SoPlatformEntry);
            EditorGUILayout.LabelField("매 컨트롤러 턴 경계마다 길이만큼 움직입니다(길이가 긴 것부터, 같으면 무작위). 막히면 남은 이동을 되돌리고, 경로 끝에서는 안쪽을 봅니다. " +
                "모양은 시작 위치에서 모양 축의 + 방향으로 늘어납니다. 이동 축은 경로 두 끝에서 정해지고, 방향 +1은 그 축 좌표가 커지는 쪽입니다.", EditorStyles.wordWrappedMiniLabel);
            for (int i = 0; i < document.platforms.Count; i++)
            {
                int index = i;
                CombatStageSoPlatform platform = document.platforms[i];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool selected = soSelectedPlatform == index;
                        if (GUILayout.Toggle(selected, $"플랫폼 #{platform.sourceId}", CombatStageSoTheme.CompactButton, GUILayout.ExpandWidth(false)) != selected)
                            soSelectedPlatform = selected ? -1 : index;
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("지우기", CombatStageSoTheme.CompactButton, GUILayout.Width(52)))
                        {
                            SoChange("이동 플랫폼 지우기", () => document.platforms.RemoveAt(index));
                            if (soSelectedPlatform >= document.platforms.Count) soSelectedPlatform = -1;
                            GUIUtility.ExitGUI();
                        }
                    }
                    if (SoInt("길이(1~3)", platform.length, out int length))
                        SoChange("플랫폼 길이 변경", () => platform.length = length);
                    int axis = EditorGUILayout.Popup("모양 축", platform.shapeAxis == 2 ? 1 : 0, new[] { "가로(+X)", "세로(+Y)" });
                    if (axis != (platform.shapeAxis == 2 ? 1 : 0))
                        SoChange("플랫폼 모양 축 변경", () => platform.shapeAxis = axis == 1 ? 2 : 1);
                    DrawSoPlatformCell("경로 시작", platform.routeStart, value => platform.routeStart = value);
                    DrawSoPlatformCell("경로 끝", platform.routeEnd, value => platform.routeEnd = value);
                    DrawSoPlatformCell("시작 위치", platform.initialAnchor, value => platform.initialAnchor = value);
                    int sign = EditorGUILayout.Popup("처음 방향", platform.initialSign < 0 ? 1 : 0, new[] { "+1 (좌표 증가)", "-1 (좌표 감소)" });
                    if (sign != (platform.initialSign < 0 ? 1 : 0))
                        SoChange("플랫폼 처음 방향 변경", () => platform.initialSign = sign == 1 ? -1 : 1);
                    if (platform.TrySpec(out string problem) == null)
                        EditorGUILayout.HelpBox("값이 맞지 않습니다: " + problem, MessageType.Warning);
                }
            }
            if (GUILayout.Button("플랫폼 추가 (맵 도구로 놓기)", CombatStageSoTheme.Button)) UseSoPlacementTool(SoTool.Platform);
            EditorGUILayout.LabelField("처음 칸에 보스·구조물이 있으면 안 되고, 처음 칸 바닥(낭떠러지 등) 검사는 저장 검사와 전투 진입이 Core로 판정합니다.", EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawSoPlatformCell(string label, Vector2Int value, System.Action<Vector2Int> set)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(label);
                EditorGUI.BeginChangeCheck();
                int x = EditorGUILayout.DelayedIntField(value.x);
                int y = EditorGUILayout.DelayedIntField(value.y);
                if (EditorGUI.EndChangeCheck()) SoChange($"플랫폼 {label} 변경", () => set(new Vector2Int(x, y)));
            }
        }

        // 2D·3D 칸 색입니다: 경로 칸(옅게)과 처음 칸(진하게). 값이 맞지 않는 플랫폼은 칸이 없습니다.
        private void CollectSoPlatformCells(HashSet<Vector2Int> route, HashSet<Vector2Int> initial)
        {
            foreach (CombatStageSoPlatform platform in soDocument.platforms)
            {
                foreach (var cell in platform.RouteCells()) route.Add(cell);
                foreach (var cell in platform.InitialCells()) initial.Add(cell);
            }
        }

        // 처음 칸 위에 처음 방향 화살표 글자를 놓습니다(이동 축 · 부호).
        private static string SoPlatformArrow(CombatStageSoPlatform platform)
        {
            bool horizontal = platform.routeStart.y == platform.routeEnd.y;
            return horizontal ? (platform.initialSign > 0 ? "→" : "←") : (platform.initialSign > 0 ? "↑" : "↓");
        }

        // 처음 칸 오른쪽 위에 그 플랫폼의 처음 방향 화살표를 씁니다(앵커 칸에만, 같은 칸 여러 플랫폼이면 첫 것).
        private void DrawSoPlatformArrow(Rect rect, Vector2Int cell)
        {
            CombatStageSoPlatform platform = soDocument.platforms.FirstOrDefault(p => p.initialAnchor == cell && p.TrySpec(out _) != null);
            if (platform == null) return;
            GUI.Label(new Rect(rect.xMax - 16, rect.y, 16, 16), SoPlatformArrow(platform), EditorStyles.whiteBoldLabel);
        }

        // 판 안·처음 칸 겹침 검사입니다. Core 값 규칙은 저장 검사(복제본 GetData)가 같은 계약으로 막으므로 여기서는 그 이유만 같이 보입니다.
        private void AddSoPlatformProblems(List<CombatStageSoIssue> problems, CombatStageSoGrid grid)
        {
            var taken = new Dictionary<Vector2Int, long>();
            foreach (CombatStageSoPlatform platform in soDocument.platforms)
            {
                if (platform.TrySpec(out string problem) == null)
                {
                    problems.Add(new CombatStageSoIssue($"이동 플랫폼 #{platform.sourceId} 값: {problem}", platform.initialAnchor));
                    continue;
                }
                var outside = platform.RouteCells().FirstOrDefault(cell => !grid.Contains(cell));
                if (platform.RouteCells().Any(cell => !grid.Contains(cell)))
                    problems.Add(new CombatStageSoIssue($"이동 플랫폼 #{platform.sourceId}의 경로가 판 밖으로 나갑니다 ({outside.x}, {outside.y}).", outside));
                foreach (var cell in platform.InitialCells())
                {
                    if (taken.TryGetValue(cell, out long other))
                        problems.Add(new CombatStageSoIssue($"이동 플랫폼 #{platform.sourceId}와 #{other}의 처음 칸이 겹칩니다 ({cell.x}, {cell.y}).", cell));
                    else taken[cell] = platform.sourceId;
                }
            }
        }
    }
}
