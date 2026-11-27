using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    public sealed partial class CombatLayoutWindow
    {
        private static readonly SoDefinitionChapter?[] SoPaletteGroups =
        {
            SoDefinitionChapter.Chapter1, SoDefinitionChapter.Chapter2, SoDefinitionChapter.Shared,
            null, SoDefinitionChapter.Unassigned
        };
        private static readonly GUIContent SoClassifyButton = new GUIContent("분류", "이 정의를 어느 챕터에 표시할지 지정합니다. 팀과 공유하는 설정입니다.");
        private static readonly GUILayoutOption SoClassifyWidth = GUILayout.Width(44);
        [NonSerialized] private int _soPaletteChapterOverride = -1;
        private readonly HashSet<string> _soPlacedDefinitions = new HashSet<string>();
        [NonSerialized] private CombatStageSoDocument _soPlacedDocument;
        [NonSerialized] private long _soPlacedRevision = -1;

        private int SoOpenPaletteChapter => soDocument != null && (soDocument.mapKey == 1 || soDocument.mapKey == 2) ? soDocument.mapKey : 0;
        private int SoPaletteBrowseChapter => _soPaletteChapterOverride < 0 ? SoOpenPaletteChapter : _soPaletteChapterOverride;

        private void DrawSoPaletteChapterPicker()
        {
            if (CombatStageSoPaletteChapters.ReadError != null)
                EditorGUILayout.HelpBox(CombatStageSoPaletteChapters.ReadError, MessageType.Warning);
            GUILayout.Label("표시할 챕터", EditorStyles.miniLabel);
            int chapter = DrawSoChapterTabs(SoPaletteBrowseChapter);
            if (chapter == SoPaletteBrowseChapter) return;
            _soPaletteChapterOverride = chapter == SoOpenPaletteChapter ? -1 : chapter;
            soSidebarScroll = soDetailsScroll = Vector2.zero;
            GUI.FocusControl(null);
            Repaint();
            GUIUtility.ExitGUI();
        }

        private void RefreshSoPlacedDefinitions()
        {
            if (ReferenceEquals(_soPlacedDocument, soDocument) && _soPlacedRevision == soRevision) return;
            _soPlacedDocument = soDocument;
            _soPlacedRevision = soRevision;
            _soPlacedDefinitions.Clear();
            if (soDocument == null || !soDocument.IsOpen) return;
            _soPlacedDefinitions.Add(soDocument.headquartersGuid);
            AddSoPlacedDefinitions(soDocument.enemyUnits);
            AddSoPlacedDefinitions(soDocument.structures);
            AddSoPlacedDefinitions(soDocument.obstacles);
            AddSoPlacedDefinitions(soDocument.terrains);
            AddSoPlacedDefinitions(soDocument.objects);
        }

        private void AddSoPlacedDefinitions(IEnumerable<object> rows)
        {
            if (rows == null) return;
            foreach (var row in rows) _soPlacedDefinitions.Add(soDocument.DefinitionOf(row));
        }

        // null 그룹은 현재 챕터의 작업본에서 실제로 사용한 타 챕터 정의입니다.
        private bool SoPaletteInGroup(SoDefinitionChapter chapter, string guid, SoDefinitionChapter? group)
        {
            if (chapter == SoDefinitionChapter.Shared || chapter == SoDefinitionChapter.Unassigned) return group == chapter;
            int browse = SoPaletteBrowseChapter;
            int itemChapter = chapter == SoDefinitionChapter.Chapter1 ? 1 : 2;
            if (browse == 0 || browse == itemChapter) return group == chapter;
            return group == null && browse == SoOpenPaletteChapter && _soPlacedDefinitions.Contains(guid);
        }

        private static string SoPaletteGroupTitle(SoDefinitionChapter? group) => group switch
        {
            SoDefinitionChapter.Chapter1 => "1챕터",
            SoDefinitionChapter.Chapter2 => "2챕터",
            SoDefinitionChapter.Shared => "공용",
            SoDefinitionChapter.Unassigned => "미분류",
            _ => "다른 챕터 · 이 맵에서 사용 중"
        };

        private static string SoEnemyChapterTheme(SoDefinitionChapter? chapter) => chapter switch
        {
            SoDefinitionChapter.Chapter1 => "해골",
            SoDefinitionChapter.Chapter2 => "악마",
            _ => null
        };

        private string DrawSoDefinitionGroups(CombatStageSoChoices choices, SoTool? tool, string brush)
        {
            RefreshSoPlacedDefinitions();
            int shown = 0;
            string picked = null;
            bool enemyList = tool == SoTool.EnemyUnit;
            string themeQuery = enemyList ? _soPaletteSearch.Trim() : null;
            foreach (var group in SoPaletteGroups)
            {
                bool started = false;
                for (int i = 0; i < choices.Count; i++)
                {
                    string guid = choices.Guids[i];
                    var chapter = choices.ChapterAt(i);
                    if (!SoPaletteInGroup(chapter, guid, group)) continue;
                    string theme = enemyList ? SoEnemyChapterTheme(chapter) : null;
                    bool matchesTheme = theme != null && theme == themeQuery;
                    if (!matchesTheme && !SoPaletteMatches(choices.Labels[i + 1])) continue;
                    if (!started)
                    {
                        string title = SoPaletteGroupTitle(group);
                        if (theme != null)
                        {
                            title = $"{SoPaletteGroupTitle(chapter)} · {theme}";
                            if (!group.HasValue) title += " · 이 맵에서 사용 중";
                        }
                        GUILayout.Label(title, group.HasValue ? EditorStyles.boldLabel : EditorStyles.wordWrappedLabel);
                        started = true;
                    }
                    if (DrawSoDefinitionRow(choices, i, tool, brush, group == SoDefinitionChapter.Unassigned)) picked = guid;
                    shown++;
                }
            }
            DrawSoPaletteResults(shown, choices.Count);
            GUILayout.Space(4);
            return picked;
        }

        private bool DrawSoDefinitionRow(CombatStageSoChoices choices, int index, SoTool? tool, string brush, bool unassigned)
        {
            string guid = choices.Guids[index];
            string name = choices.Labels[index + 1];
            using (new EditorGUILayout.HorizontalScope())
            {
                bool picked = false;
                Rect rect;
                if (tool.HasValue)
                {
                    GUIStyle style = _soStartPlacement == null && soTool == tool.Value && guid == brush
                        ? CombatStageSoTheme.SelectedCompactButton : CombatStageSoTheme.CompactButton;
                    rect = GUILayoutUtility.GetRect(GUIContent.none, style, SoPaletteRowWidth);
                    _soPaletteLabel.text = name;
                    _soPaletteLabel.tooltip = name;
                    if (style.CalcSize(_soPaletteLabel).x > rect.width) _soPaletteLabel.text = choices.CellName(guid) ?? name;
                    HandleSoChapterContextClick(rect, guid);
                    if (GUI.enabled) HandleSoPaletteDrag(rect, tool.Value, guid, name);
                    picked = GUI.Button(rect, _soPaletteLabel, style);
                }
                else
                {
                    GUILayout.Label(name, EditorStyles.wordWrappedLabel, SoPaletteRowWidth);
                    rect = GUILayoutUtility.GetLastRect();
                    HandleSoChapterContextClick(rect, guid);
                }
                if (unassigned && GUILayout.Button(SoClassifyButton, CombatStageSoTheme.CompactButton, SoClassifyWidth))
                    OpenSoDefinitionChapterMenu(guid);
                return picked;
            }
        }

        private void HandleSoChapterContextClick(Rect rect, string guid)
        {
            Event e = Event.current;
            if (!GUI.enabled || e.type != EventType.ContextClick || !rect.Contains(e.mousePosition)) return;
            e.Use();
            OpenSoDefinitionChapterMenu(guid);
        }

        private void OpenSoDefinitionChapterMenu(string guid)
        {
            if (!CombatStageSoPaletteChapters.Reload())
            {
                SetSoNotice(CombatStageSoPaletteChapters.ReadError, MessageType.Error);
                Repaint();
                GUIUtility.ExitGUI();
            }
            var menu = new GenericMenu();
            menu.AddDisabledItem(new GUIContent("팀 공유 · 정의 분류"));
            var explicitChapter = CombatStageSoPaletteChapters.ExplicitChapter(guid);
            foreach (var group in SoPaletteGroups)
            {
                if (!group.HasValue || group == SoDefinitionChapter.Unassigned) continue;
                var chapter = group.Value;
                menu.AddItem(new GUIContent(SoPaletteGroupTitle(chapter)), explicitChapter == chapter, () => SetSoDefinitionChapter(guid, explicitChapter, chapter));
            }
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("기본 분류로"), explicitChapter == SoDefinitionChapter.Unassigned, () => SetSoDefinitionChapter(guid, explicitChapter, SoDefinitionChapter.Unassigned));
            menu.ShowAsContext();
            GUIUtility.ExitGUI();
        }

        private void SetSoDefinitionChapter(string guid, SoDefinitionChapter previous, SoDefinitionChapter chapter)
        {
            try
            {
                CombatStageSoPaletteChapters.SetOverride(guid, previous, chapter);
                string target = chapter == SoDefinitionChapter.Unassigned ? "기본 분류" : SoPaletteGroupTitle(chapter);
                SetSoNotice($"{soCatalog?.CellName(guid)} · 팀 분류를 적용했습니다 ({target}).");
            }
            catch (Exception exception)
            {
                SetSoNotice(exception.Message, MessageType.Error);
            }
            Repaint();
        }
    }
}
