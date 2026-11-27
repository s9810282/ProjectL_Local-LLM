using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Tool.Editor
{
    /// <summary>맵 작업실의 읽기 전용 전투 스테이지 맥락입니다. 맵·SO를 변경하지 않습니다.</summary>
    internal sealed class FbxCombatStageContext
    {
        private FbxCombatStageContext(int stageKey, string mode, string rootName,
            CombatStageSoField field, CombatStageSoFieldView fieldView, string problem,
            int chapterKey = 0, string tileSetLabel = null, string tileSetProblem = null)
        {
            StageKey = stageKey;
            Mode = mode;
            RootName = rootName;
            Field = field;
            FieldView = fieldView;
            Problem = problem;
            ChapterKey = chapterKey;
            TileSetLabel = tileSetLabel;
            TileSetProblem = tileSetProblem;
        }

        internal int StageKey { get; }
        internal string Mode { get; }
        internal string RootName { get; }
        internal CombatStageSoField Field { get; }
        internal CombatStageSoFieldView FieldView { get; }
        internal string Problem { get; }
        internal bool IsReady => Problem == null;

        /// <summary>전투 Root의 챕터(맵 키)입니다.</summary>
        internal int ChapterKey { get; }

        /// <summary>바닥 타일 방식이면 ViewStage가 고른 타일 세트의 이름과 챕터("(없음)" 포함), 아니면 null입니다. 맥락을 읽을 때 한 번 만듭니다.</summary>
        internal string TileSetLabel { get; }

        /// <summary>
        /// 타일 세트가 이 챕터 것이 아니면 그 문구입니다(타일 맞춤 설계 TA6). 게임은 전투 진입 때 멈추지만 작업실은 배경 맞춤을 막지 않고
        /// 알리기만 합니다(타일 크기는 챕터와 무관해서). 고치는 곳은 SO 모드(전투 스테이지 편집)입니다.
        /// </summary>
        internal string TileSetProblem { get; }

        /// <summary>작업실 두 곳(배경 편집 씬 루트·FBX 배치 창 전투 미리보기)이 같은 줄을 그립니다.</summary>
        internal void DrawChapter()
        {
            EditorGUILayout.LabelField("챕터", ChapterKey.ToString());
            if (TileSetLabel != null) EditorGUILayout.LabelField("타일 세트", TileSetLabel);
            if (TileSetProblem != null)
                EditorGUILayout.HelpBox(TileSetProblem + " 고르는 곳은 전투 스테이지 편집(SO 모드)의 '바닥 타일'입니다.", MessageType.Warning);
        }

        internal static FbxCombatStageContext Read(Object source, GameObject openPrefab)
        {
            if (source == null)
                return new FbxCombatStageContext(0, null, null, null, null, "미리보기용 ViewStageDataSO를 선택하세요.");
            try
            {
                var prop = CombatStageSoAssets.ReadStageViewPropSource(source);
                if (prop.StageKey < 1)
                    throw new InvalidOperationException("StageKey는 1 이상이어야 합니다.");
                if (prop.Prefab == null)
                    throw new InvalidOperationException($"StageKey {prop.StageKey}: 배경 방식 {prop.Mode}의 프리팹 참조가 없습니다.");
                if (openPrefab == null)
                    throw new InvalidOperationException("먼저 맵 프리팹을 작업실에 여세요.");
                if (!SameAsset(prop.Prefab, openPrefab))
                    throw new InvalidOperationException(
                        $"선택한 ViewStage는 '{prop.Prefab.name}'을 쓰지만 작업실은 '{openPrefab.name}'을 열었습니다.");

                var stage = CombatStageSoAssets.ReadStageField(prop.StageKey);
                CombatStageSoFieldView fieldView = CombatStageSoAssets.ReadRegisteredFieldView();
                bool tiles = CombatStageSoBackground.UsesTiles(prop.Mode);
                string problem = tiles && fieldView.Approximate
                    ? "바닥 타일 방식에는 GridOutline의 실제 칸 간격이 필요합니다. StageFieldViewDataSO 표시 방식을 확인하세요."
                    : null;
                int chapterKey = CombatStageSoAssets.RootMapKey(stage.Root);
                string tileSetLabel = null, tileSetProblem = null;
                if (tiles)
                {
                    string tileSet = CombatStageSoAssets.ReadStagePreviewView(source).tiles.tileSetGuid;
                    tileSetLabel = string.IsNullOrEmpty(tileSet)
                        ? "(없음)"
                        : $"{CombatStageSoAssets.NameOf(tileSet)} (챕터 {CombatStageSoAssets.TileSetChapterKey(CombatStageSoAssets.Load(tileSet))})";
                    tileSetProblem = CombatStageSoAssets.TileSetChapterProblem(tileSet, chapterKey);
                }
                return new FbxCombatStageContext(prop.StageKey, prop.Mode, stage.Root.name, stage.Field, fieldView, problem,
                    chapterKey, tileSetLabel, tileSetProblem);
            }
            catch (Exception exception) when (!(exception is ExitGUIException))
            {
                return new FbxCombatStageContext(0, null, null, null, null, exception.Message);
            }
        }

        private static bool SameAsset(Object first, Object second) =>
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(first, out string firstGuid, out long firstId)
            && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(second, out string secondGuid, out long secondId)
            && firstGuid == secondGuid && firstId == secondId;
    }
}
