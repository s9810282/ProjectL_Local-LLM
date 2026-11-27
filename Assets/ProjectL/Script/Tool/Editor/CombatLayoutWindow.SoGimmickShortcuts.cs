using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    public sealed partial class CombatLayoutWindow
    {
        [System.NonSerialized] private SoGimmickEntry _soGimmickJump;

        // 배치 도구를 고르는 동안에는 작업본을 바꾸지 않습니다. 설치·사용 전환은 실제 맵 입력이 맡습니다.
        private void UseSoPlacementTool(SoTool tool, bool keepPaletteFilter = false)
        {
            if (!soDocument.IsOpen || !SoDraftEditable) return;
            if (GetSoWorkspace() == SoWorkspace.Layout) CancelSoWorkspaceInput();
            else SetSoWorkspace(SoWorkspace.Layout);
            soTool = tool;
            _soLastPaletteTool = tool;
            SoPaletteCategory? category = SoPaletteCategoryFor(tool);
            if (!keepPaletteFilter && category.HasValue)
            {
                showSoPalette = true;
                SetSoPaletteCategory(category.Value);
            }
            ShowSoPlacementProperties();
            Repaint();
            GUIUtility.ExitGUI();
        }

        private void OpenSoGimmickSettings(SoGimmickEntry entry)
        {
            if (!soDocument.IsOpen || !SoDraftEditable) return;
            OpenSoInspector(SoInspectorSection.Gimmicks);
            _soGimmickJump = entry;
            GUIUtility.ExitGUI();
        }

        private void DrawSoGimmickHeading(SoGimmickEntry entry)
        {
            Rect title = EditorGUILayout.GetControlRect(false, 28);
            CombatStageSoTheme.DrawGimmickTitle(title, entry.Icon, entry.Name, entry.IsUsed(this));
            if (_soGimmickJump != entry || Event.current.type != EventType.Repaint) return;
            soDetailsScroll.y = Mathf.Max(0, title.y - 4);
            _soGimmickJump = null;
            Repaint();
        }

        // 지형 단축 버튼은 실제 정의 목록을 펼칩니다. 목록을 보기만 했을 때 다른 지형이 붓으로 바뀌지 않게 합니다.
        private void OpenSoTerrainPalette()
        {
            if (!soDocument.IsOpen || !SoDraftEditable) return;
            if (GetSoWorkspace() == SoWorkspace.Layout) CancelSoWorkspaceInput();
            else SetSoWorkspace(SoWorkspace.Layout);
            showSoPalette = true;
            _soLastPaletteTool = soTool;
            SetSoPaletteCategory(SoPaletteCategory.Terrain);
            Repaint();
            GUIUtility.ExitGUI();
        }
    }
}
