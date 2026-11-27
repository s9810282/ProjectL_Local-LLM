using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectL.Framework.DataBase;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Tool.Editor
{
    /// <summary>한 문구의 편집 기준과, 메모리에 반영됐지만 디스크 저장을 마치지 못한 작업을 보관합니다.</summary>
    [Serializable]
    internal sealed class GameTextEdit
    {
        private const string ArrayMarker = ".Array.data[";
        private const string SyncedHashKey = "ProjectL.GameText.SyncedHash.";
        [SerializeField] private string guid;
        [SerializeField] private long localId;
        [SerializeField] private string path;
        [SerializeField] private string original;
        [SerializeField] private string elementHash;
        [SerializeField] private string diskHash;
        [SerializeField] private bool pending;
        [SerializeField] private string pendingText;
        [SerializeField] private string pendingObjectHash;
        [SerializeField] private string beforeObjectHash;
        [SerializeField] private int undoGroup;
        [SerializeField] private int pendingFieldCount;

        internal string AssetGuid => guid;
        internal string Path => path;
        internal string Original => original;
        internal bool PendingSave => pending;

        internal static GameTextEdit Open(GameTextRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            var edit = new GameTextEdit { path = row.Path, original = row.Value };
            if (row.Asset == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(row.Asset, out edit.guid, out edit.localId))
                throw new InvalidOperationException("문구가 들어 있는 원본 SO를 찾을 수 없습니다.");
            using var source = new SerializedObject(row.Asset);
            RequireString(source, edit.path);
            edit.elementHash = ReadElementHash(source, edit.path);
            edit.diskHash = GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(row.Asset));
            return edit;
        }

        internal bool MatchesTarget(GameTextRow row) =>
            row?.Asset != null && row.Path == path &&
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(row.Asset, out string id, out long fileId) &&
            id == guid && fileId == localId;

        /// <summary>재가져오기가 끝나지 않은 외부 파일도 반영합니다. 인스펙터에 미저장 수정이 있으면 그대로 읽습니다.</summary>
        internal string ReloadFromDisk()
        {
            try
            {
                ScriptableObject asset = Resolve();
                if (!EditorUtility.IsDirty(asset))
                    SynchronizeFile(asset, GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset)));
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        internal string Conflict()
        {
            try
            {
                ScriptableObject asset = Resolve();
                if (pending)
                {
                    asset = RequirePendingState(asset);
                    using var source = new SerializedObject(asset);
                    if (RequireString(source, path).stringValue != pendingText)
                        throw new InvalidOperationException("SO에 반영된 문구가 원고와 다릅니다.");
                }
                else
                {
                    asset = ReadOriginalAsset(asset, false, out string currentHash);
                    diskHash = currentHash;
                    using var source = new SerializedObject(asset);
                    RequireOriginalField(source);
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        internal static string ApplyGroup(IReadOnlyList<GameTextDraft> drafts)
        {
            try
            {
                GameTextEdit first = RequireGroup(drafts);
                ScriptableObject asset = first.Resolve();
                if (first.pending)
                {
                    GameTextCatalog.RequireEditable(asset, drafts, true);
                    foreach (GameTextDraft draft in drafts)
                        if (draft.Text != draft.Edit.pendingText)
                            throw FieldError(draft, "파일 저장을 마치기 전 원고가 바뀌었습니다.");
                }
                else
                {
                    asset = first.ReadOriginalAsset(asset, true, out string currentHash);
                    GameTextCatalog.RequireEditable(asset, drafts, false);
                    RequireWritable(asset);
                    RequireOriginalFields(asset, drafts, currentHash, true);
                    string before = GameTextUndo.ObjectHash(asset);
                    ValidateCopy(asset, drafts);
                    asset = first.Resolve();
                    if (EditorUtility.IsDirty(asset) || GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset)) != currentHash ||
                        GameTextUndo.ObjectHash(asset) != before)
                        throw new InvalidOperationException("원고를 검사하는 동안 SO가 변경되었습니다. 원본을 확인하고 다시 적용하세요.");
                    RequireOriginalFields(asset, drafts, currentHash, false);
                    ApplyToMemory(asset, drafts, before);
                }

                asset = first.RequirePendingState(asset);
                using var saved = new SerializedObject(asset);
                var elementHashes = new string[drafts.Count];
                for (int i = 0; i < drafts.Count; i++)
                {
                    GameTextDraft draft = drafts[i];
                    if (RequireString(saved, draft.Edit.path).stringValue != draft.Edit.pendingText)
                        throw FieldError(draft, "SO에 반영된 문구가 원고와 다릅니다.");
                    elementHashes[i] = ReadElementHash(saved, draft.Edit.path);
                }
                // 저장 오류로 dirty만 해제됐을 때도 같은 문구와 파일임을 확인한 뒤 디스크 쓰기만 재시도합니다.
                if (!EditorUtility.IsDirty(asset) && GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset)) == first.diskHash)
                    EditorUtility.SetDirty(asset);
                if (EditorUtility.IsDirty(asset))
                    Save(asset);
                string savedHash = GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset));
                if (savedHash == first.diskHash)
                    throw new IOException("SO 파일에 변경된 문구가 기록되지 않았습니다. 파일 권한과 Console을 확인해 주세요.");
                GameTextUndo.Saved(first.undoGroup, asset);
                for (int i = 0; i < drafts.Count; i++)
                {
                    GameTextEdit edit = drafts[i].Edit;
                    edit.diskHash = savedHash;
                    edit.original = edit.pendingText;
                    edit.elementHash = elementHashes[i];
                    edit.FinishPending();
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        private static GameTextEdit RequireGroup(IReadOnlyList<GameTextDraft> drafts)
        {
            if (drafts == null || drafts.Count == 0 || drafts[0]?.Edit == null)
                throw new InvalidOperationException("함께 처리할 원고를 찾을 수 없습니다.");
            GameTextEdit first = drafts[0].Edit;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (GameTextDraft draft in drafts)
            {
                GameTextEdit edit = draft?.Edit;
                if (edit == null || edit.guid != first.guid || edit.localId != first.localId || !paths.Add(edit.path))
                    throw new InvalidOperationException("하나의 SO에서 서로 다른 칸을 선택해야 합니다.");
                if (edit.pending != first.pending || (edit.pending && (edit.undoGroup != first.undoGroup ||
                    drafts.Count != Math.Max(1, edit.pendingFieldCount))))
                    throw new InvalidOperationException("저장 대기 중인 SO의 원고를 한 묶음으로 다시 시도하거나 되돌려 주세요.");
            }
            return first;
        }

        private static void RequireOriginalFields(ScriptableObject asset, IReadOnlyList<GameTextDraft> drafts,
            string currentHash, bool checkTokens)
        {
            using var source = new SerializedObject(asset);
            var errors = new List<string>();
            foreach (GameTextDraft draft in drafts)
            {
                draft.Edit.diskHash = currentHash;
                string error = null;
                try
                {
                    draft.Edit.RequireOriginalField(source);
                    if (checkTokens) error = GameTextTokens.Validate(draft.Edit.original, draft.Text);
                }
                catch (Exception ex) { error = ex.Message; }
                if (error != null)
                {
                    draft.Error = error;
                    errors.Add($"{draft.Label} · {error}");
                }
            }
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        }

        private static void ApplyToMemory(ScriptableObject asset, IReadOnlyList<GameTextDraft> drafts, string before)
        {
            using var source = new SerializedObject(asset);
            WriteFields(source, drafts);
            int group = GameTextUndo.Begin(asset, drafts.Select(draft => draft.Edit.path).ToArray());
            bool applied = false;
            try
            {
                if (!source.ApplyModifiedProperties())
                    throw new InvalidOperationException("SO에 문구가 반영되지 않았습니다.");
                applied = true;
                foreach (GameTextDraft draft in drafts)
                {
                    GameTextEdit edit = draft.Edit;
                    edit.undoGroup = group;
                    edit.beforeObjectHash = before;
                    edit.pendingFieldCount = drafts.Count;
                    edit.pendingText = draft.Text;
                    edit.pending = true;
                }
                string after = GameTextUndo.ObjectHash(asset);
                foreach (GameTextDraft draft in drafts)
                    draft.Edit.pendingObjectHash = after;
            }
            finally
            {
                GameTextUndo.End(group, asset);
                if (!applied) GameTextUndo.Forget(group);
            }
        }

        private static void WriteFields(SerializedObject source, IReadOnlyList<GameTextDraft> drafts)
        {
            foreach (GameTextDraft draft in drafts)
            {
                try { RequireString(source, draft.Edit.path).stringValue = draft.Text; }
                catch (Exception ex) { throw FieldError(draft, ex.Message); }
            }
        }

        private static InvalidOperationException FieldError(GameTextDraft draft, string message)
        {
            draft.Error = message;
            return new InvalidOperationException($"{draft.Label} · {message}");
        }

        private static void ValidateCopy(ScriptableObject asset, IReadOnlyList<GameTextDraft> drafts)
        {
            ScriptableObject copy = Object.Instantiate(asset);
            try
            {
                copy.hideFlags = HideFlags.HideAndDontSave;
                using var source = new SerializedObject(copy);
                WriteFields(source, drafts);
                source.ApplyModifiedPropertiesWithoutUndo();
                if (!(copy is DatabaseItem item) || item.GetData() == null)
                    throw new InvalidOperationException("복제본에서 게임 데이터를 만들 수 없습니다.");
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"{string.Join(", ", drafts.Select(draft => draft.Label))} · SO 데이터 검사 실패. {ex.Message}", ex);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        private ScriptableObject ReadOriginalAsset(ScriptableObject asset, bool synchronize, out string currentHash)
        {
            if (EditorUtility.IsDirty(asset))
                throw new InvalidOperationException($"{asset.name}에 외부의 미저장 수정이 있습니다. 해당 에셋에서 먼저 저장하거나 되돌려 주세요.");
            currentHash = GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset));
            if (synchronize || currentHash != diskHash)
            {
                // 파일이 Unity보다 먼저 바뀔 수 있습니다. 깨끗한 대상만 동기화한 뒤 실제 칸을 다시 대조합니다.
                SynchronizeFile(asset, currentHash);
                asset = Resolve();
                if (EditorUtility.IsDirty(asset))
                    throw new InvalidOperationException($"{asset.name}에 외부의 미저장 수정이 있습니다.");
                if (GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset)) != currentHash)
                    throw new IOException("원본 SO 파일이 다시 변경되었습니다. 변경이 끝난 뒤 재시도해 주세요.");
            }
            return asset;
        }

        private void RequireOriginalField(SerializedObject source)
        {
            if (RequireString(source, path).stringValue != original || ReadElementHash(source, path) != elementHash)
                throw new InvalidOperationException("원본 문구나 배열 줄이 바뀌었습니다. 작성한 글을 복사한 뒤 [되돌리기]로 현재 원본을 확인해 주세요.");
        }

        private ScriptableObject RequirePendingState(ScriptableObject asset)
        {
            string currentHash = GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset));
            if (EditorUtility.IsDirty(asset) && currentHash != diskHash)
                throw new InvalidOperationException("저장 재시도 전에 디스크 원본이 바뀌었습니다. 원고를 보관하고 변경 내용을 확인해 주세요.");
            if (!EditorUtility.IsDirty(asset) && currentHash != diskHash)
            {
                SynchronizeFile(asset, currentHash);
                asset = Resolve();
                if (EditorUtility.IsDirty(asset) || GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset)) != currentHash)
                    throw new IOException("저장 재시도 중 원본 SO 파일이 변경되었습니다.");
            }
            if (GameTextUndo.ObjectHash(asset) != pendingObjectHash)
                throw new InvalidOperationException("저장 재시도 전에 SO가 바뀌었습니다. 외부 변경을 함께 저장할 수 없습니다.");
            return asset;
        }

        /// <summary>Unity Undo로 쓰기 실패 전의 파일·메모리가 모두 복구되면, 원고를 보존한 채 새 적용을 허용합니다.</summary>
        internal static bool TryReleaseUndoneGroup(IReadOnlyList<GameTextDraft> drafts, int group)
        {
            try
            {
                GameTextEdit first = RequireGroup(drafts);
                if (!first.pending || first.undoGroup != group) return false;
                ScriptableObject asset = first.Resolve();
                string assetPath = AssetDatabase.GetAssetPath(asset);
                RequireCleanSubAssets(asset, assetPath);
                if (GameTextUndo.ObjectHash(asset) != first.beforeObjectHash ||
                    GameTextUndo.DiskHash(assetPath) != first.diskHash) return false;
                GameTextUndo.Abandon(group, first.diskHash);
                EditorUtility.ClearDirty(asset);
                foreach (GameTextDraft draft in drafts)
                    draft.Edit.FinishPending();
                return true;
            }
            catch (Exception) { return false; }
        }

        internal static string RevertGroup(IReadOnlyList<GameTextDraft> drafts)
        {
            try
            {
                var first = RequireGroup(drafts);
                if (!first.pending) return null;
                ScriptableObject asset = first.FindTarget();
                // Unity가 파일 쓰기에 실패하며 dirty만 해제했을 수도 있습니다.
                // 파일이 이미 바뀌었고 메모리가 깨끗하면 다음 원본 읽기가 실제 디스크 값을 선택합니다.
                // 다른 값까지 수정된 SO에서는 같은 문자열이어도 외부 작업자의 입력일 수 있으므로 그대로 둡니다.
                if (asset != null && GameTextUndo.ObjectHash(asset) == first.pendingObjectHash &&
                    (EditorUtility.IsDirty(asset) || GameTextUndo.DiskHash(AssetDatabase.GetAssetPath(asset)) == first.diskHash))
                {
                    using var source = new SerializedObject(asset);
                    foreach (GameTextDraft draft in drafts)
                    {
                        var field = RequireString(source, draft.Edit.path);
                        field.stringValue = draft.Edit.original;
                    }
                    source.ApplyModifiedPropertiesWithoutUndo();
                    if (GameTextUndo.ObjectHash(asset) == first.beforeObjectHash)
                        EditorUtility.ClearDirty(asset);
                }
                string cleanDiskHash = asset != null && !EditorUtility.IsDirty(asset) &&
                    GameTextUndo.ObjectHash(asset) == first.beforeObjectHash ? first.diskHash : null;
                GameTextUndo.Abandon(first.undoGroup, cleanDiskHash);
                foreach (GameTextDraft draft in drafts)
                    draft.Edit.FinishPending();
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        private void FinishPending()
        {
            pending = false;
            pendingText = null;
            pendingObjectHash = null;
            pendingFieldCount = 0;
            beforeObjectHash = null;
        }

        private ScriptableObject FindTarget()
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return null;
            var asset = AssetDatabase.LoadMainAssetAtPath(assetPath) as ScriptableObject;
            return asset != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string id, out long fileId) &&
                id == guid && fileId == localId ? asset : null;
        }

        internal ScriptableObject Resolve()
        {
            var asset = FindTarget();
            if (asset == null) throw new InvalidOperationException("원본 SO가 삭제되었거나 다른 에셋으로 교체되었습니다.");
            return asset;
        }

        private static SerializedProperty RequireString(SerializedObject source, string propertyPath)
        {
            var field = source.FindProperty(propertyPath);
            if (field?.propertyType != SerializedPropertyType.String)
                throw new InvalidOperationException($"원본에서 글 칸을 찾을 수 없습니다. {propertyPath}");
            return field;
        }

        private static string ReadElementHash(SerializedObject source, string path)
        {
            // 바깥 배열 원소의 내용도 대조해 같은 문구가 있는 다른 줄에 덮어쓰지 않습니다.
            int start = path.IndexOf(ArrayMarker, StringComparison.Ordinal);
            if (start < 0) return "";
            int end = path.IndexOf(']', start + ArrayMarker.Length);
            var element = source.FindProperty(path.Substring(0, end + 1));
            if (element == null) throw new InvalidOperationException("선택한 배열 줄이 사라졌습니다.");
            return element.contentHash.ToString();
        }

        private static void SynchronizeFile(ScriptableObject asset, string currentHash)
        {
            string assetPath = AssetDatabase.GetAssetPath(asset);
            string id = AssetDatabase.AssetPathToGUID(assetPath);
            // 같은 파일을 연속 편집할 때 재가져오기로 Unity의 기존 Undo 기록을 방해하지 않습니다.
            if (SessionState.GetString(SyncedHashKey + id, "") == SyncStamp(asset, currentHash)) return;
            RequireCleanSubAssets(asset, assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (GameTextUndo.DiskHash(assetPath) != currentHash)
                throw new IOException("동기화 중 원본 SO 파일이 변경되었습니다. 잠시 후 재시도해 주세요.");
            var imported = AssetDatabase.LoadMainAssetAtPath(assetPath) as ScriptableObject;
            if (imported == null || AssetDatabase.AssetPathToGUID(assetPath) != id)
                throw new InvalidOperationException("동기화 중 원본 SO가 교체되었습니다.");
            SessionState.SetString(SyncedHashKey + id, SyncStamp(imported, currentHash));
        }

        private static string SyncStamp(ScriptableObject asset, string fileHash) =>
            fileHash + "|" + GameTextUndo.ObjectHash(asset);

        private static void RequireCleanSubAssets(ScriptableObject asset, string assetPath)
        {
            // Unity의 파일 저장과 재가져오기는 같은 GUID의 하위 에셋에도 영향을 줍니다.
            foreach (Object other in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (other != null && other != asset && EditorUtility.IsDirty(other))
                    throw new InvalidOperationException($"{asset.name} 파일의 하위 에셋 {other.name}에 미저장 수정이 있습니다. 해당 수정을 먼저 정리해 주세요.");
            }
        }

        internal static void RequireWritable(ScriptableObject asset)
        {
            string assetPath = AssetDatabase.GetAssetPath(asset);
            if (!AssetDatabase.IsMainAsset(asset) || string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
                throw new IOException("저장할 원본 SO 파일을 찾을 수 없습니다.");
            if (!AssetDatabase.IsOpenForEdit(assetPath, out string reason, StatusQueryOptions.ForceUpdate))
                throw new IOException($"이 SO는 수정할 수 없습니다. {assetPath}\n{reason}");
            if ((File.GetAttributes(assetPath) & FileAttributes.ReadOnly) != 0)
                throw new IOException($"읽기 전용 파일입니다. {assetPath}");
            RequireCleanSubAssets(asset, assetPath);
        }

        internal static void Save(ScriptableObject asset)
        {
            RequireWritable(asset);
            UnitAuthoringAssets.SaveChecked(asset);
            string path = AssetDatabase.GetAssetPath(asset);
            SessionState.SetString(SyncedHashKey + AssetDatabase.AssetPathToGUID(path), SyncStamp(asset, GameTextUndo.DiskHash(path)));
        }
    }
}
