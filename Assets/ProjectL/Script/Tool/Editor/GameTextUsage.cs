using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    internal sealed class GameTextUsageSite
    {
        internal string Title { get; }
        internal string Instruction { get; }
        internal string ImagePath { get; }
        internal string Caption { get; }
        internal Rect Highlight { get; }
        internal Sprite Icon { get; }

        internal GameTextUsageSite(string title, string instruction, string imagePath, string caption, Rect highlight, Sprite icon)
        {
            Title = title;
            Instruction = instruction;
            ImagePath = imagePath;
            Caption = caption;
            Highlight = highlight;
            Icon = icon;
        }
    }

    /// <summary>선택한 직렬화 칸을 읽는 화면과 캡처 속 위치입니다. 게임 SO는 조회만 합니다.</summary>
    internal sealed partial class GameTextUsage
    {
        private const string Images = "docs/ui-guide/assets/";
        private const string UnitImage = Images + "unit-info.png";
        private const string TrainingImage = Images + "training.png";
        private const string OfferImage = Images + "shop.png";
        private const string EnvironmentImage = Images + "environment.png";
        private const string UnitCaption = "배치 예시 · 웨이드의 유닛 정보";
        private const string TrainingCaption = "배치 예시 · 훈련소의 유닛 선택 화면";
        private const string OfferCaption = "배치 예시 · 공용 선택 카드를 사용하는 용병 고용소";

        private readonly GameTextRow _row;
        private readonly SerializedObject _asset;
        private readonly string _field;
        private readonly List<GameTextUsageSite> _sites = new();

        private GameTextUsage(GameTextRow row, SerializedObject asset)
        {
            _row = row;
            _asset = asset;
            _field = row.Path.Substring(row.Path.LastIndexOf('.') + 1);
        }

        internal static IReadOnlyList<GameTextUsageSite> For(GameTextRow row, IReadOnlyList<GameTextRow> catalog)
        {
            if (row == null || row.Asset == null)
                return Array.Empty<GameTextUsageSite>();

            using var asset = new SerializedObject(row.Asset);
            var usage = new GameTextUsage(row, asset);
            usage.ReadSites(catalog);
            return usage._sites;
        }

        private void Add(string title, string instruction, Sprite icon = null, string image = null, string caption = null, Rect highlight = default)
        {
            _sites.Add(new GameTextUsageSite(title, instruction, image, caption, highlight, icon));
        }

        private Sprite SpriteAt(string path) => _asset.FindProperty(path)?.objectReferenceValue as Sprite;

        private string EnumAt(string path)
        {
            SerializedProperty value = _asset.FindProperty(path);
            if (value == null || value.propertyType != SerializedPropertyType.Enum)
                return string.Empty;
            int i = value.enumValueIndex;
            string[] names = value.enumNames;
            return i >= 0 && i < names.Length ? names[i] : string.Empty;
        }

        // 상품 이름은 InGame SO, 카드 그림은 같은 아이템 키로 조회하는 View SO에 있습니다.
        private Sprite ReadShopIcon(IReadOnlyList<GameTextRow> catalog)
        {
            int? key = _asset.FindProperty("key")?.intValue;
            if (catalog == null || !key.HasValue) return null;
            foreach (GameTextRow row in catalog)
            {
                if (row.TypeName != "ConsumableItemVisualDataSO" || row.Path != "consumableItemVisualData.displayName" || row.Asset == null)
                    continue;
                using var visual = new SerializedObject(row.Asset);
                if (visual.FindProperty("consumableItemVisualData.itemKey")?.intValue == key.Value)
                    return visual.FindProperty("consumableItemVisualData.icon")?.objectReferenceValue as Sprite;
            }
            return null;
        }

        private void ReadSites(IReadOnlyList<GameTextRow> catalog)
        {
            switch (_row.TypeName)
            {
                case "TraitVisualDataSO": ReadTrait(); break;
                case "UnitVisualDataSO": ReadUnit(); break;
                case "UnitStatusVisualDataSO": ReadStatus(); break;
                case "ConsumableItemDataSO":
                    if (_field == "displayName")
                        Add("스테이지 선택 › 소모품 상점 › 상품 이름", "상점에 이 아이템이 등장했을 때 카드 그림 아래에 표시됩니다.",
                            ReadShopIcon(catalog), OfferImage, OfferCaption, new Rect(.195f, .49f, .13f, .045f));
                    break;
                case "ConsumableItemVisualDataSO": ReadItemVisual(); break;
                case "ArtifactViewDataSO":
                    if (_field is "displayName" or "description")
                        Add("아티팩트 › 상세 정보", "아티팩트 보드에서 이 아티팩트를 가리키거나 선택해 이름과 효과 설명을 확인합니다.");
                    break;
                case "StageOfferTextDataSO": ReadStageOffer(); break;
                case "RecoveryOptionVisualDataSO":
                    if (_field is "displayName" or "description")
                        Add("스테이지 선택 › 회복 › 선택 카드", "회복 스테이지에 들어가 이 선택지의 " + (_field == "displayName" ? "제목을 확인합니다." : "효과와 예상 결과를 읽습니다."),
                            SpriteAt("recoveryOptionVisualData.icon"), OfferImage, OfferCaption);
                    break;
                case "TutorialDefinitionDataSO": ReadTutorial(); break;
                case "PlayerSkillVisualDataSO": ReadSkill(); break;
                case "CategoryVisualDataSO":
                    if (_field == "lobbedDescription")
                        Add("전투 › 유닛 정보 › 곡사", "곡사가 있는 캐논 유닛을 선택한 뒤 곡사 아이콘을 가리킵니다. 캐논 병종의 설정을 사용합니다.",
                            SpriteAt("categoryVisualData.lobbedIcon") ?? SpriteAt("categoryVisualData.whiteIcon"));
                    break;
                case "BossPatternVisualDataSO": ReadBossPattern(); break;
                default: ReadEnvironment(); break;
            }
        }

        private void ReadTrait()
        {
            Sprite icon = SpriteAt("traitVisualData.icon");
            switch (_field)
            {
                case "displayName":
                case "description":
                case "additionalEffectDescription":
                    bool title = _field == "displayName";
                    string instruction = "이 특성을 보유한 유닛의 정보 버튼을 열고 특성 카드에서 " + (title ? "이름을 봅니다." : "제목 아래의 설명을 읽습니다.");
                    if (_field == "additionalEffectDescription")
                        instruction += " 먼지 연막 또는 희생의 추가 효과가 켜진 경우에만 기본 본문 뒤에 붙습니다.";
                    Add("덱 편집·출전 › 유닛 정보 › 특성", instruction, icon, UnitImage, UnitCaption,
                        title ? new Rect(.507f, .333f, .16f, .041f) : new Rect(.506f, .38f, .28f, .064f));
                    Add("전투 › 선택 유닛 정보 › 특성 설명", "전장에서 해당 특성을 가진 유닛을 선택해 특성 칸의 정보를 확인합니다." +
                        (_field == "additionalEffectDescription" ? " 추가 효과 조건을 충족할 때 본문에 붙습니다." : ""), icon);
                    if (title)
                    {
                        AddStatusSource();
                        Add("전투 › 특성 발동 › 유닛 위 문구", "특성 이름을 사용하는 발동 표시가 있으면 유닛 위에 나옵니다.");
                    }
                    break;
                case "growthName":
                case "growthDescription":
                    Add("스테이지 선택 › 레벨업 증강 선택 › 획득 후보", "레벨업 후 이 특성이 일반 획득 후보로 나올 때 카드의 " +
                        (_field == "growthName" ? "제목입니다." : "효과 설명입니다."), icon);
                    if (_field == "growthName")
                        Add("스테이지 선택 › 훈련소 › 특성 선택", "유닛과 강화할 특성을 선택하면 특성 이름이 표시됩니다.",
                            icon, TrainingImage, TrainingCaption, new Rect(.393f, .44f, .46f, .2f));
                    break;
                case "rankDescriptionFormat":
                    Add("스테이지 선택 › 훈련소 › 현재·강화 후 효과", "유닛과 강화할 특성을 고르면 각 등급의 실제 값이 효과 비교 칸에 들어갑니다.",
                        icon, TrainingImage, TrainingCaption, new Rect(.397f, .644f, .453f, .158f));
                    break;
                case "trailDescription":
                    AddHover("먼지 연막", "먼지 연막 흔적이 남은 칸을 가리키면 해당 특성의 흔적 설명이 표시됩니다.");
                    break;
                case "overrideText":
                    if (_row.Path.Contains(".bodyText."))
                        Add("전투 › 특성 발동 › 유닛 위 문구", "이 발동 조건이 충족될 때 지정된 유닛 위에 잠시 표시되는 글입니다.");
                    break;
            }
        }

        private void ReadUnit()
        {
            string key = EnumAt("unitVisualData.key");
            bool structure = key.StartsWith("Structure_", StringComparison.Ordinal);
            if (_field != "displayName" && _field != "description") return;
            if (structure)
            {
                Add("전투 › 구조물 정보", "전장에서 해당 구조물을 선택하면 구조물 정보에 표시됩니다.", SpriteAt("unitVisualData.infoIcon"));
                if (key is "Structure_PowderBarrel" or "Structure_Supplies" or "Structure_Pillar")
                    AddHover("장애물", "이 외형을 사용하는 장애물 칸을 가리키면 표시됩니다.");
            }
            else if (_field == "displayName")
            {
                Sprite portrait = SpriteAt("unitVisualData.infoIcon");
                Add("전투 › 필드 유닛", "전장에서 해당 유닛의 이름이 표시될 때 사용합니다.");
                Add("덱 편집·출전 › 유닛 정보 › 이름", "보유 가능한 유닛의 정보 버튼을 열면 초상화 옆에 이름이 표시됩니다.", portrait,
                    UnitImage, UnitCaption, new Rect(.234f, .245f, .11f, .056f));
                Add("스테이지 선택 › 훈련소 › 보유 유닛", "훈련소의 보유 목록 또는 선택한 유닛의 이름에 표시됩니다.", portrait,
                    TrainingImage, TrainingCaption, new Rect(.161f, .38f, .189f, .094f));
            }
            else
                Add("전투 › 구조물·장애물 설명", "구조물이나 장애물 외형의 설명을 읽는 칸입니다. 일반 유닛 정보에서는 이 필드를 표시하지 않습니다.");
        }

        private void ReadStatus()
        {
            if (_field != "displayName" && _field != "descriptionTemplate") return;
            Sprite icon = SpriteAt("unitStatusVisualData.icon");
            Add("전투 › 필드 유닛 HUD › 상태 아이콘", "해당 상태에 걸린 유닛의 상태 아이콘을 가리켜 제목과 현재 수치가 들어간 설명을 확인합니다.", icon);
            Add("전투 › 선택 유닛 정보 › 상태 아이콘", "유닛을 선택한 뒤 정보창의 버프·디버프 아이콘을 가리킵니다.", icon);
        }

        private void AddStatusSource() =>
            Add("전투 › 상태 설명 › 효과 출처", "이 효과가 걸린 유닛의 상태 아이콘을 가리키면 설명 속 출처 이름에 표시됩니다.");

        private void ReadItemVisual()
        {
            Sprite icon = SpriteAt("consumableItemVisualData.icon");
            switch (_field)
            {
                case "displayName":
                    Add("가방 › 아이템 호버 › 이름", "가방에서 이 아이템을 가리키면 설명 상자의 제목에 나옵니다.", icon);
                    Add("전투 › 유닛 정보 › 장착 아이템", "장착 칸을 가리키면 설명 상자의 제목에 나옵니다.", icon);
                    Add("전투 › 소모품 발동 › 유닛 위 문구", "효과 문구가 등록된 소모품이 발동하면 유닛 위에 이름과 효과가 함께 표시됩니다.");
                    break;
                case "description":
                    Add("스테이지 선택 › 아이템 상점 › 카드 그림 호버", "해당 상품 카드의 그림 위에 마우스를 놓으면 표시됩니다.",
                        icon, OfferImage, OfferCaption, new Rect(.207f, .286f, .108f, .196f));
                    break;
                case "effectText":
                    Add("전투 › 소모품 발동 › 유닛 위 효과 문구", "이 효과가 발동할 때 적용된 수치가 유닛 위의 글에 들어갑니다.");
                    break;
            }
        }

        private void ReadBossPattern()
        {
            if (_field is not ("displayName" or "description" or "friendlyFireDescription")) return;
            string instruction = "전장에서 해당 보스를 선택해 정보창의 패턴 칸을 확인합니다.";
            if (_field == "friendlyFireDescription")
                instruction += " 그 패턴의 아군 피해가 켜졌을 때 본문에 추가됩니다.";
            if (_asset.FindProperty("bossPatternVisualData.hideInUnitInfo")?.boolValue == true)
                instruction += " 이 에셋은 현재 정보창에서 숨기도록 설정되어 있습니다.";
            Add("전투 › 보스 정보 › 패턴", instruction, SpriteAt("bossPatternVisualData.icon"));
        }
    }
}
