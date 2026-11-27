using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    internal static partial class CombatStageSoTheme
    {
        private static ButtonStyles _buttons;

        internal static GUIStyle Button => Buttons.Regular;
        internal static GUIStyle CompactButton => Buttons.Compact;
        internal static GUIStyle SelectedButton => Buttons.Selected;
        internal static GUIStyle SelectedCompactButton => Buttons.SelectedCompact;
        internal static GUIStyle CheckButton => Buttons.Check;
        internal static GUIStyle PrimaryButton => Buttons.Primary;
        internal static GUIStyle ToolbarRow => Buttons.Row;

        private static ButtonStyles Buttons
        {
            get
            {
                if (_buttons == null || _buttons.Skin != GUI.skin || _buttons.Dark != EditorGUIUtility.isProSkin)
                {
                    ReleaseButtons();
                    _buttons = new ButtonStyles();
                }
                return _buttons;
            }
        }

        private static void ReleaseButtons()
        {
            if (_buttons == null) return;
            _buttons.ReleaseTextures();
            _buttons = null;
        }

        // SO 창에서만 쓰는 스타일입니다. 테두리와 면을 그리는 작은 텍스처는 현재 스킨에서 함께 씁니다.
        private sealed class ButtonStyles
        {
            private readonly List<Texture2D> _textures = new List<Texture2D>();
            internal readonly GUISkin Skin = GUI.skin;
            internal readonly bool Dark = EditorGUIUtility.isProSkin;
            internal readonly GUIStyle Regular, Compact, Selected, SelectedCompact, Check, Primary, Row;

            internal ButtonStyles()
            {
                // 고유 이름을 주어 Unity Toolbar가 내장 좌·중·우 miniButton으로 바꾸지 않게 합니다.
                Regular = new GUIStyle(Skin.button)
                {
                    name = "CombatStageSoButton", fixedHeight = 28, fixedWidth = 0, fontSize = 12,
                    alignment = TextAnchor.MiddleCenter, wordWrap = false,
                    padding = new RectOffset(5, 5, 2, 2), margin = new RectOffset(2, 2, 1, 1),
                    border = new RectOffset(4, 2, 2, 2)
                };
                SetStates(Regular.normal, Regular.hover, Regular.active, Regular.focused,
                    Tone(0x364348, 0xFCFDFB), Tone(0x748781, 0x657970), Text);
                SetStates(Regular.onNormal, Regular.onHover, Regular.onActive, Regular.onFocused,
                    Tone(0x345C50, 0xD6EDE2), Used, Text, true);
                Compact = new GUIStyle(Regular)
                {
                    name = "CombatStageSoCompact", fixedHeight = 24, padding = new RectOffset(3, 3, 1, 1)
                };
                Selected = AsSelected(Regular);
                SelectedCompact = AsSelected(Compact);
                Primary = new GUIStyle(Regular)
                {
                    name = "CombatStageSoPrimary", fixedHeight = 32, fontSize = 13, fontStyle = FontStyle.Bold
                };
                SetStates(Primary.normal, Primary.hover, Primary.active, Primary.focused,
                    Used, Tone(0xD8F9EB, 0x104D3C), Tone(0x152D24, 0xFFFFFF));
                Check = new GUIStyle(Primary) { name = "CombatStageSoCheck" };
                SetStates(Check.normal, Check.hover, Check.active, Check.focused, Panel, Used, Used);
                Row = new GUIStyle(EditorStyles.toolbar)
                {
                    fixedHeight = 0, stretchHeight = false, padding = new RectOffset(4, 4, 2, 2)
                };
            }

            // 팔레트처럼 다시 눌러도 명령이 실행되는 버튼에 토글과 같은 선택 모양을 씁니다.
            private static GUIStyle AsSelected(GUIStyle source) => new GUIStyle(source)
            {
                normal = source.onNormal, hover = source.onHover, active = source.onActive, focused = source.onFocused
            };

            private void SetStates(GUIStyleState normal, GUIStyleState hover, GUIStyleState active, GUIStyleState focus,
                Color face, Color edge, Color ink, bool selected = false)
            {
                SetState(normal, face, edge, ink, 1, selected);
                SetState(hover, Color.Lerp(face, ink, .08f), edge, ink, 2, selected);
                SetState(active, Color.Lerp(face, ink, .16f), edge, ink, 2, selected);
                SetState(focus, face, ink, ink, 2, selected);
            }

            private void SetState(GUIStyleState state, Color face, Color edge, Color ink, int border, bool selected)
            {
                const int size = 8;
                var pixels = new Color32[size * size];
                int leftEdge = selected ? 4 : border;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        pixels[y * size + x] = x < leftEdge || x >= size - border || y < border || y >= size - border ? edge : face;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _textures.Add(texture);
                state.scaledBackgrounds = System.Array.Empty<Texture2D>();
                state.background = texture;
                state.textColor = ink;
            }

            internal void ReleaseTextures()
            {
                foreach (var texture in _textures) Object.DestroyImmediate(texture);
                _textures.Clear();
            }
        }
    }
}
