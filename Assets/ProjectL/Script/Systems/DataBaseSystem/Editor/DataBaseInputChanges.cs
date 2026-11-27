#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.DataBaseSystem.Editor
{
    /// <summary>DB 입력 SO가 속한 그룹입니다. SO 형식의 네임스페이스로 정합니다(DB SO 실시간 반영 계획 TP-15).</summary>
    [Flags]
    internal enum DataBaseInputGroups
    {
        None = 0,
        InGame = 1 << 0,
        View = 1 << 1,
        Render = 1 << 2,

        /// <summary>카탈로그(<see cref="DatabaseCatalogSO"/>)처럼 그룹 아래에 있지 않은 입력입니다. 모든 그룹을 다시 읽습니다.</summary>
        All = InGame | View | Render,
    }

    /// <summary>
    /// 재생 중 DB 입력 SO의 바뀜을 모읍니다(DB SO 실시간 반영 설계 LR1, 계획 Ta.1). 에디터 전용이고 빌드에는 없습니다.
    /// </summary>
    /// <remarks>
    /// 받는 것은 둘입니다. 속성 변경 사건(인스펙터 수정·Undo·Redo)과 에셋 가져오기(디스크에서 바뀐 값)입니다.
    /// 에셋 삭제·이동·새 에셋은 받지 않습니다. 산 표는 옛 값을 그대로 쓰고 다음 재생에 반영됩니다.
    /// 남기는 것은 바뀐 SO(인스턴스 ID)와 그 그룹, 마지막 바뀜 시각, 지난번 읽은 뒤 바뀐 그룹뿐입니다.
    /// 그 SO가 DB에 들어 있는지, 무엇을 언제 다시 읽을지는 받는 쪽(<see cref="DataBaseLiveReload"/>)이 정합니다.
    /// </remarks>
    internal sealed class DataBaseInputChanges
    {
        private const string DataNamespace = "ProjectL.Systems.DataBaseSystem.Data";
        private const string InGameNamespace = DataNamespace + ".InGame";
        private const string ViewNamespace = DataNamespace + ".View";
        private const string RenderNamespace = DataNamespace + ".Render";

        // 가져오기 콜백(AssetPostprocessor)은 정적이라 지금 듣는 객체를 여기 둔다. 시작·멈춤이 채우고 비운다.
        private static DataBaseInputChanges _listening;

        private readonly Dictionary<int, DataBaseInputGroups> _pending = new();
        // 속성 변경 사건으로 받은 뒤 아직 저장 가져오기가 오지 않은 SO다. 저장(Ctrl+S) 때 같은 바뀜을 두 번 받지 않게 한다(계획 TP-18).
        private readonly HashSet<int> _editedBeforeSave = new();
        // 지난 TakeEditedGroups 뒤 바뀐 그룹이다. 끄는 동안 바로 보이는 가벼운 다시 적용의 판 번호가 쓴다.
        private DataBaseInputGroups _editedGroups;
        private bool _started;

        /// <summary>아직 넘기지 않은 바뀜이 있는지입니다.</summary>
        internal bool HasPending => _pending.Count > 0;

        /// <summary>마지막으로 바뀜을 받은 에디터 시각(<see cref="EditorApplication.timeSinceStartup"/>)입니다.</summary>
        internal double LastChangeTime { get; private set; }

        internal void Start()
        {
            if (_started)
                return;

            _listening?.Stop();
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            _listening = this;
            _started = true;
        }

        internal void Stop()
        {
            if (!_started)
                return;

            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            if (_listening == this)
                _listening = null;
            _pending.Clear();
            _editedBeforeSave.Clear();
            _editedGroups = DataBaseInputGroups.None;
            _started = false;
        }

        /// <summary>지난 호출 뒤 바뀐 그룹을 돌려주고 비웁니다. DB 밖 입력(카메라 설정 등)도 들어 있습니다.</summary>
        internal DataBaseInputGroups TakeEditedGroups()
        {
            DataBaseInputGroups groups = _editedGroups;
            _editedGroups = DataBaseInputGroups.None;
            return groups;
        }

        /// <summary>모은 바뀜을 넘기고 비웁니다. 저장 중복 기록은 남깁니다(저장 가져오기가 뒤에 올 수 있어서).</summary>
        internal List<(int InstanceId, DataBaseInputGroups Groups)> Take()
        {
            var changes = new List<(int, DataBaseInputGroups)>(_pending.Count);
            foreach (KeyValuePair<int, DataBaseInputGroups> pair in _pending)
                changes.Add((pair.Key, pair.Value));
            _pending.Clear();
            return changes;
        }

        /// <summary>
        /// DB 입력 SO 형식이면 그 그룹을, 아니면 <see cref="DataBaseInputGroups.None"/>을 돌려줍니다. 대상 규칙의 원본입니다.
        /// 카탈로그는 Framework 형식(<see cref="DatabaseCatalogSO"/>)일 수 있어 네임스페이스보다 먼저 형식으로 보고 모든 그룹으로 칩니다(묶음 끝 검토 L2).
        /// </summary>
        internal static DataBaseInputGroups GroupOf(Type type)
        {
            if (type == null || !typeof(ScriptableObject).IsAssignableFrom(type))
                return DataBaseInputGroups.None;
            if (typeof(DatabaseCatalogSO).IsAssignableFrom(type))
                return DataBaseInputGroups.All;

            string ns = type.Namespace;
            if (!IsUnder(ns, DataNamespace))
                return DataBaseInputGroups.None;
            if (IsUnder(ns, InGameNamespace))
                return DataBaseInputGroups.InGame;
            if (IsUnder(ns, ViewNamespace))
                return DataBaseInputGroups.View;
            if (IsUnder(ns, RenderNamespace))
                return DataBaseInputGroups.Render;
            return DataBaseInputGroups.All;
        }

        /// <summary>가져오기 콜백이 부릅니다. 듣는 객체가 없으면(재생 밖) 아무것도 하지 않습니다.</summary>
        internal static void ReceiveImported(string[] importedAssets)
        {
            _listening?.OnImported(importedAssets);
        }

        private void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties)
                    continue;

                stream.GetChangeAssetObjectPropertiesEvent(i, out ChangeAssetObjectPropertiesEventArgs args);
                if (Mark(EditorUtility.InstanceIDToObject(args.instanceId)))
                    _editedBeforeSave.Add(args.instanceId);
            }
        }

        private void OnImported(string[] importedAssets)
        {
            if (importedAssets == null)
                return;

            foreach (string path in importedAssets)
            {
                if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (GroupOf(AssetDatabase.GetMainAssetTypeAtPath(path)) == DataBaseInputGroups.None)
                    continue;

                Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null)
                    continue;
                // 저장이 부른 가져오기면 같은 바뀜을 이미 속성 변경 사건으로 받았다(계획 TP-18).
                if (_editedBeforeSave.Remove(asset.GetInstanceID()))
                    continue;
                Mark(asset);
            }
        }

        private bool Mark(Object target)
        {
            if (target == null)
                return false;

            DataBaseInputGroups groups = GroupOf(target.GetType());
            if (groups == DataBaseInputGroups.None)
                return false;

            int id = target.GetInstanceID();
            _pending[id] = _pending.TryGetValue(id, out DataBaseInputGroups before) ? before | groups : groups;
            _editedGroups |= groups;
            LastChangeTime = EditorApplication.timeSinceStartup;
            return true;
        }

        private static bool IsUnder(string ns, string root) =>
            ns != null && ns.StartsWith(root, StringComparison.Ordinal) && (ns.Length == root.Length || ns[root.Length] == '.');
    }

    /// <summary>에셋 가져오기를 <see cref="DataBaseInputChanges"/>에 넘깁니다(계획 Ta.1). 재생 밖에서는 아무것도 하지 않습니다.</summary>
    internal sealed class DataBaseInputImportListener : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            DataBaseInputChanges.ReceiveImported(importedAssets);
        }
    }
}
#endif
