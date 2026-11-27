using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Tool.Editor
{
    internal enum SoDefinitionChapter { Unassigned, Chapter1, Chapter2, Shared }

    // 팀 분류표는 Editor 폴더에 둡니다. 배치 정의는 GUID와 유닛의 기본 폴더를 읽을 때만 참조합니다.
    internal static class CombatStageSoPaletteChapters
    {
        private const string ToolPath = "ProjectL/Script/Tool/Editor/CombatStageSoPaletteChapters.json";
        private const string AssetPath = "Assets/" + ToolPath;
        private static string FilePath => Path.Combine(Application.dataPath, ToolPath);

        [DataContract]
        private sealed class PaletteFile : IExtensibleDataObject
        {
            [DataMember(Name = "entries", IsRequired = true)] public Entry[] Entries;
            public ExtensionDataObject ExtensionData { get; set; }
        }

        [DataContract]
        private sealed class Entry : IExtensibleDataObject
        {
            [DataMember(Name = "guid", Order = 0, IsRequired = true)] public string Guid;
            [DataMember(Name = "chapter", Order = 1, IsRequired = true)] public string Chapter;
            public ExtensionDataObject ExtensionData { get; set; }
            public SoDefinitionChapter Value;
        }

        private static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(PaletteFile));
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static SortedDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
        private static ExtensionDataObject _fileExtension;
        private static string _sourceText;
        internal static string ReadError { get; private set; }

        internal static SoDefinitionChapter DefaultChapter(Object asset)
        {
            if (!CombatStageSoAssets.IsType(asset, CombatStageSoAssets.UnitType)) return SoDefinitionChapter.Unassigned;

            const string unitFolder = "Assets/ProjectL/DataBaseSO/InGameGroup/Unit/Item/";
            string path = AssetDatabase.GetAssetPath(asset);
            if (path.StartsWith(unitFolder + "Stage1/", StringComparison.Ordinal)) return SoDefinitionChapter.Chapter1;
            if (path.StartsWith(unitFolder + "Stage2/", StringComparison.Ordinal)) return SoDefinitionChapter.Chapter2;
            if (path.StartsWith(unitFolder + "Playerable/", StringComparison.Ordinal)) return SoDefinitionChapter.Shared;
            return SoDefinitionChapter.Unassigned;
        }

        internal static SoDefinitionChapter ExplicitChapter(string guid) =>
            _entries.TryGetValue(guid, out var entry) ? entry.Value : SoDefinitionChapter.Unassigned;

        // 검증을 마친 표만 교체하여 잘못된 파일 때문에 열린 맵 편집이나 기존 분류가 사라지지 않게 합니다.
        internal static bool Reload()
        {
            try
            {
                string text = File.ReadAllText(FilePath, Utf8);
                if (text != _sourceText)
                {
                    using var stream = new MemoryStream(Utf8.GetBytes(text));
                    var file = (PaletteFile)Serializer.ReadObject(stream);
                    if (file?.Entries == null) throw new InvalidDataException("entries 목록이 필요합니다.");
                    var loaded = new SortedDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in file.Entries)
                    {
                        if (row == null || !Guid.TryParseExact(row.Guid, "N", out var id) || id == Guid.Empty)
                            throw new InvalidDataException($"배치 정의 GUID를 확인하세요 ({row?.Guid}).");
                        if (!Enum.TryParse(row.Chapter, out SoDefinitionChapter chapter) || chapter == SoDefinitionChapter.Unassigned ||
                            Enum.GetName(typeof(SoDefinitionChapter), chapter) != row.Chapter)
                            throw new InvalidDataException($"배치 정의 {row.Guid}의 챕터를 확인하세요 ({row.Chapter}).");
                        string key = id.ToString("N");
                        if (loaded.ContainsKey(key)) throw new InvalidDataException($"배치 정의 {key}가 중복되었습니다.");
                        row.Value = chapter;
                        loaded.Add(key, row);
                    }
                    _entries = loaded;
                    _fileExtension = file.ExtensionData;
                    _sourceText = text;
                }
                ReadError = null;
                return true;
            }
            catch (Exception exception)
            {
                ReadError = $"도구 챕터 분류표를 읽을 수 없습니다. {AssetPath}\n{exception.Message}";
                return false;
            }
        }

        internal static void SetOverride(string guid, SoDefinitionChapter expected, SoDefinitionChapter chapter)
        {
            if (FindDefinition(guid) == null) throw new InvalidOperationException($"분류할 배치 정의를 찾을 수 없습니다. 목록을 새로고침하세요. ({guid})");
            if (!Enum.IsDefined(typeof(SoDefinitionChapter), chapter))
                throw new ArgumentOutOfRangeException(nameof(chapter));
            if (!Reload()) throw new InvalidOperationException(ReadError);
            var current = ExplicitChapter(guid);
            if (current == chapter) return;
            if (current != expected) throw new InvalidOperationException("이 정의의 팀 분류가 변경되었습니다. 분류 메뉴를 다시 열어 확인하세요.");
            if (!AssetDatabase.IsOpenForEdit(AssetPath, out string reason, StatusQueryOptions.ForceUpdate))
                throw new InvalidOperationException($"도구 챕터 분류표를 편집할 수 없습니다. {reason}");

            var updated = new SortedDictionary<string, Entry>(_entries, StringComparer.OrdinalIgnoreCase);
            if (chapter == SoDefinitionChapter.Unassigned) updated.Remove(guid);
            else
            {
                updated.TryGetValue(guid, out var previous);
                updated[guid] = new Entry { Guid = guid, Chapter = chapter.ToString(), Value = chapter, ExtensionData = previous?.ExtensionData };
            }
            var file = new PaletteFile { Entries = updated.Values.ToArray(), ExtensionData = _fileExtension };
            using var bytes = new MemoryStream();
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(bytes, Utf8, false, true, "    "))
                Serializer.WriteObject(writer, file);
            string text = Utf8.GetString(bytes.ToArray()).Replace("\r\n", "\n") + "\n";
            string temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp~";
            try
            {
                File.WriteAllText(temporary, text, Utf8);
                if (File.ReadAllText(FilePath, Utf8) != _sourceText)
                    throw new IOException("도구 챕터 분류표가 변경되었습니다. 분류 메뉴를 다시 열어 확인하세요.");
                File.Replace(temporary, FilePath, null);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            _entries = updated;
            _sourceText = text;
            try { AssetDatabase.ImportAsset(AssetPath); }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"도구 분류표는 저장했습니다. Unity에서 JSON을 다시 임포트하세요. {exception.Message}", exception);
            }
        }

        private static Object FindDefinition(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)) return null;
            Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null || !string.Equals(guid, CombatStageSoAssets.GuidOf(asset), StringComparison.OrdinalIgnoreCase)) return null;
            return asset.GetType().Name switch
            {
                CombatStageSoAssets.UnitType or CombatStageSoAssets.StructureType or CombatStageSoAssets.TerrainType
                    or CombatStageSoAssets.ObstacleType or CombatStageSoAssets.ObjectType => asset,
                _ => null
            };
        }
    }
}
