using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>이 뷰에서 사용하는 화면 사진 한 장을 읽고 원본 비율에 맞춰 문구 위치를 표시합니다.</summary>
    internal sealed class GameTextPicture
    {
        private string _path;
        internal Texture2D Image { get; private set; }
        internal string Error { get; private set; }

        internal void Load(string path)
        {
            if (path == _path && Image != null)
                return;
            Clear();
            if (string.IsNullOrEmpty(path))
                return;

            // 문서 폴더의 원본을 읽어 에디터 메모리에만 둡니다.
            _path = path;
            Texture2D loaded = null;
            try
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(Application.dataPath, "..", path));
                loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                if (loaded.LoadImage(bytes, true))
                {
                    Image = loaded;
                    loaded = null;
                }
                else
                    Error = $"화면 사진을 읽을 수 없습니다. {path}";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                || ex is ArgumentException || ex is UnityException)
            {
                Error = $"화면 사진을 열 수 없습니다. {path}\n{ex.Message}";
            }
            finally
            {
                if (loaded != null) UnityEngine.Object.DestroyImmediate(loaded);
            }
        }

        internal void Clear()
        {
            if (Image != null) UnityEngine.Object.DestroyImmediate(Image);
            Image = null;
            Error = null;
            _path = null;
        }

        internal static Rect Fit(Rect frame, Vector2 original)
        {
            float scale = Mathf.Min(frame.width / original.x, frame.height / original.y);
            Vector2 size = original * scale;
            return new Rect(frame.center - size * 0.5f, size);
        }

        internal void Draw(Rect frame, Rect highlight, string label)
        {
            if (Image == null || Event.current.type != EventType.Repaint)
                return;
            Rect picture = Fit(frame, new Vector2(Image.width, Image.height));
            EditorGUI.DrawRect(frame, new Color(0.13f, 0.13f, 0.13f));
            GUI.DrawTexture(picture, Image, ScaleMode.StretchToFill);
            if (highlight.width <= 0f || highlight.height <= 0f)
                return;
            Rect target = new Rect(picture.x + picture.width * highlight.x, picture.y + picture.height * highlight.y,
                picture.width * highlight.width, picture.height * highlight.height);
            Color accent = new Color(1f, 0.81f, 0.22f);
            EditorGUI.DrawRect(new Rect(target.x, target.y, target.width, 2f), accent);
            EditorGUI.DrawRect(new Rect(target.x, target.yMax - 2f, target.width, 2f), accent);
            EditorGUI.DrawRect(new Rect(target.x, target.y, 2f, target.height), accent);
            EditorGUI.DrawRect(new Rect(target.xMax - 2f, target.y, 2f, target.height), accent);

            var content = new GUIContent(label);
            float width = Mathf.Min(picture.width, EditorStyles.whiteMiniLabel.CalcSize(content).x + 8f);
            Rect badge = new Rect(Mathf.Min(target.x, picture.xMax - width), Mathf.Max(picture.y, target.y - 17f), width, 17f);
            EditorGUI.DrawRect(badge, new Color(0.12f, 0.10f, 0.04f));
            badge.xMin += 4f;
            GUI.Label(badge, content, EditorStyles.whiteMiniLabel);
        }
    }
}
