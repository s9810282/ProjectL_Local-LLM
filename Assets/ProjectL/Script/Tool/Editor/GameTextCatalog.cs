using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ProjectL.Framework.DataBase;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    internal sealed class GameTextRow
    {
        private readonly string _searchText;

        internal GameTextRow(ScriptableObject asset, string category, string displayName,
            string path, string label, string value, string arrayKind)
        {
            Asset = asset;
            Category = category;
            TypeName = asset.GetType().Name;
            AssetName = asset.name;
            DisplayName = displayName;
            Path = path;
            Label = label;
            Value = value;
            ArrayKind = arrayKind;
            _searchText = string.Join("\n", category, TypeName, AssetName, displayName, path, label, value, arrayKind);
        }

        internal ScriptableObject Asset { get; }
        internal string Category { get; }
        internal string TypeName { get; }
        internal string AssetName { get; }
        internal string DisplayName { get; }
        internal string Path { get; }
        internal string Label { get; }
        internal string Value { get; }
        internal string ArrayKind { get; }

        internal bool Matches(string[] terms)
        {
            foreach (string term in terms)
                if (_searchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            return true;
        }
    }

    internal static class GameTextCatalog
    {
        private const string DataNamespace = "ProjectL.Systems.DataBaseSystem.Data.";
        private const string ArrayMarker = ".Array.data[";

        private static DatabaseCatalogSO GetCatalog()
        {
            string[] guids = AssetDatabase.FindAssets("t:DatabaseCatalogSO", new[] { "Assets" });
            if (guids.Length != 1)
                throw new InvalidOperationException($"게임 데이터 카탈로그가 하나여야 합니다. 발견한 수: {guids.Length}");

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            var catalog = AssetDatabase.LoadAssetAtPath<DatabaseCatalogSO>(path);
            if (catalog == null)
                throw new InvalidOperationException($"게임 데이터 카탈로그를 열 수 없습니다. {path}");
            return catalog;
        }

        private static UnityEngine.Object[] Dependencies() =>
            EditorUtility.CollectDependencies(new UnityEngine.Object[] { GetCatalog() });

        internal static List<GameTextRow> Read()
        {
            var assets = Dependencies()
                .OfType<ScriptableObject>()
                .Where(asset => asset != null && asset.GetType().Namespace?.StartsWith(DataNamespace, StringComparison.Ordinal) == true
                    && AssetDatabase.IsMainAsset(asset))
                .Distinct()
                .OrderBy(asset => Array.IndexOf(GameTextRules.Categories, GameTextRules.CategoryFor(asset.GetType().Name)))
                .ThenBy(asset => asset.name, StringComparer.Ordinal)
                .ThenBy(asset => AssetDatabase.GetAssetPath(asset), StringComparer.Ordinal);

            var rows = new List<GameTextRow>();
            foreach (ScriptableObject asset in assets)
                ReadAsset(asset, rows);
            return rows;
        }

        internal static void RequireEditable(ScriptableObject asset, IReadOnlyList<GameTextDraft> drafts, bool alreadyApplied)
        {
            if (Array.IndexOf(Dependencies(), asset) < 0)
                throw new InvalidOperationException("게임 데이터 카탈로그에서 이 SO가 빠졌습니다. 작성한 문구를 확인하세요.");
            if (alreadyApplied) return;
            var fields = new List<GameTextRow>();
            ReadAsset(asset, fields);
            var missing = new List<string>();
            foreach (GameTextDraft draft in drafts)
            {
                if (!fields.Exists(row => row.Path == draft.Edit.Path))
                {
                    draft.Error = "현재 편집 목록에서 제외된 칸입니다.";
                    missing.Add(draft.Label);
                }
            }
            if (missing.Count > 0)
                throw new InvalidOperationException("현재 편집 목록에서 제외된 칸입니다. " + string.Join(", ", missing));
        }

        internal static void RefreshAsset(List<GameTextRow> rows, ScriptableObject asset)
        {
            int start = rows.FindIndex(row => row.Asset == asset);
            if (start < 0) return;
            int end = start + 1;
            while (end < rows.Count && rows[end].Asset == asset) end++;
            var updated = new List<GameTextRow>();
            ReadAsset(asset, updated);
            rows.RemoveRange(start, end - start);
            rows.InsertRange(start, updated);
        }

        private static void ReadAsset(ScriptableObject asset, List<GameTextRow> rows)
        {
            string typeName = asset.GetType().Name;
            string category = GameTextRules.CategoryFor(typeName);
            string displayName = null;
            var fields = new List<(string Path, string Label, string Value, string Kind)>();
            var visitedReferences = new HashSet<long>();
            using var serialized = new SerializedObject(asset);
            using var property = serialized.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                // 참조된 에셋은 자체 목록에서 열고, SerializeReference 순환은 한 번만 따라갑니다.
                enterChildren = property.propertyType == SerializedPropertyType.Generic ||
                    (property.propertyType == SerializedPropertyType.ManagedReference && visitedReferences.Add(property.managedReferenceId));
                if (property.propertyType != SerializedPropertyType.String || property.propertyPath.StartsWith("m_", StringComparison.Ordinal))
                    continue;

                string path = property.propertyPath;
                string value = property.stringValue ?? string.Empty;
                bool isAssetName = property.name == "displayName" || property.name == "eventName";
                if (isAssetName && property.depth <= 1 && !string.IsNullOrWhiteSpace(value))
                    displayName ??= value;

                string label = GameTextRules.FieldLabel(property.name, property.displayName);
                string kind = string.Empty;
                int arrayStart = path.LastIndexOf(ArrayMarker, StringComparison.Ordinal);
                if (arrayStart >= 0)
                    label = ArrayFieldLabel(serialized, path, arrayStart, label, out kind);
                if (!GameTextRules.IsExcluded(typeName, path, kind))
                    fields.Add((path, label, value, kind));
            }

            if (category == GameTextRules.Other && !fields.Any(field => HasHangul(field.Value)))
                return;
            foreach (var field in fields)
                rows.Add(new GameTextRow(asset, category, displayName ?? asset.name, field.Path, field.Label, field.Value, field.Kind));
        }

        private static string ArrayFieldLabel(SerializedObject serialized, string path, int arrayStart, string label, out string kind)
        {
            int indexStart = arrayStart + ArrayMarker.Length;
            int indexEnd = path.IndexOf(']', indexStart);
            int rowNumber = int.Parse(path.Substring(indexStart, indexEnd - indexStart), CultureInfo.InvariantCulture) + 1;
            string element = path.Substring(0, indexEnd + 1);
            using var selector = serialized.FindProperty(element + ".kind") ?? serialized.FindProperty(element + ".upgradeKey");
            kind = string.Empty;
            if (selector != null && selector.propertyType == SerializedPropertyType.Enum)
            {
                string[] names = selector.enumNames;
                int index = selector.enumValueIndex;
                if (index >= 0 && index < names.Length)
                    kind = names[index];
            }

            int nameStart = path.LastIndexOf('.', arrayStart - 1) + 1;
            string arrayName = path.Substring(nameStart, arrayStart - nameStart);
            string heading = GameTextRules.FieldLabel(arrayName, ObjectNames.NicifyVariableName(arrayName));
            string kindLabel = kind.Length == 0 ? string.Empty : $" ({kind})";
            return $"{heading} {rowNumber}{kindLabel} · {label}";
        }

        private static bool HasHangul(string text)
        {
            foreach (char c in text)
            {
                if ((c >= '\uAC00' && c <= '\uD7A3') || (c >= '\u1100' && c <= '\u11FF') ||
                    (c >= '\u3130' && c <= '\u318F'))
                    return true;
            }
            return false;
        }
    }
}
