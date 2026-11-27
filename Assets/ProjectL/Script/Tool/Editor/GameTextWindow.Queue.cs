using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    internal sealed partial class GameTextWindow
    {
        private readonly HashSet<string> _queuedAssets = new();
        private readonly HashSet<string> _failedAssets = new();

        private void DrawQueue()
        {
            _queuedAssets.Clear();
            _failedAssets.Clear();
            foreach (GameTextDraft item in drafts)
            {
                _queuedAssets.Add(item.Edit.AssetGuid);
                if (!string.IsNullOrEmpty(item.Error)) _failedAssets.Add(item.Edit.AssetGuid);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"미저장 SO {_queuedAssets.Count}개 · 문구 {drafts.Count}개", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                DrawQueueButton("원고 목록", drafts.Count > 0, false);
                DrawQueueButton($"실패 SO {_failedAssets.Count}개", _failedAssets.Count > 0, true);
            }
        }

        private void DrawQueueButton(string label, bool available, bool failuresOnly)
        {
            Rect anchor = GUILayoutUtility.GetRect(110f, RowHeight, GUILayout.Width(110f));
            using (new EditorGUI.DisabledScope(!available))
            {
                if (EditorGUI.DropdownButton(anchor, new GUIContent(label), FocusType.Keyboard))
                    PopupWindow.Show(anchor, new DraftPopup(this, failuresOnly));
            }
        }

        private sealed class DraftPopup : PopupWindowContent
        {
            private static readonly string[] Filters = { "원고 전체", "저장 실패" };
            private readonly GameTextWindow _owner;
            private Vector2 _scroll;
            private int _filter;

            internal DraftPopup(GameTextWindow owner, bool failuresOnly)
            {
                _owner = owner;
                _filter = failuresOnly ? 1 : 0;
            }

            public override Vector2 GetWindowSize()
            {
                float width = Mathf.Clamp(_owner.position.width - Margin * 2, 320f, 680f);
                return new Vector2(width, Mathf.Clamp(60f + _owner.drafts.Count * 88f, 148f, 440f));
            }

            public override void OnGUI(Rect rect)
            {
                int filter = GUILayout.Toolbar(_filter, Filters, GUILayout.Height(28f));
                if (_filter != filter)
                {
                    _filter = filter;
                    _scroll = Vector2.zero;
                }

                GameTextDraft selected = null;
                bool any = false;
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                foreach (GameTextDraft item in _owner.drafts)
                {
                    bool failed = !string.IsNullOrEmpty(item.Error);
                    if (_filter == 1 && !failed) continue;
                    any = true;
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField($"{item.AssetName} · {item.Label}", EditorStyles.wordWrappedLabel);
                            if (GUILayout.Button("열기", GUILayout.Width(56f), GUILayout.Height(RowHeight)))
                                selected = item;
                        }
                        EditorGUILayout.LabelField(item.Edit.Path, EditorStyles.wordWrappedMiniLabel);
                        if (failed)
                            EditorGUILayout.HelpBox(item.Error, MessageType.Warning);
                    }
                }
                if (!any) EditorGUILayout.LabelField(_filter == 1 ? "저장에 실패한 문구가 없습니다." : "미저장 문구가 없습니다.");
                EditorGUILayout.EndScrollView();

                if (selected != null)
                {
                    editorWindow.Close();
                    _owner.Focus();
                    _owner.OpenDraft(selected);
                    GUIUtility.ExitGUI();
                }
            }
        }
    }
}
