using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using SpriteUtility = UnityEditor.Sprites.SpriteUtility;

namespace ProjectL.Tool.Editor
{
    /// <summary>선택한 글의 사용 화면과 실제 아이콘을 읽기 전용으로 표시합니다.</summary>
    internal sealed class GameTextUsagePreview
    {
        private IReadOnlyList<GameTextUsageSite> _sites = Array.Empty<GameTextUsageSite>();
        private string[] _titles = Array.Empty<string>();
        private string _fieldLabel;
        private int _index;
        private readonly GameTextPicture _picture = new();
        private Texture2D _iconSource;
        private Rect _iconSlice;

        internal void Select(GameTextRow row, IReadOnlyList<GameTextRow> catalog, bool keepSite = false)
        {
            string previous = keepSite && _index < _titles.Length ? _titles[_index] : null;
            _fieldLabel = row?.Label;
            _sites = row == null ? Array.Empty<GameTextUsageSite>() : GameTextUsage.For(row, catalog);
            _titles = new string[_sites.Count];
            for (int i = 0; i < _sites.Count; i++)
                _titles[i] = _sites[i].Title;
            SelectSite(previous == null ? 0 : Mathf.Max(0, Array.IndexOf(_titles, previous)));
        }

        internal void Clear()
        {
            Select(null, Array.Empty<GameTextRow>());
        }

        internal void Draw(float availableWidth, bool compact)
        {
            EditorGUILayout.LabelField("사용 화면", EditorStyles.boldLabel);
            if (_sites.Count == 0)
            {
                EditorGUILayout.LabelField("사용 화면 미확인", EditorStyles.wordWrappedLabel);
                return;
            }

            if (_sites.Count > 1)
            {
                int next = EditorGUILayout.Popup(_index, _titles, GUILayout.Height(28));
                if (next != _index)
                {
                    SelectSite(next);
                    GUIUtility.ExitGUI();
                }
            }

            GameTextUsageSite site = _sites[_index];
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_iconSource != null)
                {
                    float size = compact ? 34f : 46f;
                    Rect iconRect = GUILayoutUtility.GetRect(size, size, GUILayout.ExpandWidth(false));
                    DrawSprite(iconRect);
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(site.Title, EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField(site.Instruction, EditorStyles.wordWrappedLabel);
                }
            }

            if (_picture.Image == null)
            {
                EditorGUILayout.HelpBox(_picture.Error ?? "등록된 화면 사진이 없습니다.", MessageType.None);
                return;
            }

            if (!compact)
            {
                float height = Mathf.Clamp(availableWidth * _picture.Image.height / _picture.Image.width, 64f, 190f);
                Rect frame = EditorGUILayout.GetControlRect(false, height);
                _picture.Draw(frame, site.Highlight, _fieldLabel);
                EditorGUIUtility.AddCursorRect(frame, MouseCursor.Zoom);
                if (GUI.Button(frame, GUIContent.none, GUIStyle.none))
                    GameTextPictureWindow.Open(site, _fieldLabel);
            }

            if (!string.IsNullOrEmpty(site.Caption))
                EditorGUILayout.LabelField(site.Caption, EditorStyles.wordWrappedMiniLabel);
            Rect button = EditorGUILayout.GetControlRect(false, 32f);
            if (GUI.Button(button, "화면 크게 보기"))
                GameTextPictureWindow.Open(site, _fieldLabel);
        }

        private void SelectSite(int index)
        {
            _index = index;
            Sprite icon = _sites.Count > 0 ? _sites[index].Icon : null;
            // 아틀라스 패킹 전의 텍스처를 사용하면 Sprite.rect가 가리키는 원본 조각을 그대로 표시할 수 있습니다.
            _iconSource = icon != null ? SpriteUtility.GetSpriteTexture(icon, false) : null;
            _iconSlice = icon != null ? icon.rect : default;
            _picture.Load(_sites.Count > 0 ? _sites[index].ImagePath : null);
        }

        private void DrawSprite(Rect frame)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Rect uv = new Rect(_iconSlice.x / _iconSource.width, _iconSlice.y / _iconSource.height,
                _iconSlice.width / _iconSource.width, _iconSlice.height / _iconSource.height);
            GUI.DrawTextureWithTexCoords(GameTextPicture.Fit(frame, _iconSlice.size), _iconSource, uv);
        }
    }
}
