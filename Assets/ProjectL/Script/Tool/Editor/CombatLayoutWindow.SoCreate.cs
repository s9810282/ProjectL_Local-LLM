using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Tool.Editor
{
    // 생성 폼은 저장된 원본 틀을 읽습니다. 열린 편집 작업본과 목록 필터는 생성 대상과 별도로 관리합니다.
    public sealed partial class CombatLayoutWindow
    {
        private bool _soPickedCreateTemplate;
        private int? _soCreateTargetMapKey;
        private CombatStageSoCatalog _soCreateCatalog;
        private string[] _soCreateTemplateLabels, _soCreateChapterLabels;
        private int[] _soCreateChapterKeys;

        private CombatStageSoEntry _soPreviewTemplate;
        private int _soPreviewChapter, _soSuggestedKey;
        private string _soTemplateSummary, _soTemplateProblem;

        private void ResetSoCreateChapterSelection()
        {
            _soPickedCreateTemplate = false;
            _soCreateTargetMapKey = null;
            soNewKey = 0;
        }

        private CombatStageSoEntry SoCreationTemplate()
        {
            if (_soChapterFilter == 0) return SoTemplate();
            var stages = soCatalog.Stages;
            var picked = stages.Find(stage => stage.RootGuid == soTemplateGuid);
            if (picked != null && (_soPickedCreateTemplate || picked.MapKey == _soChapterFilter)) return picked;
            return stages.Find(stage => stage.MapKey == _soChapterFilter && stage.RootGuid == soDocument.rootGuid)
                ?? stages.Find(stage => stage.MapKey == _soChapterFilter && stage.Registered && stage.MapRole == "Regular")
                ?? stages.Find(stage => stage.MapKey == _soChapterFilter);
        }

        private void PrepareSoCreateChoices()
        {
            if (_soCreateCatalog == soCatalog) return;
            _soCreateCatalog = soCatalog;
            _soCreateTemplateLabels = soCatalog.Stages.Select(stage =>
                $"{SoChapterLabel(stage.MapKey)} · {stage.Root.name} ({stage.StageKey})").ToArray();
            _soCreateChapterKeys = new[] { 1, 2 }.Concat(soCatalog.Stages.Select(stage => stage.MapKey))
                .Concat(soCatalog.MapRules.Select(map => map.MapKey)).Where(key => key > 0).Distinct().OrderBy(key => key).ToArray();
            _soCreateChapterLabels = _soCreateChapterKeys.Select(SoChapterLabel).ToArray();
            _soPreviewTemplate = null;
        }

        private void DrawSoCreate()
        {
            if (soCatalog.Stages.Count == 0)
            {
                EditorGUILayout.HelpBox("틀로 쓸 전투 스테이지가 없습니다. 목록을 새로고침해 주세요.", MessageType.Info);
                return;
            }

            PrepareSoCreateChoices();
            var template = SoCreationTemplate();
            int index = soCatalog.Stages.IndexOf(template);
            int next = EditorGUILayout.Popup("저장된 원본 틀", index, _soCreateTemplateLabels);
            if (next >= 0 && next != index)
            {
                template = soCatalog.Stages[next];
                soTemplateGuid = template.RootGuid;
                _soPickedCreateTemplate = true;
                soNewKey = 0;
            }
            if (template == null)
            {
                EditorGUILayout.HelpBox($"{SoChapterLabel(_soChapterFilter)}에 원본 틀이 없습니다. 위에서 다른 챕터의 틀을 선택할 수 있습니다.", MessageType.Info);
                return;
            }

            int target = _soCreateTargetMapKey ?? (_soChapterFilter == 0 ? template.MapKey : _soChapterFilter);
            int selected = EditorGUILayout.IntPopup("새 스테이지의 챕터", target, _soCreateChapterLabels, _soCreateChapterKeys);
            if (selected != target)
            {
                target = selected;
                _soCreateTargetMapKey = target;
            }
            if (_soPreviewTemplate != template || _soPreviewChapter != target)
            {
                RefreshSoCreatePreview(template, target);
            }

            EditorGUILayout.LabelField($"원본 {SoChapterLabel(template.MapKey)} → 생성 대상 {SoChapterLabel(target)}", EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(_soTemplateSummary))
                EditorGUILayout.LabelField(_soTemplateSummary, EditorStyles.wordWrappedMiniLabel);
            if (!string.IsNullOrEmpty(_soTemplateProblem)) EditorGUILayout.HelpBox(_soTemplateProblem, MessageType.Warning);

            soNewName = EditorGUILayout.TextField("이름", soNewName);
            using (new EditorGUILayout.HorizontalScope())
            {
                int shownKey = soNewKey > 0 ? soNewKey : _soSuggestedKey;
                int enteredKey = EditorGUILayout.IntField("스테이지 키", shownKey);
                if (enteredKey != shownKey) soNewKey = enteredKey;
                if (GUILayout.Button("제안", CombatStageSoTheme.CompactButton, GUILayout.Width(40))) soNewKey = 0;
            }

            string fileName = string.IsNullOrWhiteSpace(soNewName) ? "<이름>" : soNewName.Trim();
            EditorGUILayout.LabelField($"만들 파일: Stage_{fileName} · Combat_{fileName} · StageViewProp_{fileName}", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField("배치를 비우면 적·구조물·지형·아군 지정 구역 등 위의 배치 목록을 지우고 레일을 끕니다. " +
                "낙석·하붑과 2챕터 기믹의 설정·시작 칸은 두 방식 모두 이어받습니다. 새 스테이지의 표 등록은 별도입니다.", EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUI.DisabledScope(!string.IsNullOrEmpty(_soTemplateProblem)))
            {
                if (GUILayout.Button("배치 비우고 만들기", CombatStageSoTheme.PrimaryButton)) { CreateSoStage(template, target, false); GUIUtility.ExitGUI(); }
                if (GUILayout.Button("배치까지 복제", CombatStageSoTheme.PrimaryButton)) { CreateSoStage(template, target, true); GUIUtility.ExitGUI(); }
            }
        }

        private void RefreshSoCreatePreview(CombatStageSoEntry template, int targetMapKey)
        {
            _soPreviewTemplate = template;
            _soPreviewChapter = targetMapKey;
            var keySource = template.MapKey == targetMapKey ? template : soCatalog.Stages.Find(stage =>
                stage.MapKey == targetMapKey && stage.Registered && stage.MapRole == "Regular") ?? template;
            _soSuggestedKey = CombatStageSoCreation.ProposeStageKey(keySource.StageKey, new HashSet<int>(soCatalog.StageCreationKeys));
            _soTemplateSummary = null;
            var views = soCatalog.ViewsFor(template.StageKey);
            if (views.Count != 1)
            {
                _soTemplateProblem = views.Count == 0 ? "틀에 짝 View가 없습니다. 다른 틀을 고르거나 짝 View를 만든 뒤 목록을 새로고침하세요."
                    : $"틀 스테이지 키 {template.StageKey}의 View가 {views.Count}개입니다. 하나만 남긴 뒤 목록을 새로고침하세요.";
                return;
            }
            try
            {
                _soTemplateSummary = CombatStageSoAssets.DescribeTemplate(template.Root, views[0], targetMapKey, out _soTemplateProblem);
            }
            catch (Exception exception)
            {
                _soTemplateProblem = $"저장된 틀을 읽지 못했습니다. 다른 틀을 고르거나 목록을 새로고침하세요.\n{exception.Message}";
            }
        }

        private void CreateSoStage(CombatStageSoEntry template, int targetMapKey, bool copyPlacements)
        {
            PrepareSoDraftProtection();
            if (!SoDraftEditable) return;
            string nameError = CombatStageSoCreation.NameError(soNewName);
            if (nameError != null) { SetSoNotice(nameError, MessageType.Warning); return; }

            int key = soNewKey > 0 ? soNewKey : _soSuggestedKey;
            // Inspector에서 틀·짝 View·키가 바뀔 수 있습니다. 표시 카탈로그와 열린 작업은 유지하고 클릭 시점의 에셋을 확인합니다.
            CombatStageSoEntry source;
            Object view;
            HashSet<int> usedKeys;
            string summary;
            try
            {
                var rootKeys = new Dictionary<string, int>();
                source = CombatStageSoAssets.FindStages(soCatalog.RegisteredRoots, rootKeys).Find(stage => stage.RootGuid == template.RootGuid);
                var viewsByKey = CombatStageSoAssets.ViewsByStageKey();
                var previewViews = soCatalog.ViewsFor(template.StageKey);
                if (source == null || source.Combat != template.Combat || source.StageKey != template.StageKey || source.MapKey != template.MapKey
                    || !viewsByKey.TryGetValue(template.StageKey, out var viewCandidates) || viewCandidates.Count != 1
                    || previewViews.Count != 1 || viewCandidates[0] != previewViews[0])
                {
                    SetSoNotice("원본 틀의 챕터·키·전투 데이터 또는 짝 View가 달라졌습니다. 목록을 새로고침해 틀을 다시 확인하세요.", MessageType.Warning);
                    return;
                }
                usedKeys = new HashSet<int>(rootKeys.Values);
                usedKeys.UnionWith(viewsByKey.Keys);
                if (usedKeys.Contains(key))
                {
                    SetSoNotice($"스테이지 키 {key}는 이미 사용 중입니다. 다른 키를 입력하거나 목록을 새로고침해 새 키를 제안받으세요.", MessageType.Warning);
                    return;
                }
                view = viewCandidates[0];
                summary = CombatStageSoAssets.DescribeTemplate(source.Root, view, targetMapKey, out string problem);
                if (problem != null) { SetSoNotice(problem, MessageType.Error); return; }
            }
            catch (Exception exception)
            {
                SetSoNotice("현재 원본 틀을 확인하지 못했습니다. 목록을 새로고침하세요.\n" + exception.Message, MessageType.Error);
                return;
            }
            if (source.MapKey != targetMapKey || _soTemplateSummary != summary)
            {
                string action = copyPlacements ? "배치까지 복제" : "배치 비우고 만들기";
                string detail = $"{source.Root.name} ({SoChapterLabel(source.MapKey)}) → {soNewName.Trim()} ({SoChapterLabel(targetMapKey)}, 키 {key})\n\n{summary}\n\n미등록 스테이지로 만듭니다.";
                if (!EditorUtility.DisplayDialog(action, detail, action, "취소")) return;
            }
            if (!AllowSoReplace() || !SoDraftEditable) return;
            CancelSoGimmickShapes();
            var problems = new List<string>();
            Object root;
            try
            {
                root = CombatStageSoCreation.Create(source.Root, source.Combat, view, soNewName, key, copyPlacements, usedKeys, problems, targetMapKey);
            }
            catch (Exception exception)
            {
                SetSoNotice("새 스테이지를 만들지 못했습니다.\n" + exception.Message, MessageType.Error);
                return;
            }
            if (root == null)
            {
                SetSoNotice("새 스테이지를 만들지 못했습니다:\n" + string.Join("\n", problems), MessageType.Error);
                return;
            }
            soNewName = ""; soNewKey = 0;
            RefreshSoCatalog();
            var entry = soCatalog?.Stages.Find(stage => stage.Root == root);
            if (entry == null)
            {
                SetSoNotice($"미등록 스테이지 {root.name}을 만들었지만 목록에서 열지 못했습니다. 목록을 새로고침하세요.", MessageType.Warning);
                return;
            }
            OpenSoStage(entry, true);
            if (soDocument.rootGuid == entry.RootGuid)
                SetSoNotice($"새 스테이지를 만들었습니다(표 미등록): {SoChapterLabel(targetMapKey)} · {root.name}");
        }
    }
}
