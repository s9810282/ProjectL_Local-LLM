using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>기획자가 옆에 띄워 두고 선택한 문구의 화면 위치를 참고하는 보조 창입니다.</summary>
    internal sealed class GameTextPictureWindow : EditorWindow
    {
        [SerializeField] private string imagePath;
        [SerializeField] private string siteTitle;
        [SerializeField] private string caption;
        [SerializeField] private Rect highlight;
        [SerializeField] private string fieldLabel;

        private readonly GameTextPicture _picture = new();

        internal static void Open(GameTextUsageSite site, string label)
        {
            bool firstOpen = !HasOpenInstances<GameTextPictureWindow>();
            var window = GetWindow<GameTextPictureWindow>(true, "게임 글 · 사용 화면", true);
            if (firstOpen)
            {
                Rect main = EditorGUIUtility.GetMainWindowPosition();
                var size = new Vector2(Mathf.Min(1200f, main.width * .86f), Mathf.Min(850f, main.height * .78f));
                window.position = new Rect(main.center - size * .5f, size);
            }

            window.imagePath = site.ImagePath;
            window.siteTitle = site.Title;
            window.caption = site.Caption;
            window.highlight = site.Highlight;
            window.fieldLabel = label;
            window._picture.Load(site.ImagePath);
            window.Repaint();
        }

        private void OnEnable()
        {
            minSize = new Vector2(320f, 220f);
            _picture.Load(imagePath);
        }

        private void OnDisable() => _picture.Clear();

        private void OnGUI()
        {
            EditorGUILayout.LabelField(siteTitle, EditorStyles.wordWrappedLabel);
            if (!string.IsNullOrEmpty(caption))
                EditorGUILayout.LabelField(caption, EditorStyles.wordWrappedMiniLabel);
            if (_picture.Image != null)
            {
                Rect frame = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                _picture.Draw(frame, highlight, fieldLabel);
            }
            else
                EditorGUILayout.HelpBox(_picture.Error ?? "등록된 화면 사진이 없습니다.", MessageType.Info);
            if (GUILayout.Button("닫기", GUILayout.Height(32f)))
                Close();
        }
    }
}
