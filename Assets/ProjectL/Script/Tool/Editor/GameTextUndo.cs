using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>게임 글 창에서 저장한 작업의 Undo·Redo만 해당 SO에 다시 저장합니다.</summary>
    [InitializeOnLoad]
    internal static class GameTextUndo
    {
        private const string Prefix = "ProjectL.GameText.Undo.";
        private const string NamePrefix = "게임 글 편집 · ";
        internal static event Action<ScriptableObject, string, bool> Completed;

        [Serializable]
        private sealed class FieldValue
        {
            public string path;
            public string value;
        }

        // 에디터를 열어 둔 채 GT-b 단건 방식에서 갱신한 세션의 기존 Undo도 이어갑니다.
        [Serializable]
        private sealed class SingleFieldOperation
        {
            public string path = "";
            public string original = "";
        }

        [Serializable]
        private sealed class Operation
        {
            public string guid;
            public string name;
            public FieldValue[] originals;
            public string before;
            public string after;
            public string beforeDisk;
            public string afterDisk;
            public bool saved;
            public bool abandoned;
            public string cleanDisk;
        }

        [Serializable]
        private sealed class AssetState
        {
            public string disk;
            public string memory;
            public bool retry;
            public int group;
            public bool redo;
        }

        static GameTextUndo()
        {
            Undo.undoRedoEvent += OnUndoRedo;
        }

        internal static int Begin(ScriptableObject asset, IReadOnlyList<string> propertyPaths)
        {
            if (propertyPaths == null || propertyPaths.Count == 0)
                throw new ArgumentException("Undo에 기록할 문구가 없습니다.", nameof(propertyPaths));
            using var source = new SerializedObject(asset);
            var originals = new FieldValue[propertyPaths.Count];
            for (int i = 0; i < originals.Length; i++)
            {
                string propertyPath = propertyPaths[i];
                SerializedProperty field = source.FindProperty(propertyPath);
                if (field?.propertyType != SerializedPropertyType.String)
                    throw new InvalidOperationException($"원본에서 글 칸을 찾을 수 없습니다. {propertyPath}");
                originals[i] = new FieldValue { path = propertyPath, value = field.stringValue };
            }
            string assetPath = AssetDatabase.GetAssetPath(asset);
            string label = originals.Length == 1 ? originals[0].path : $"문구 {originals.Length}개";
            var operation = new Operation
            {
                guid = AssetDatabase.AssetPathToGUID(assetPath),
                name = $"{NamePrefix}{asset.name} · {label}",
                originals = originals,
                before = ObjectHash(asset),
                beforeDisk = DiskHash(assetPath)
            };
            if (string.IsNullOrEmpty(operation.guid))
                throw new InvalidOperationException("문구를 저장할 SO의 GUID를 확인할 수 없습니다.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(operation.name);
            WriteOperation(group, operation);
            return group;
        }

        internal static void End(int group, ScriptableObject asset)
        {
            try
            {
                Undo.FlushUndoRecordObjects();
                var operation = ReadOperation(group);
                if (operation != null)
                {
                    operation.after = ObjectHash(asset);
                    WriteOperation(group, operation);
                    if (Undo.GetCurrentGroup() == group)
                        Undo.SetCurrentGroupName(operation.name);
                }
            }
            finally
            {
                if (Undo.GetCurrentGroup() == group)
                    Undo.IncrementCurrentGroup();
            }
        }

        internal static void Saved(int group, ScriptableObject asset)
        {
            Operation operation = ReadOperation(group);
            if (operation == null)
                throw new InvalidOperationException("문구 적용의 Undo 기록을 찾을 수 없습니다.");
            var state = new AssetState
            {
                disk = DiskHash(AssetDatabase.GetAssetPath(asset)),
                memory = ObjectHash(asset)
            };
            operation.after = state.memory;
            operation.afterDisk = state.disk;
            operation.saved = true;
            operation.originals = null;
            WriteState(operation.guid, state);
            WriteOperation(group, operation);
        }

        internal static void Forget(int group) => SessionState.EraseString(Prefix + "Group." + group);

        internal static bool IsPendingUndo(in UndoRedoInfo info)
        {
            if (info.isRedo || info.undoName == null || !info.undoName.StartsWith(NamePrefix, StringComparison.Ordinal))
                return false;
            Operation operation = ReadOperation(info.undoGroup);
            return operation != null && operation.name == info.undoName && !operation.saved && !operation.abandoned;
        }

        internal static void Abandon(int group, string cleanDiskHash)
        {
            Operation operation = ReadOperation(group);
            if (operation == null || operation.saved) return;
            // 이전 단건 방식은 버리는 순간에 원문을 기록했습니다.
            if (!(operation.originals?.Length > 0) && !string.IsNullOrEmpty(cleanDiskHash))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(operation.guid));
                if (asset != null && ObjectHash(asset) == operation.before)
                {
                    var single = JsonUtility.FromJson<SingleFieldOperation>(GroupJson(group));
                    using var source = new SerializedObject(asset);
                    var field = string.IsNullOrEmpty(single.path) ? null : source.FindProperty(single.path);
                    if (field?.propertyType == SerializedPropertyType.String)
                        operation.originals = new[] { new FieldValue { path = single.path, value = field.stringValue } };
                }
            }
            operation.abandoned = true;
            operation.cleanDisk = cleanDiskHash;
            WriteOperation(group, operation);
        }

        internal static bool HasFailedSave(ScriptableObject asset)
        {
            if (asset == null) return false;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
            return ReadState(guid)?.retry == true;
        }

        internal static bool RetrySave(ScriptableObject asset)
        {
            if (asset == null) return false;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
            AssetState state = ReadState(guid);
            if (state == null || !state.retry) return false;
            Operation operation = ReadOperation(state.group);
            if (operation == null || operation.guid != guid) return false;
            return SaveRestored(asset, operation, state, state.group, state.redo);
        }

        private static void OnUndoRedo(in UndoRedoInfo info)
        {
            if (info.undoName == null || !info.undoName.StartsWith(NamePrefix, StringComparison.Ordinal)) return;
            Operation operation = ReadOperation(info.undoGroup);
            if (operation == null || operation.name != info.undoName) return;
            string path = AssetDatabase.GUIDToAssetPath(operation.guid);
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (operation.abandoned)
            {
                if (asset != null) DiscardRestored(asset, operation, info.isRedo);
                return;
            }
            if (!operation.saved) return;
            AssetState state = ReadState(operation.guid);
            if (asset == null || state == null)
            {
                Report(asset, $"Undo/Redo 저장 대상을 찾을 수 없습니다. {operation.name}", false);
                return;
            }
            SaveRestored(asset, operation, state, info.undoGroup, info.isRedo);
        }

        private static void DiscardRestored(ScriptableObject asset, Operation operation, bool redo)
        {
            try
            {
                // 이미 버린 작업의 네이티브 Redo가 실패했던 값을 되살린 경우만 취소합니다.
                // 다른 도구의 Undo 이력을 삭제하거나 파일을 저장하지 않습니다.
                if (string.IsNullOrEmpty(operation.cleanDisk) ||
                    DiskHash(AssetDatabase.GetAssetPath(asset)) != operation.cleanDisk) return;
                if (redo && ObjectHash(asset) == operation.after && operation.originals?.Length > 0)
                {
                    using var source = new SerializedObject(asset);
                    foreach (FieldValue original in operation.originals)
                    {
                        SerializedProperty field = source.FindProperty(original.path);
                        if (field?.propertyType != SerializedPropertyType.String) return;
                        field.stringValue = original.value;
                    }
                    source.ApplyModifiedPropertiesWithoutUndo();
                }
                if (ObjectHash(asset) == operation.before)
                    EditorUtility.ClearDirty(asset);
            }
            catch (Exception ex)
            {
                Report(asset, $"{asset.name} · 버린 문구를 다시 확인해 주세요. {ex.Message}", false);
            }
        }

        private static bool SaveRestored(ScriptableObject asset, Operation operation, AssetState state, int group, bool redo)
        {
            string action = redo ? "다시 실행" : "되돌리기";
            try
            {
                string path = AssetDatabase.GetAssetPath(asset);
                string source = redo ? operation.before : operation.after;
                string target = redo ? operation.after : operation.before;
                // 파일은 마지막으로 이 도구가 저장한 상태여야 합니다. 다른 필드나 배열까지
                // 바뀌어 있으면 복원된 문구들과 함께 저장되지 않도록 SO 전체를 대조합니다.
                string disk = DiskHash(path);
                string knownTargetDisk = redo ? operation.afterDisk : operation.beforeDisk;
                bool alreadySaved = disk == knownTargetDisk || (disk == state.disk && state.memory == target);
                if ((!alreadySaved && disk != state.disk) || ObjectHash(asset) != target ||
                    (state.memory != source && state.memory != target))
                    throw new InvalidOperationException("원본 파일 또는 SO의 다른 값이 바뀌었습니다. 원본을 확인하세요.");

                if (alreadySaved)
                {
                    // 쓰기 실패 뒤 반대 방향으로 복원했거나 파일 쓰기만 먼저 끝난 경우입니다.
                    EditorUtility.ClearDirty(asset);
                }
                else
                {
                    EditorUtility.SetDirty(asset);
                    GameTextEdit.Save(asset);
                    string savedDisk = DiskHash(path);
                    if (savedDisk == disk)
                    {
                        EditorUtility.SetDirty(asset);
                        throw new IOException("파일에 복원한 문구가 기록되지 않았습니다. 파일 권한과 Console을 확인해 주세요.");
                    }
                    disk = savedDisk;
                }
                state.disk = disk;
                state.memory = target;
                state.retry = false;
                WriteState(operation.guid, state);
            }
            catch (Exception ex)
            {
                state.group = group;
                state.redo = redo;
                state.retry = true;
                WriteState(operation.guid, state);
                Report(asset, $"{asset.name} · {action} 저장 실패. {ex.Message}", false);
                return false;
            }
            Report(asset, $"{asset.name} · {action} 저장됨", true);
            return true;
        }

        private static void Report(ScriptableObject asset, string message, bool success)
        {
            if (!success) Debug.LogWarning("[게임 글 편집] " + message, asset);
            Completed?.Invoke(asset, message, success);
        }

        // SessionState는 에디터를 닫을 때 Unity Undo 이력과 함께 사라지고, 창 닫기·스크립트 재로드는 견딥니다.
        private static Operation ReadOperation(int group)
        {
            string json = GroupJson(group);
            if (json.Length == 0) return null;
            var operation = JsonUtility.FromJson<Operation>(json);
            if (operation.abandoned && !(operation.originals?.Length > 0))
            {
                var single = JsonUtility.FromJson<SingleFieldOperation>(json);
                if (!string.IsNullOrEmpty(single.path))
                    operation.originals = new[] { new FieldValue { path = single.path, value = single.original } };
            }
            return operation;
        }

        private static string GroupJson(int group) => SessionState.GetString(Prefix + "Group." + group, "");

        private static void WriteOperation(int group, Operation operation) =>
            SessionState.SetString(Prefix + "Group." + group, JsonUtility.ToJson(operation));

        private static AssetState ReadState(string guid)
        {
            string json = SessionState.GetString(Prefix + "Asset." + guid, "");
            return json.Length == 0 ? null : JsonUtility.FromJson<AssetState>(json);
        }

        private static void WriteState(string guid, AssetState state) =>
            SessionState.SetString(Prefix + "Asset." + guid, JsonUtility.ToJson(state));

        internal static string ObjectHash(ScriptableObject asset)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(EditorJsonUtility.ToJson(asset))));
        }

        internal static string DiskHash(string assetPath)
        {
            string absolute = Path.Combine(Application.dataPath, "..", assetPath);
            using var file = File.OpenRead(absolute);
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(file));
        }
    }
}
