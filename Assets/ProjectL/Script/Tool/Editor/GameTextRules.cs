using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectL.Tool.Editor
{
    internal static class GameTextRules
    {
        internal const string Other = "기타";

        private static readonly (string Name, string[] Types)[] Groups =
        {
            ("특성", new[] { "TraitVisualDataSO" }),
            ("유닛", new[] { "UnitVisualDataSO", "UnitStatusVisualDataSO" }),
            ("아이템", new[] { "ConsumableItemVisualDataSO", "ConsumableItemDataSO", "ArtifactViewDataSO" }),
            ("스테이지 화면 글", new[] { "StageOfferTextDataSO", "RecoveryOptionVisualDataSO", "TutorialDefinitionDataSO" }),
            ("지형·오브젝트", new[] { "TerrainVisualDataSO", "ObjectVisualDataSO" }),
            ("기믹", new[] { "WhiteFlameVisualDataSO", "MeteorVisualDataSO", "LavaEruptionVisualDataSO", "LavaChainVisualDataSO",
                "RockfallVisualDataSO", "HaboobVisualDataSO", "PlatformVisualDataSO", "RailwayVisualDataSO" }),
            ("보스", new[] { "BossPatternVisualDataSO", "Stage1BossVisualDataSO", "TailBossVisualDataSO" }),
            ("스킬·병과", new[] { "PlayerSkillVisualDataSO", "CategoryVisualDataSO" })
        };

        internal static readonly string[] Categories = Groups.Select(group => group.Name).Concat(new[] { Other }).ToArray();
        private static readonly Dictionary<string, string> Titles = Groups.ToDictionary(group => group.Name,
            group => $"{group.Name} ({string.Join(", ", group.Types)})");

        // 2026-11-25 설계 §2.2. 데이터 형식에 남아 있어도 현재 화면에서 읽지 않는 필드입니다.
        private static readonly HashSet<(string, string)> ExcludedFields = new()
        {
            // 훈련소의 이전 수치·효과 포맷을 사용하는 화면이 없습니다.
            ("TraitVisualDataSO", "traitVisualData.rankValueFormat"), ("TraitVisualDataSO", "traitVisualData.rankEffectFormat"),
            // 병과 성장 데이터가 모두 획득 단계라 강화용 문구를 표시하지 않습니다.
            ("TraitVisualDataSO", "traitVisualData.enhancedGrowthName"), ("TraitVisualDataSO", "traitVisualData.enhancedGrowthDescription"),
            // 성장 이름·본문은 현재 TraitVisual에서 가져옵니다.
            ("TraitGrowthDefinitionDataSO", "displayName"), ("TraitGrowthDefinitionDataSO", "enhancedName"),
            ("TraitGrowthDefinitionDataSO", "description"), ("TraitGrowthDefinitionDataSO", "enhancedDescription"),
            // 팝업 뒤로 가기와 꼬리 패턴 본문에는 해당 필드를 읽는 표시가 없습니다.
            ("StageOfferTextDataSO", "stageOfferTextData.backButtonText"), ("TailBossVisualDataSO", "patternDescription"),
            // 튜토리얼 정의 이름은 데이터 검사용입니다.
            ("TutorialDefinitionDataSO", "tutorialDefinitionData.displayName")
        };

        // 2026-11-25 설계 §2.2. FormatLine을 호출하는 화면이 없거나 옛 훈련 카드에서만 읽는 줄입니다.
        private static readonly HashSet<string> ExcludedOfferLines = new(StringComparer.Ordinal)
        {
            "UnitDetails", "TrainingEmpty", "TrainingTraitPrompt", "TrainingMaxRank",
            "TrainingDetails", "TrainingRank", "TrainingUnitTraits", "TrainingUnitNoTrait"
        };

        private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
        {
            ["displayName"] = "이름", ["description"] = "설명", ["descriptionTemplate"] = "효과 설명",
            ["additionalEffectDescription"] = "추가 효과 설명", ["growthName"] = "성장 이름", ["growthDescription"] = "성장 설명",
            ["rankDescriptionFormat"] = "등급별 효과 설명", ["trailDescription"] = "흔적 설명",
            ["effectText"] = "발동 효과 문구", ["overrideText"] = "발동 표시 문구",
            ["eventName"] = "이벤트 이름", ["eventDescription"] = "이벤트 설명", ["goldFormat"] = "보유 골드 문구",
            ["priceFormat"] = "가격 문구", ["selectButtonText"] = "선택 버튼", ["completedButtonText"] = "완료 버튼",
            ["unavailableButtonText"] = "이용 불가 버튼", ["exitButtonText"] = "나가기 버튼", ["format"] = "표시 문구",
            ["defaultErrorText"] = "기본 오류 안내", ["text"] = "문구", ["explanationText"] = "튜토리얼 설명",
            ["practiceGuideText"] = "실습 안내", ["blockedInputText"] = "입력 제한 안내",
            ["friendlyFireDescription"] = "아군 피해 설명", ["lobbedDescription"] = "곡사 설명",
            ["warningDisplayName"] = "경고 이름", ["warningDescription"] = "경고 설명", ["headDescription"] = "사슬 머리 설명",
            ["waveDisplayName"] = "음파 이름", ["waveWarningDescription"] = "음파 경고 설명",
            ["roarDisplayName"] = "포효 이름", ["roarWarningDescription"] = "포효 경고 설명",
            ["tailDisplayName"] = "꼬리 이름", ["tailDescription"] = "꼬리 설명", ["flameDisplayName"] = "불길 이름",
            ["flameDescription"] = "불길 설명", ["blackDescription"] = "검은 불꽃 설명", ["whiteDescription"] = "흰 불꽃 설명",
            ["shortTitle"] = "짧은 제목", ["category"] = "분류", ["summary"] = "요약", ["effectNote"] = "효과 안내",
            ["lines"] = "표시 줄", ["errors"] = "오류", ["steps"] = "단계", ["upgrades"] = "강화",
            ["activationTexts"] = "발동", ["activations"] = "발동"
        };

        internal static string CategoryFor(string typeName)
        {
            foreach (var group in Groups)
                if (Array.IndexOf(group.Types, typeName) >= 0)
                    return group.Name;
            return Other;
        }

        internal static string CategoryTitle(string category) =>
            Titles.TryGetValue(category, out string title) ? title : category;

        internal static string FieldLabel(string name, string fallback) =>
            Labels.TryGetValue(name, out string label) ? label : fallback;

        internal static bool IsExcluded(string typeName, string path, string kind)
        {
            return ExcludedFields.Contains((typeName, path)) ||
                (typeName == "StageOfferTextDataSO" && path.StartsWith("stageOfferTextData.lines.Array.data[", StringComparison.Ordinal)
                && ExcludedOfferLines.Contains(kind));
        }
    }
}
