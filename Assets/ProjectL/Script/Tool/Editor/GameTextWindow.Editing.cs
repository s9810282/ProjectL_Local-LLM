using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    internal sealed partial class GameTextWindow
    {
        private const string DraftControl = "GameTextDraft";
        private const double RefreshDelay = 0.5;
        // 새 입력 시스템에서도 IMGUI가 실제로 사용하는 조합 문자열을 읽습니다.
        private static readonly Func<string> ReadComposition = GetCompositionReader();

        [SerializeField] private List<GameTextDraft> drafts = new();
        [SerializeField] private string selectedGuid;
        private GameTextDraft _active;
        private string _selectionTitle;
        private bool _pendingAsset;
        private double _refreshAt;
        private double _checkAt;
        private string _conflict;
        private string _notice;
        private bool _noticeError;
        private bool _focusDraft;
        private bool _resetDraftInput;
        private bool _undoSaveFailed;
        private string _tokens;
        private GUIStyle _textStyle;
        private GUIStyle _applyStyle;

        private bool HasDraft => _active?.Modified == true;
        private static bool IsComposing => !string.IsNullOrEmpty(ReadComposition?.Invoke());

        private static Func<string> GetCompositionReader()
        {
            var getter = typeof(GUIUtility).GetProperty("compositionString",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
            return getter == null ? null : (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), getter);
        }

        private void EnableEditing()
        {
            Undo.undoRedoPerformed += QueueRefresh;
            Undo.undoRedoEvent += OnPendingUndo;
            EditorApplication.projectChanged += QueueRefresh;
            GameTextUndo.Completed += OnToolUndo;
            UpdateDirty();
        }

        private void DisableEditing()
        {
            Undo.undoRedoPerformed -= QueueRefresh;
            Undo.undoRedoEvent -= OnPendingUndo;
            EditorApplication.projectChanged -= QueueRefresh;
            GameTextUndo.Completed -= OnToolUndo;
        }

        private void QueueRefresh() => _refreshAt = EditorApplication.timeSinceStartup + RefreshDelay;

        private void OnToolUndo(ScriptableObject asset, string message, bool success)
        {
            if (asset != null && asset == selectedAsset)
                _undoSaveFailed = GameTextUndo.HasFailedSave(asset);
            if (asset == selectedAsset || !success)
                SetNotice(message, !success);
            QueueRefresh();
        }

        private void OnPendingUndo(in UndoRedoInfo info)
        {
            if (drafts.Count == 0 || !GameTextUndo.IsPendingUndo(in info)) return;
            foreach (var group in drafts.Where(item => item.Edit.PendingSave).GroupBy(item => item.Edit.AssetGuid))
            {
                var batch = group.ToList();
                if (!GameTextEdit.TryReleaseUndoneGroup(batch, info.undoGroup)) continue;
                foreach (var item in batch) item.Error = null;
                if (selectedGuid == group.Key) _pendingAsset = false;
                SetNotice($"{batch[0].AssetName}의 원본이 복원되었습니다. 원고는 [모두 적용]으로 다시 저장할 수 있습니다.");
                QueueRefresh();
                break;
            }
        }

        private void OnInspectorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_refreshAt > 0 && now >= _refreshAt)
            {
                RefreshCatalog();
                Repaint();
            }
            if (HasDraft && now >= _checkAt)
            {
                _checkAt = now + RefreshDelay;
                string previous = _conflict;
                CheckConflict();
                if (previous != _conflict) Repaint();
            }
        }

        private void UpdateDirty()
        {
            bool dirty = drafts.Count > 0;
            if (hasUnsavedChanges != dirty) hasUnsavedChanges = dirty;
            saveChangesMessage = $"미적용 문구 {drafts.Count}개가 있습니다. 각 SO를 검사한 뒤 저장할까요? 실패한 원고는 창에 남습니다.";
        }

        private void SetNotice(string text, bool error = false)
        {
            _notice = text;
            _noticeError = error;
            Repaint();
        }

        private void CheckConflict()
        {
            _conflict = HasDraft ? _active.Edit.Conflict() : null;
            if (_conflict == null && HasDraft && _selection == null && !_active.Edit.PendingSave)
                _conflict = "목록에서 원본 칸을 찾을 수 없습니다. 원고를 복사하거나 [되돌리기]로 정리하세요.";
        }

        private void RestoreSelection()
        {
            var previous = drafts.Find(d => d.Edit.AssetGuid == selectedGuid && d.Edit.Path == selectedPath);
            GameTextRow row = string.IsNullOrEmpty(selectedPath) ? null : _rows.Find(candidate => candidate.Path == selectedPath &&
                (candidate.Asset == selectedAsset || previous?.Edit.MatchesTarget(candidate) == true));
            if (row == null && previous == null && drafts.Count > 0)
            {
                previous = drafts[0];
                row = _rows.Find(candidate => previous.Edit.MatchesTarget(candidate));
            }
            Bind(row, previous, true);
        }

        private void Bind(GameTextRow row, GameTextDraft queued, bool keepSite)
        {
            string oldText = _active?.Text;
            string oldGuid = selectedGuid;
            string oldPath = selectedPath;
            _active = queued;
            _selection = row;
            _conflict = null;
            if (row != null && queued == null)
            {
                try { _active = new GameTextDraft(row); }
                catch (Exception ex) { SetNotice(ex.Message, true); }
            }
            selectedAsset = row?.Asset ?? queued?.Asset;
            selectedPath = _active?.Edit.Path ?? row?.Path;
            selectedGuid = _active?.Edit.AssetGuid;
            _selectionTitle = _active?.Label ?? row?.Label;
            _undoSaveFailed = GameTextUndo.HasFailedSave(selectedAsset);
            _pendingAsset = drafts.Exists(d => d.Edit.AssetGuid == selectedGuid && d.Edit.PendingSave);
            _tokens = _active == null ? null : GameTextTokens.Describe(_active.Edit.Original);
            if (oldText != _active?.Text || oldGuid != selectedGuid || oldPath != selectedPath)
                _resetDraftInput = true;
            _preview.Select(row, _rows, keepSite);
            CheckConflict();
            UpdateDirty();
        }

        private void OpenDraft(GameTextDraft item)
        {
            if (!drafts.Contains(item) || WaitForComposition()) return;
            var row = _rows.Find(candidate => candidate.Path == item.Edit.Path && item.Edit.MatchesTarget(candidate));
            _detailScroll = Vector2.zero;
            Bind(row, item, false);
            FocusDraft();
        }

        private GameTextDraft QueuedRow(GameTextRow row) =>
            drafts.Find(d => d.Edit.Path == row.Path && (d.Asset == row.Asset || d.Edit.MatchesTarget(row)));

        private bool RequestSelection(GameTextRow row)
        {
            if (row == _selection) return true;
            if (WaitForComposition()) return false;
            var queued = QueuedRow(row);
            if (queued != null)
            {
                _detailScroll = Vector2.zero;
                Bind(row, queued, false);
                return true;
            }
            // 목록을 만든 뒤 인스펙터에서 배열을 옮겼을 수 있어 방금 선택한 에셋을 다시 읽습니다.
            var asset = row.Asset;
            string path = row.Path;
            if (asset != null)
            {
                try { GameTextCatalog.RefreshAsset(_rows, asset); }
                catch (Exception ex) { SetNotice(ex.Message, true); return false; }
            }
            var current = asset == null ? null : _rows.Find(candidate => candidate.Asset == asset && candidate.Path == path);
            if (current == null || current.ArrayKind != row.ArrayKind || current.Value != row.Value)
            {
                RefreshCatalog();
                SetNotice("열려던 문구가 변경되었습니다. 갱신된 목록에서 다시 선택하세요.", true);
                return false;
            }
            _detailScroll = Vector2.zero;
            _notice = null;
            RebuildResults();
            Bind(current, null, false);
            return true;
        }

        private bool TryApply()
        {
            if (WaitForComposition()) return false;
            if (drafts.Count == 0) return true;
            int saved = 0;
            int failed = 0;
            GameTextDraft firstError = null;
            foreach (var group in drafts.GroupBy(item => item.Edit.AssetGuid).ToArray())
            {
                List<GameTextDraft> batch = group.ToList();
                foreach (var item in batch) item.Error = null;
                string error = GameTextEdit.ApplyGroup(batch);
                if (error == null)
                {
                    foreach (var item in batch) drafts.Remove(item);
                    saved++;
                    continue;
                }
                var problem = batch.Find(item => !string.IsNullOrEmpty(item.Error)) ?? batch[0];
                if (string.IsNullOrEmpty(problem.Error)) problem.Error = error;
                firstError ??= problem;
                failed++;
            }
            UpdateDirty();
            RefreshCatalog();
            if (firstError != null)
            {
                OpenDraft(firstError);
                string names = failed == 1 ? firstError.AssetName : $"{firstError.AssetName} 외 {failed - 1}개";
                SetNotice($"SO {saved}개 저장 · 실패 {failed}개 ({names}). [실패 SO]에서 원인을 확인하세요.", true);
                return false;
            }
            SetNotice($"SO {saved}개 저장됨");
            return true;
        }

        private bool TryDiscard()
        {
            if (!HasDraft) return true;
            bool pending = _active.Edit.PendingSave;
            var batch = pending ? drafts.FindAll(item => item.Edit.AssetGuid == selectedGuid) :
                new List<GameTextDraft> { _active };
            if (pending && batch.Count > 1 && !EditorUtility.DisplayDialog("저장 대기 중인 SO 되돌리기",
                $"{_active.AssetName}의 문구 {batch.Count}개를 함께 되돌립니다.", "되돌리기", "계속 편집")) return false;
            string error = GameTextEdit.RevertGroup(batch);
            if (error != null)
            {
                SetNotice(error, true);
                return false;
            }
            // 원본이 삭제돼도 사용자가 명시적으로 버린 원고는 정리할 수 있습니다.
            string reload = selectedAsset != null ? _active.Edit.ReloadFromDisk() : null;
            foreach (var item in batch) drafts.Remove(item);
            _resetDraftInput = true;
            RefreshCatalog();
            SetNotice(reload ?? "이 창의 원고를 정리했습니다.", reload != null);
            return true;
        }

        public override void SaveChanges()
        {
            if (TryApply()) base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            // Unity는 버리기 뒤에는 hasUnsavedChanges를 다시 읽지 않습니다.
            foreach (var group in drafts.GroupBy(item => item.Edit.AssetGuid).ToArray())
            {
                var batch = group.ToList();
                string error = GameTextEdit.RevertGroup(batch);
                if (error != null)
                {
                    batch[0].Error = error;
                    UpdateDirty();
                    OpenDraft(batch[0]);
                    throw new InvalidOperationException($"{batch[0].AssetName} · {error}");
                }
                foreach (var item in batch) drafts.Remove(item);
            }
            UpdateDirty();
            base.DiscardChanges();
        }

        private void FocusDraft()
        {
            _focusDraft = _active != null && !_pendingAsset;
            Repaint();
        }

        // IMGUI는 포커스가 같은 동안 자체 입력 버퍼를 유지합니다. 강제로 바뀐 본문을 다음 입력이 덮지 않게 합니다.
        private void ResetDraftInput()
        {
            if (!_resetDraftInput) return;
            _resetDraftInput = false;
            if (GUI.GetNameOfFocusedControl() != DraftControl) return;
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
            _focusDraft = _active != null && !_pendingAsset;
        }

        private void DrawDraft(float width)
        {
            EditorGUILayout.LabelField("문구 편집", EditorStyles.boldLabel);
            string issue = _conflict ?? _active?.Error;
            if (!string.IsNullOrEmpty(issue))
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
            _textStyle ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
            string text = _active?.Text ?? _selection?.Value ?? "";
            float height = Mathf.Max(82, _textStyle.CalcHeight(new GUIContent(text), Mathf.Max(40, width - 8)) + 6);
            if (_active == null || _pendingAsset)
            {
                EditorGUILayout.SelectableLabel(text, _textStyle, GUILayout.Height(height));
                if (_pendingAsset)
                    EditorGUILayout.HelpBox("이 SO에는 파일 저장을 기다리는 원고가 있습니다. [적용]으로 저장을 재시도하세요.", MessageType.Info);
            }
            else
            {
                GUI.SetNextControlName(DraftControl);
                string value = EditorGUILayout.TextArea(text, _textStyle, GUILayout.Height(height));
                if (value != text)
                {
                    _active.Text = value;
                    _active.Error = null;
                    if (!_active.Modified) drafts.Remove(_active);
                    else if (!drafts.Contains(_active)) drafts.Add(_active);
                    _notice = null;
                    if (!HasDraft) _conflict = null;
                    UpdateDirty();
                }
                if (_focusDraft)
                {
                    EditorGUI.FocusTextInControl(DraftControl);
                    _focusDraft = false;
                }
            }
            if (!string.IsNullOrEmpty(_tokens))
                EditorGUILayout.LabelField("유지할 토큰  " + _tokens, EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawEditActions()
        {
            _applyStyle ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            DrawQueue();
            string issue = _conflict ?? _active?.Error;
            bool hasIssue = !string.IsNullOrEmpty(issue);
            string status = _notice ?? (hasIssue ? $"{_active.AssetName} · 문구 편집란에서 오류를 확인하세요." :
                HasDraft ? "수정 중 · 다른 문구로 이동해도 원고가 유지됩니다." : "저장된 원문");
            var severity = hasIssue || (_notice != null && _noticeError) ? MessageType.Warning : MessageType.None;
            EditorGUILayout.HelpBox(status, severity);
            if (_undoSaveFailed && GUILayout.Button("Undo/Redo 결과 저장 재시도", GUILayout.Height(RowHeight)))
                GameTextUndo.RetrySave(selectedAsset);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(HasDraft ? "되돌리기 (Ctrl+Z)" : "Unity 실행 취소 (Ctrl+Z)", GUILayout.Height(RowHeight)))
                {
                    UndoDraftOrAsset();
                    GUIUtility.ExitGUI();
                }
                using (new EditorGUI.DisabledScope(drafts.Count == 0))
                {
                    if (GUILayout.Button("모두 적용 (Ctrl+Enter)", _applyStyle, GUILayout.Height(RowHeight)))
                    {
                        TryApply();
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        [Shortcut("ProjectL/게임 글 편집/적용", typeof(GameTextWindow), KeyCode.S, ShortcutModifiers.Action)]
        private static void SaveShortcut(ShortcutArguments args) => ((GameTextWindow)args.context).TryApply();

        [Shortcut("ProjectL/게임 글 편집/되돌리기", typeof(GameTextWindow), KeyCode.Z, ShortcutModifiers.Action)]
        private static void UndoShortcut(ShortcutArguments args) => ((GameTextWindow)args.context).UndoDraftOrAsset();

        [Shortcut("ProjectL/게임 글 편집/다시 실행", typeof(GameTextWindow), KeyCode.Y, ShortcutModifiers.Action)]
        private static void RedoShortcut(ShortcutArguments args) => ((GameTextWindow)args.context).PerformHistory(true);

        [Shortcut("ProjectL/게임 글 편집/다시 실행 (Shift+Z)", typeof(GameTextWindow), KeyCode.Z, ShortcutModifiers.Action | ShortcutModifiers.Shift)]
        private static void ShiftRedoShortcut(ShortcutArguments args) => ((GameTextWindow)args.context).PerformHistory(true);

        private void UndoDraftOrAsset()
        {
            if (WaitForComposition()) return;
            if (HasDraft) TryDiscard();
            else PerformHistory(false);
        }

        private void PerformHistory(bool redo)
        {
            if (WaitForComposition()) return;
            if (redo) Undo.PerformRedo();
            else Undo.PerformUndo();
        }

        private bool WaitForComposition()
        {
            if (!IsComposing) return false;
            SetNotice("입력 중인 글자를 확정한 뒤 다시 시도하세요.");
            return true;
        }

        private void HandleEditShortcut()
        {
            Event e = Event.current;
            if (focusedWindow != this) return;
            bool command = e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand;
            bool key = e.type == EventType.KeyDown;
            if (!key && !command) return;
            bool modifier = key && !e.alt && (e.control || e.command);
            bool body = GUI.GetNameOfFocusedControl() == DraftControl;
            bool enter = key && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (body && enter && (ReadComposition == null || IsComposing)) return;
            bool apply = modifier && !e.shift && (e.keyCode == KeyCode.S || (body && enter)) ||
                command && (e.commandName == "Save" || e.commandName == "SaveProject");
            bool undo = modifier && e.keyCode == KeyCode.Z && !e.shift || command && e.commandName == "Undo";
            bool redo = modifier && (e.keyCode == KeyCode.Y || (e.keyCode == KeyCode.Z && e.shift)) ||
                command && e.commandName == "Redo";
            bool escape = key && body && e.keyCode == KeyCode.Escape;
            if (!apply && !undo && !redo && !escape) return;
            bool execute = e.type != EventType.ValidateCommand;
            e.Use();
            if (!execute || escape) return;
            if (apply) TryApply();
            else if (undo) UndoDraftOrAsset();
            else PerformHistory(true);
            GUIUtility.ExitGUI();
        }
    }
}
