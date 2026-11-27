using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    public sealed partial class CombatLayoutWindow
    {
        // 같은 항목을 추천, 배치 도구, 설정 이동에 사용합니다. 사용 여부는 현재 작업본을 읽습니다.
        private sealed class SoGimmickEntry
        {
            public readonly string Name, ActionLabel, DragKey;
            public readonly SoEditorIcon Icon;
            public readonly SoTool? Tool;
            private readonly SoDefinitionChapter _chapter;
            private readonly int _terrainIndex;
            private readonly Func<CombatStageSoDocument, bool> _settingUsed;

            public SoGimmickEntry(string name, SoEditorIcon icon, SoDefinitionChapter chapter, SoTool? tool, string actionLabel,
                Func<CombatStageSoDocument, bool> isUsed, string dragKey = null)
            {
                Name = name; Icon = icon; _chapter = chapter; Tool = tool; ActionLabel = actionLabel; _settingUsed = isUsed;
                DragKey = dragKey;
            }

            public SoGimmickEntry(CombatStageSoChoices terrains, int index, string name)
            {
                _terrainIndex = index;
                Name = name; Icon = SoEditorIcon.Tornado; Tool = SoTool.Terrain;
                ActionLabel = name + " 놓기";
                DragKey = terrains.Guids[index];
            }

            public SoDefinitionChapter ChapterOf(CombatStageSoChoices terrains) =>
                Tool == SoTool.Terrain ? terrains.ChapterAt(_terrainIndex) : _chapter;

            public bool IsUsed(CombatLayoutWindow window) => Tool == SoTool.Terrain
                ? window._soPlacedDefinitions.Contains(DragKey) : _settingUsed(window.soDocument);
        }

        private static readonly SoGimmickEntry SoRailEntry = new("레일", SoEditorIcon.Rail, SoDefinitionChapter.Chapter1, SoTool.Rail, "레일 선로 칠하기", doc => doc.railwayEnabled);
        private static readonly SoGimmickEntry SoRockfallEntry = new("낙석", SoEditorIcon.Rockfall, SoDefinitionChapter.Chapter1, SoTool.Rockfall, "낙석 켜기", doc => doc.rockfall.enabled, SoRockfallPaletteKey);
        private static readonly SoGimmickEntry SoHaboobEntry = new("하붑", SoEditorIcon.Haboob, SoDefinitionChapter.Chapter1, SoTool.HaboobStart, "하붑 시작 위치", doc => doc.haboob.enabled, SoHaboobPaletteKey);
        private static readonly SoGimmickEntry SoMeteorEntry = new("메테오", SoEditorIcon.Meteor, SoDefinitionChapter.Chapter2, null, "메테오 설정", doc => doc.meteor.enabled);
        private static readonly SoGimmickEntry SoLavaChainEntry = new("용암 사슬", SoEditorIcon.LavaChain, SoDefinitionChapter.Chapter2, null, "용암 사슬 시작 칸", doc => doc.lavaChain.enabled);
        private static readonly SoGimmickEntry SoLavaEruptionEntry = new("용암 분출", SoEditorIcon.LavaEruption, SoDefinitionChapter.Chapter2, null, "용암 분출 설정", doc => doc.lavaEruption.enabled);
        private static readonly SoGimmickEntry SoWhiteFlameEntry = new("백염", SoEditorIcon.WhiteFlame, SoDefinitionChapter.Chapter2, null, "백염 시작 위치", doc => doc.whiteFlame.enabled);
        private static readonly SoGimmickEntry SoPlatformEntry = new("이동 플랫폼", SoEditorIcon.Platform, SoDefinitionChapter.Shared, SoTool.Platform, "이동 플랫폼 놓기", doc => doc.platforms?.Count > 0, SoPlatformPaletteKey);
        private static readonly SoGimmickEntry[] SoSettingsGimmicks =
        {
            SoRailEntry, SoRockfallEntry, SoHaboobEntry, SoMeteorEntry, SoLavaChainEntry, SoLavaEruptionEntry, SoWhiteFlameEntry, SoPlatformEntry
        };
        private readonly List<SoGimmickEntry> _soGimmickEntries = new List<SoGimmickEntry>();

        // 카탈로그를 갱신할 때 실제 지형 종류를 한 번 읽습니다. 다시 그릴 때는 에셋을 열지 않습니다.
        private void RefreshSoGimmickEntries(CombatStageSoChoices terrains)
        {
            _soGimmickEntries.Clear();
            _soGimmickEntries.AddRange(SoSettingsGimmicks);
            var tornadoRows = new List<int>();
            for (int i = 0; i < terrains.Count; i++)
                if (CombatStageSoAssets.IsTornado(terrains.Guids[i])) tornadoRows.Add(i);
            foreach (int i in tornadoRows)
            {
                string name = tornadoRows.Count == 1 ? "토네이도" : terrains.Labels[i + 1];
                _soGimmickEntries.Add(new SoGimmickEntry(terrains, i, name));
            }
        }

        private void DrawSoGimmickLibrary()
        {
            DrawSoPaletteChapterPicker();
            DrawSoGimmickGroups(compact: false);
            GUILayout.Space(6);
            if (GUILayout.Button("지형 정의 목록", CombatStageSoTheme.Button)) OpenSoTerrainPalette();
            if (GUILayout.Button("무작위 지형", CombatStageSoTheme.Button))
            {
                OpenSoInspector(SoInspectorSection.RandomTerrain);
                GUIUtility.ExitGUI();
            }
        }

        // 현재 사용 중인 항목은 열린 작업본에서, 추가할 항목은 두 패널이 공유하는 챕터 선택에서 읽습니다.
        private void DrawSoGimmickGroups(bool compact)
        {
            if (!soDocument.IsOpen) return;
            RefreshSoPlacedDefinitions();
            int active = 0;
            foreach (var entry in _soGimmickEntries)
                if (entry.IsUsed(this)) active++;

            EditorGUILayout.LabelField($"열린 맵에서 사용 중 · {active}종", EditorStyles.boldLabel);
            if (soDocument.platforms == null)
                EditorGUILayout.HelpBox("작업본에 이동 플랫폼 목록이 없어 플랫폼 사용 여부를 확인할 수 없습니다.", MessageType.Warning);
            foreach (var entry in _soGimmickEntries)
                if (entry.IsUsed(this)) DrawSoGimmickEntry(entry, true, compact);
            if (active == 0)
                EditorGUILayout.LabelField(soDocument.platforms != null ? "사용 중인 기믹이 없습니다." : "확인된 사용 기믹이 없습니다.", EditorStyles.wordWrappedMiniLabel);

            GUILayout.Space(6);
            int chapter = SoPaletteBrowseChapter;
            bool hasRecommendations = false;
            foreach (var group in SoPaletteGroups)
            {
                if (!group.HasValue || group == SoDefinitionChapter.Chapter1 && chapter == 2 ||
                    group == SoDefinitionChapter.Chapter2 && chapter == 1) continue;
                bool started = false;
                foreach (var entry in _soGimmickEntries)
                {
                    if (entry.ChapterOf(soCatalog.Terrains) != group || entry.IsUsed(this)) continue;
                    if (!started)
                    {
                        string suffix = group == SoDefinitionChapter.Shared || group == SoDefinitionChapter.Unassigned ? " 기믹" : " 추천";
                        EditorGUILayout.LabelField(SoPaletteGroupTitle(group) + suffix, EditorStyles.boldLabel);
                        started = true;
                        hasRecommendations = true;
                    }
                    DrawSoGimmickEntry(entry, false, compact);
                }
            }
            if (!hasRecommendations)
                EditorGUILayout.LabelField("이 범위의 기믹이 모두 사용 중입니다.", EditorStyles.wordWrappedMiniLabel);
        }

        private bool SoGimmickToolSelected(SoGimmickEntry entry) => _soStartPlacement == null &&
            entry.Tool == soTool && (entry.Tool != SoTool.Terrain || entry.DragKey == soTerrainBrush);

        private void DrawSoGimmickEntry(SoGimmickEntry entry, bool used, bool compact)
        {
            if (compact)
            {
                DrawSoGimmickPaletteEntry(entry);
                return;
            }
            using (var card = new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool selectedTool = SoGimmickToolSelected(entry);
                bool picking = _soStartPlacement != null && entry == (_soStartPlacement.WhiteFlame ? SoWhiteFlameEntry : SoLavaChainEntry);
                if (selectedTool || picking) CombatStageSoTheme.DrawOutline(card.rect, CombatStageSoTheme.Used);
                string title = entry.Name;
                if (entry.Tool == SoTool.Platform && used) title += $" · {soDocument.platforms.Count}개";
                if (entry.Tool == SoTool.Rail) title += $" · 선로 {soDocument.railCells.Count}칸";
                CombatStageSoTheme.DrawGimmickTitle(EditorGUILayout.GetControlRect(false, 28), entry.Icon, title, used);
                if (entry.Tool == SoTool.Platform && soDocument.platforms == null)
                {
                    EditorGUILayout.LabelField("플랫폼 목록을 읽을 수 없어 도구를 열 수 없습니다.", EditorStyles.wordWrappedMiniLabel);
                    return;
                }
                if (entry.Tool == SoTool.Terrain || entry == SoMeteorEntry || entry == SoLavaEruptionEntry)
                {
                    if (GUILayout.Button(entry.ActionLabel, CombatStageSoTheme.Button)) RunSoGimmickAction(entry);
                    return;
                }
                if (entry.Tool == SoTool.Rail && !used && soDocument.railCells.Count > 0)
                    EditorGUILayout.LabelField("선로가 있습니다. ‘세부 설정’에서 레일 사용을 켜세요.", EditorStyles.wordWrappedMiniLabel);
                if (soRightWidth < 270) DrawSoGimmickActions(entry, selectedTool, picking);
                else using (new EditorGUILayout.HorizontalScope()) DrawSoGimmickActions(entry, selectedTool, picking);
            }
        }

        private void DrawSoGimmickActions(SoGimmickEntry entry, bool selectedTool, bool picking)
        {
            if (entry.Tool.HasValue)
            {
                string label = selectedTool ? entry.ActionLabel + " (선택)" : entry.ActionLabel;
                if (GUILayout.Toggle(selectedTool, label, CombatStageSoTheme.Button) && !selectedTool)
                    RunSoGimmickAction(entry);
            }
            else if (GUILayout.Button(picking ? entry.ActionLabel + " 중" : entry.ActionLabel, CombatStageSoTheme.Button))
                RunSoGimmickAction(entry);
            if (GUILayout.Button("세부 설정", CombatStageSoTheme.Button)) OpenSoGimmickSettings(entry);
        }

        private void RunSoGimmickAction(SoGimmickEntry entry)
        {
            if (!soDocument.IsOpen || !SoDraftEditable) return;
            if (entry.Tool == SoTool.Terrain) soTerrainBrush = entry.DragKey;
            if (entry.Tool.HasValue) UseSoPlacementTool(entry.Tool.Value);
            else if (entry == SoLavaChainEntry || entry == SoWhiteFlameEntry) BeginSoStartPlacement(entry == SoWhiteFlameEntry);
            else OpenSoGimmickSettings(entry);
        }
    }
}
