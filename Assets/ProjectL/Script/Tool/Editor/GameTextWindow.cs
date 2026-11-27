using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>게임 문구를 찾아 사용 화면을 확인하고 해당 SO에 저장하는 창입니다.</summary>
    internal sealed partial class GameTextWindow : EditorWindow
    {
        private const string All = "전체";
        private const string SearchControl = "GameTextSearch";
        private const float RowHeight = 32f;
        private const float Margin = 8f;
        private const float DividerHeight = 14f;
        private const float MinDetailsHeight = 200f;
        private const string ListRatioKey = "ProjectL.GameTextWindow.ListHeightRatio";
        private static readonly GUIContent DividerHint = new GUIContent("", "위아래로 끌어 목록과 편집 영역의 높이를 조절하세요.");

        [SerializeField] private string search = "";
        [SerializeField] private string category = All;
        [SerializeField] private ScriptableObject selectedAsset;
        [SerializeField] private string selectedPath;

        private List<GameTextRow> _rows = new();
        private readonly Dictionary<string, int> _counts = new();
        private readonly List<string> _categories = new();
        private string[] _categoryOptions = Array.Empty<string>();
        private readonly HashSet<ScriptableObject> _collapsed = new();
        private readonly List<ResultLine> _lines = new();
        private readonly GameTextUsagePreview _preview = new();
        private GameTextRow _selection;
        private Vector2 _categoryScroll;
        private Vector2 _resultScroll;
        private Vector2 _detailScroll;
        private int _assetCount;
        private int _matchCount;
        private string _error;
        private bool _focusSearch;
        private float _listRatio;
        private float _grabOffset;

        private readonly struct ResultLine
        {
            internal readonly GameTextRow Row;
            internal readonly bool Header;
            internal readonly string Text;

            internal ResultLine(GameTextRow row, bool header)
            {
                Row = row;
                Header = header;
                Text = header ? row.AssetName : row.Value.Replace('\r', ' ').Replace('\n', ' ');
            }
        }

        [MenuItem("ProjectL/게임 글 편집")]
        private static void Open() => GetWindow<GameTextWindow>("게임 글 편집").Show();

        private void OnEnable()
        {
            titleContent = new GUIContent("게임 글 편집");
            minSize = new Vector2(520, 510);
            _listRatio = EditorPrefs.GetFloat(ListRatioKey, .44f);
            EnableEditing();
            RefreshCatalog();
        }

        private void OnDisable()
        {
            DisableEditing();
            _preview.Clear();
        }

        private void RefreshCatalog()
        {
            _refreshAt = 0;
            try
            {
                _rows = GameTextCatalog.Read();
                _error = null;
            }
            catch (Exception ex)
            {
                _rows.Clear();
                _error = ex.Message;
                Debug.LogException(ex);
            }
            ReindexCatalog();
        }

        private void ReindexCatalog()
        {
            _counts.Clear();
            var assets = new HashSet<ScriptableObject>();
            foreach (GameTextRow row in _rows)
            {
                if (!assets.Add(row.Asset)) continue;
                _counts.TryGetValue(row.Category, out int count);
                _counts[row.Category] = count + 1;
            }
            _assetCount = assets.Count;
            _collapsed.RemoveWhere(asset => !assets.Contains(asset));
            _categories.Clear();
            _categories.Add(All);
            foreach (string name in GameTextRules.Categories)
            {
                if (name != GameTextRules.Other || _counts.ContainsKey(name))
                    _categories.Add(name);
            }
            _categoryOptions = _categories.ConvertAll(CategoryLabel).ToArray();
            if (!_categories.Contains(category)) category = All;
            RebuildResults();
            RestoreSelection();
        }

        private string CategoryLabel(string name)
        {
            _counts.TryGetValue(name, out int count);
            return $"{name}   {(name == All ? _assetCount : count)}";
        }

        private void RebuildResults()
        {
            _lines.Clear();
            _matchCount = 0;
            string[] terms = (search ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            ScriptableObject previous = null;
            foreach (GameTextRow row in _rows)
            {
                if ((category != All && category != row.Category) || !row.Matches(terms)) continue;
                _matchCount++;
                if (row.Asset != previous)
                {
                    _lines.Add(new ResultLine(row, true));
                    previous = row.Asset;
                }
                if (!_collapsed.Contains(row.Asset)) _lines.Add(new ResultLine(row, false));
            }
        }

        private void ChangeFilter(string newCategory, string newSearch)
        {
            category = newCategory;
            search = newSearch;
            _resultScroll = Vector2.zero;
            _collapsed.Clear();
            RebuildResults();
        }

        private void OnGUI()
        {
            float width = position.width;
            float height = position.height;
            bool compact = width < 800;
            int dividerId = GUIUtility.GetControlID(FocusType.Passive);
            ResetDraftInput();
            HandleEditShortcut();
            if (_error != null)
            {
                if (GUIUtility.hotControl == dividerId) GUIUtility.hotControl = 0;
                DrawSearch(width);
                EditorGUI.HelpBox(new Rect(Margin, 54, width - 2 * Margin, 64), _error, MessageType.Error);
                if (HasDraft) DrawDetails(new Rect(Margin, 126, width - 2 * Margin, height - 132), compact);
                return;
            }

            float sidebar = compact ? 0 : Mathf.Clamp(width * .20f, 176, 235);
            float left = sidebar + Margin;
            float resultWidth = width - left - Margin;
            var categoryTitle = category == All ? null : new GUIContent(GameTextRules.CategoryTitle(category));
            float titleHeight = categoryTitle == null ? 0 : EditorStyles.wordWrappedMiniLabel.CalcHeight(categoryTitle, resultWidth);
            float listTop = 87f + (categoryTitle == null ? 0 : titleHeight + 3f);
            float split = DrawDivider(dividerId, width, height, listTop);
            DrawSearch(width);
            if (compact)
            {
                Rect popup = new Rect(Margin, 51, Mathf.Min(width * .43f, 260), RowHeight);
                int chosen = EditorGUI.Popup(popup, _categories.IndexOf(category), _categoryOptions);
                if (_categories[chosen] != category) ChangeFilter(_categories[chosen], search);
            }
            else DrawCategories(new Rect(Margin, 52, sidebar - Margin, split - 58));

            float labelLeft = compact ? Margin + Mathf.Min(width * .43f, 260) + Margin : left;
            GUI.Label(new Rect(labelLeft, 51, width - labelLeft - Margin, RowHeight),
                new GUIContent($"{category} · 문구 {_matchCount:N0}개", GameTextRules.CategoryTitle(category)), EditorStyles.boldLabel);
            if (categoryTitle != null)
                GUI.Label(new Rect(left, 87f, resultWidth, titleHeight), categoryTitle, EditorStyles.wordWrappedMiniLabel);
            // 보이는 행 수가 달라져도 본문 입력칸과 목록 탐색의 키보드 포커스를 유지합니다.
            int listControl = GUIUtility.GetControlID(FocusType.Keyboard);
            float detailTop = split + DividerHeight;
            if (height > detailTop + Margin)
                DrawDetails(new Rect(Margin, detailTop, width - 2 * Margin, height - detailTop - Margin), compact);
            DrawResults(new Rect(left, listTop, resultWidth, split - listTop), listControl);
        }

        private float DrawDivider(int id, float width, float height, float listTop)
        {
            // 목록의 묶음 제목과 첫 문구(0건이면 복구 버튼), 아래의 고정 동작 버튼을 남깁니다.
            float min = listTop + 2f * RowHeight;
            float max = Mathf.Max(min, height - DividerHeight - Margin - MinDetailsHeight);
            float y = Mathf.Clamp(height * _listRatio, min, max);
            var handle = new Rect(0, y, width, DividerHeight);
            EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeVertical, id);

            Event e = Event.current;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when e.button == 0 && handle.Contains(e.mousePosition):
                    _grabOffset = e.mousePosition.y - y;
                    GUIUtility.hotControl = id;
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    y = Mathf.Clamp(e.mousePosition.y - _grabOffset, min, max);
                    _listRatio = y / height;
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when e.button == 0 && GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    EditorPrefs.SetFloat(ListRatioKey, _listRatio);
                    e.Use();
                    Repaint();
                    break;
                case EventType.Ignore when e.rawType == EventType.Ignore && GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    break;
                case EventType.Repaint:
                    Color ink = EditorGUIUtility.isProSkin ? Color.white : Color.black;
                    float center = handle.center.y;
                    EditorGUI.DrawRect(new Rect(0, center, width, 1f), new Color(ink.r, ink.g, ink.b, .26f));
                    EditorGUI.DrawRect(new Rect(handle.center.x - 20f, center - 1f, 40f, 4f), new Color(ink.r, ink.g, ink.b, .60f));
                    GUI.Label(handle, DividerHint, GUIStyle.none);
                    break;
            }
            return y;
        }

        private void DrawSearch(float width)
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.F && (e.control || e.command))
            {
                _focusSearch = true;
                e.Use();
            }
            GUI.Label(new Rect(Margin, 7, 42, RowHeight), "검색", EditorStyles.boldLabel);
            var input = new Rect(50, 8, width - 200, RowHeight);
            GUI.SetNextControlName(SearchControl);
            string next = EditorGUI.TextField(input, search);
            if (_focusSearch)
            {
                EditorGUI.FocusTextInControl(SearchControl);
                _focusSearch = false;
            }
            if (next != search) ChangeFilter(category, next);
            if (string.IsNullOrEmpty(search) && GUI.GetNameOfFocusedControl() != SearchControl)
                GUI.Label(new Rect(input.x + 6, input.y, input.width - 8, RowHeight), "출혈 / Bleeding / description", EditorStyles.centeredGreyMiniLabel);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(search)))
            {
                if (GUI.Button(new Rect(input.xMax + 4, 8, 52, RowHeight), "지우기"))
                {
                    ChangeFilter(category, "");
                    _focusSearch = true;
                }
            }
            if (GUI.Button(new Rect(width - 86, 8, 78, RowHeight), "새로 고침"))
            {
                RefreshCatalog();
                GUIUtility.ExitGUI();
            }
        }

        private void DrawCategories(Rect area)
        {
            float contentWidth = area.width - 16;
            var content = new Rect(0, 0, contentWidth, _categories.Count * RowHeight);
            _categoryScroll = GUI.BeginScrollView(area, _categoryScroll, content);
            for (int i = 0; i < _categories.Count; i++)
            {
                string name = _categories[i];
                var rect = new Rect(0, i * RowHeight, contentWidth, RowHeight - 1);
                var caption = new GUIContent(_categoryOptions[i], GameTextRules.CategoryTitle(name));
                if (GUI.Toggle(rect, name == category, caption, EditorStyles.miniButton) && name != category)
                    ChangeFilter(name, search);
            }
            GUI.EndScrollView();
        }

        private void DrawResults(Rect area, int listControl)
        {
            if (_matchCount == 0)
            {
                GUI.Label(new Rect(area.x, area.y, area.width, 28), "이 범위에서 찾은 문구가 없습니다.");
                if (category != All || !string.IsNullOrEmpty(search))
                {
                    bool scoped = category != All;
                    if (GUI.Button(new Rect(area.x, area.y + 32, 148, RowHeight), scoped ? "전체에서 찾기" : "검색어 지우기"))
                        ChangeFilter(All, scoped ? search : "");
                }
                return;
            }

            float contentWidth = area.width - 16;
            var content = new Rect(0, 0, contentWidth, _lines.Count * RowHeight);
            _resultScroll = GUI.BeginScrollView(area, _resultScroll, content);
            int start = Mathf.Max(0, Mathf.FloorToInt(_resultScroll.y / RowHeight));
            int end = Mathf.Min(_lines.Count, start + Mathf.CeilToInt(area.height / RowHeight) + 1);
            for (int i = start; i < end; i++)
            {
                ResultLine line = _lines[i];
                var rect = new Rect(0, i * RowHeight, contentWidth, RowHeight - 1);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    if (WaitForComposition())
                    {
                        GUI.EndScrollView();
                        GUIUtility.ExitGUI();
                    }
                    GUIUtility.keyboardControl = listControl;
                    EditorGUIUtility.editingTextField = false;
                    if (line.Header)
                    {
                        if (!_collapsed.Add(line.Row.Asset)) _collapsed.Remove(line.Row.Asset);
                        RebuildResults();
                    }
                    else RequestSelection(line.Row);
                    GUI.EndScrollView();
                    GUIUtility.ExitGUI();
                }
                if (Event.current.type == EventType.Repaint) DrawLine(rect, line);
            }
            GUI.EndScrollView();
            if (GUIUtility.keyboardControl == listControl) NavigateResults(area.height);
        }

        private void DrawLine(Rect rect, ResultLine line)
        {
            bool selected = !line.Header && _selection == line.Row;
            if (line.Header) EditorGUI.DrawRect(rect, new Color(.5f, .5f, .5f, .14f));
            else if (selected)
            {
                EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(.17f, .34f, .48f) : new Color(.72f, .84f, .93f));
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), new Color(.19f, .60f, .85f));
            }
            string marker = line.Header ? (_collapsed.Contains(line.Row.Asset) ? "▶" : "▼") : (selected ? "●" : "");
            GUI.Label(new Rect(4, rect.y, 19, rect.height), marker, EditorStyles.centeredGreyMiniLabel);
            float titleWidth = Mathf.Clamp(rect.width * .34f, 110, 285);
            string title = line.Header ? line.Row.DisplayName : line.Row.Label;
            if (!line.Header)
            {
                var queued = drafts.Find(item => item.Asset == line.Row.Asset && item.Edit.Path == line.Row.Path);
                if (queued != null) title = (string.IsNullOrEmpty(queued.Error) ? "수정 · " : "오류 · ") + title;
            }
            GUI.Label(new Rect(24, rect.y, titleWidth - 25, rect.height), title, line.Header ? EditorStyles.boldLabel : EditorStyles.label);
            GUI.Label(new Rect(titleWidth, rect.y, rect.width - titleWidth - 4, rect.height),
                line.Text.Length == 0 ? "(빈 문구)" : line.Text, line.Header ? EditorStyles.miniLabel : EditorStyles.label);
        }

        private void NavigateResults(float height)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
            if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && _selection != null)
            {
                FocusDraft();
                e.Use();
                GUIUtility.ExitGUI();
            }
            if (e.keyCode != KeyCode.UpArrow && e.keyCode != KeyCode.DownArrow) return;
            int step = e.keyCode == KeyCode.DownArrow ? 1 : -1;
            int current = _lines.FindIndex(line => !line.Header && line.Row == _selection);
            if (current < 0 && step < 0) current = _lines.Count;
            for (int i = current + step; i >= 0 && i < _lines.Count; i += step)
            {
                if (_lines[i].Header) continue;
                if (RequestSelection(_lines[i].Row))
                    _resultScroll.y = Mathf.Clamp(_resultScroll.y, Mathf.Max(0, (i + 1) * RowHeight - height), i * RowHeight);
                break;
            }
            e.Use();
            Repaint();
            GUIUtility.ExitGUI();
        }

        private void DrawDetails(Rect area, bool compact)
        {
            if (_selection == null && !HasDraft)
            {
                GUI.Label(area, string.IsNullOrEmpty(_notice) ? "목록에서 수정할 문구를 선택하세요." : _notice, EditorStyles.centeredGreyMiniLabel);
                return;
            }
            GUILayout.BeginArea(area);
            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            float width = Mathf.Max(100, area.width - 20);
            EditorGUILayout.LabelField(_selectionTitle, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField($"{(_active?.AssetName ?? (selectedAsset != null ? selectedAsset.name : "대상 없음"))} · {selectedPath}", EditorStyles.wordWrappedMiniLabel);
            if (compact)
            {
                DrawDraft(width);
                _preview.Draw(width, true);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    float previewWidth = Mathf.Floor(width * .53f);
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(previewWidth)))
                        _preview.Draw(previewWidth, false);
                    GUILayout.Space(Margin);
                    using (new EditorGUILayout.VerticalScope())
                        DrawDraft(width - previewWidth - Margin);
                }
            }
            EditorGUILayout.EndScrollView();
            DrawEditActions();
            GUILayout.EndArea();
        }
    }
}
