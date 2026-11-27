using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    // ChapterTwo까지는 CombatStageSoIcons의 4×4 칸을 왼쪽 위부터 읽습니다.
    internal enum SoEditorIcon
    {
        Rail, Rockfall, Haboob, Meteor,
        LavaChain, LavaEruption, WhiteFlame, Platform,
        Combat, Boss, Chapter, Warning,
        Error, Check, ChapterOne, ChapterTwo, Tornado
    }

    internal static partial class CombatStageSoTheme
    {
        private const string IconSheetGuid = "1a26c22c29ab47afa1166531cd90df5d";
        private static Texture2D _iconSheet;
        private static bool _lookedUpIcons;
        private static GUIStyle _heading;
        private static GUIStyle _usedLabel;
        private static bool _headingIsDark;

        static CombatStageSoTheme()
        {
            EditorApplication.projectChanged += () => _lookedUpIcons = false;
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseButtons;
            EditorApplication.quitting += ReleaseButtons;
        }

        private static Color Tone(int dark, int light)
        {
            int rgb = EditorGUIUtility.isProSkin ? dark : light;
            return new Color32((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255);
        }

        internal static Color Backdrop => Tone(0x191E20, 0xE5E9E6);
        internal static Color Panel => Tone(0x242A2D, 0xF4F6F3);
        internal static Color Text => Tone(0xEDF2EE, 0x20292A);
        internal static Color Used => Tone(0xA7E6CF, 0x17624F);
        internal static Color Candidate => Tone(0xFFC478, 0x834900);
        internal static Color Error => Tone(0xFFABAB, 0x973642);

        internal static SoEditorIcon ChapterIcon(int mapKey) => mapKey switch
        {
            1 => SoEditorIcon.ChapterOne,
            2 => SoEditorIcon.ChapterTwo,
            _ => SoEditorIcon.Chapter
        };

        internal static Color ChapterColor(int mapKey) => mapKey switch
        {
            1 => Tone(0xDBC593, 0x70501A),
            2 => Tone(0xFF9E89, 0x923D2F),
            _ => Tone(0xBDCCD0, 0x495B61)
        };

        private static Color GimmickColor(SoEditorIcon icon) => icon switch
        {
            SoEditorIcon.Rail => Tone(0x9BCBE0, 0x275C73),
            SoEditorIcon.Rockfall => Tone(0xE3C7A0, 0x755328),
            SoEditorIcon.Haboob => Tone(0x95D7CD, 0x25685F),
            SoEditorIcon.Meteor => Tone(0xFFAE82, 0x8A4127),
            SoEditorIcon.LavaChain => Tone(0xD7ADF3, 0x684385),
            SoEditorIcon.LavaEruption => Tone(0xFF9692, 0x963C3C),
            SoEditorIcon.WhiteFlame => Tone(0xDFECFF, 0x395C84),
            SoEditorIcon.Platform => Tone(0xBCCCA3, 0x4F613A),
            SoEditorIcon.Tornado => Tone(0xADDEF4, 0x285E7D),
            _ => Text
        };

        internal static void FillPanel(Rect rect)
        {
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(rect, Panel);
        }

        internal static void DrawOutline(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y + 1, 1, rect.height - 2), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1, rect.y + 1, 1, rect.height - 2), color);
        }

        internal static void DrawIcon(Rect rect, SoEditorIcon icon, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (icon == SoEditorIcon.Tornado)
            {
                // 아래로 좁아지는 네 바람 띠를 작은 카드에서도 구분할 수 있게 그립니다.
                for (int band = 0; band < 4; band++)
                {
                    float width = rect.width * (.88f - .21f * band);
                    float center = rect.center.x + (band % 2 == 0 ? .04f : -.04f) * rect.width;
                    EditorGUI.DrawRect(new Rect(center - width / 2, rect.y + rect.height * (.15f + .2f * band),
                        width, rect.height * .1f), color);
                }
                return;
            }
            if (!_lookedUpIcons)
            {
                _lookedUpIcons = true;
                string path = AssetDatabase.GUIDToAssetPath(IconSheetGuid);
                _iconSheet = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (!_iconSheet)
            {
                DrawOutline(new Rect(rect.center.x - 4, rect.center.y - 4, 8, 8), color);
                return;
            }
            const int columns = 4;
            const float step = 1f / columns;
            int index = (int)icon;
            var uv = new Rect(index % columns * step, 1f - (index / columns + 1) * step, step, step);
            Color previous = GUI.color;
            try
            {
                GUI.color = previous * color;
                GUI.DrawTextureWithTexCoords(rect, _iconSheet, uv);
            }
            finally { GUI.color = previous; }
        }

        internal static void DrawGimmickTitle(Rect rect, SoEditorIcon icon, string title, bool used)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_heading == null || _headingIsDark != EditorGUIUtility.isProSkin)
            {
                _headingIsDark = EditorGUIUtility.isProSkin;
                _heading = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
                _heading.normal.textColor = Text;
                _heading.hover.textColor = Text;
                _usedLabel = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft };
                _usedLabel.normal.textColor = Used;
                _usedLabel.hover.textColor = Used;
            }
            Color accent = GimmickColor(icon);
            var tile = new Rect(rect.x + 2, rect.center.y - 12, 24, 24);
            EditorGUI.DrawRect(tile, Color.Lerp(Panel, accent, .12f));
            DrawIcon(new Rect(tile.x + 2, tile.y + 2, 20, 20), icon, accent);
            float titleEnd = used ? rect.xMax - 55 : rect.xMax;
            GUI.Label(Rect.MinMaxRect(tile.xMax + 5, rect.y, titleEnd, rect.yMax), title, _heading);
            if (used)
            {
                DrawIcon(new Rect(titleEnd, rect.center.y - 7, 14, 14), SoEditorIcon.Check, Used);
                GUI.Label(Rect.MinMaxRect(titleEnd + 15, rect.y, rect.xMax, rect.yMax), "사용 중", _usedLabel);
            }
        }
    }
}
