using System;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    internal sealed partial class GameTextUsage
    {
        private void AddHover(string subject, string action)
        {
            bool name = _field.EndsWith("Name", StringComparison.Ordinal);
            Add("전투 › 칸에 마우스 올리기 › " + subject, action, image: EnvironmentImage,
                caption: "배치 예시 · 벽의 칸 설명 상자",
                highlight: name ? new Rect(.524f, .645f, .166f, .041f) : new Rect(.521f, .691f, .173f, .083f));
        }

        private void ReadEnvironment()
        {
            string subject;
            switch (_row.TypeName)
            {
                case "TerrainVisualDataSO": subject = "지형"; break;
                case "ObjectVisualDataSO": subject = "오브젝트"; break;
                case "PlatformVisualDataSO": subject = "이동 플랫폼"; break;
                case "HaboobVisualDataSO": subject = "하붑"; break;
                case "RockfallVisualDataSO": subject = "낙석 경고"; break;
                case "LavaEruptionVisualDataSO": subject = "용암 분출 경고"; break;
                case "LavaChainVisualDataSO":
                    subject = _field == "headDescription" ? "용암 사슬 머리" : _field == "warningDescription" ? "용암 사슬 경고" : "용암 사슬";
                    break;
                case "MeteorVisualDataSO":
                    subject = _field is "flameDisplayName" or "flameDescription" ? "메테오 잔불" : "메테오 낙하 경고";
                    break;
                case "WhiteFlameVisualDataSO":
                    subject = _field == "whiteDescription" ? "백염의 흰 불꽃" : _field == "blackDescription" ? "백염의 검은 불꽃" : "백염";
                    break;
                case "Stage1BossVisualDataSO":
                    subject = _field.StartsWith("wave", StringComparison.Ordinal) ? "1장 보스 음파 경고" : "1장 보스 포효 경고";
                    break;
                case "TailBossVisualDataSO":
                    subject = _field.StartsWith("tail", StringComparison.Ordinal) ? "2장 보스 꼬리" : "2장 보스 지형 분쇄 경고";
                    break;
                case "RailwayVisualDataSO":
                    if (_field == "warningDescription")
                    {
                        AddHover("열차 접근", "열차 접근 경고가 뜬 동안 선로 칸을 가리킵니다.");
                        Add("전투 › 열차 접근 알림", "열차가 선로를 지나기 전 화면에 잠시 나타나는 경고입니다.");
                    }
                    return;
                default: return;
            }

            if (_field == "description" || _field.EndsWith("Description", StringComparison.Ordinal) || _field.EndsWith("Name", StringComparison.Ordinal))
                AddHover(subject, "전투 중 " + subject + "에 해당하는 칸을 가리키면 설명 상자에 나옵니다.");
            if (_field == "displayName" && (_row.TypeName is "RockfallVisualDataSO" or "WhiteFlameVisualDataSO" or "LavaEruptionVisualDataSO" or "TerrainVisualDataSO"))
                AddStatusSource();
        }

        private void ReadStageOffer()
        {
            string target = EnumAt("stageOfferTextData.target");
            if (target is not ("Stage" or "Training" or "TraitGrowth" or "Info")) return;
            bool training = target == "Training";
            bool growth = target == "TraitGrowth";
            if (!growth && (_field is "eventName" or "eventDescription"))
                Add("스테이지 선택 › 노드 설명", "지도에서 이 글 묶음에 해당하는 노드 위에 마우스를 놓으면 " +
                    (_field == "eventName" ? "제목이" : "본문이") + " 표시됩니다.");
            if (target == "Info" || _field == "eventDescription")
                return;

            string screen = training ? "훈련소" : growth ? "레벨업 증강 선택" : "상점·회복";
            string image = training ? TrainingImage : growth ? null : OfferImage;
            string caption = training ? TrainingCaption : growth ? null : OfferCaption;
            string section;
            string instruction;
            Rect region = default;
            switch (_field)
            {
                case "eventName":
                    section = "화면 제목";
                    instruction = "해당 화면을 열면 두루마리 맨 위에 나옵니다.";
                    if (!growth)
                        region = training ? new Rect(.435f, .245f, .13f, .045f) : new Rect(.397f, .148f, .19f, .067f);
                    break;
                case "exitButtonText" when !growth:
                    section = "떠나기 버튼";
                    instruction = "해당 스테이지를 끝낼 수 있을 때 표시하는 나가기 버튼입니다.";
                    region = training ? new Rect(.15f, .82f, .13f, .054f) : new Rect(.70f, .814f, .126f, .08f);
                    break;
                case "goldFormat" when !growth:
                    section = "보유 골드";
                    instruction = "두루마리 아래쪽에서 현재 보유 골드를 확인합니다.";
                    region = training ? new Rect(.34f, .821f, .15f, .046f) : new Rect(.16f, .827f, .17f, .072f);
                    break;
                case "priceFormat" when !growth:
                    section = training ? "강화 비용" : "선택 비용";
                    instruction = "강화할 특성이나 구매·회복 선택지의 가격을 표시합니다.";
                    if (!training) region = new Rect(.215f, .533f, .11f, .047f);
                    break;
                case "selectButtonText" when !training:
                case "completedButtonText" when !growth:
                case "unavailableButtonText" when !growth:
                    section = "선택 상태";
                    instruction = _field switch
                    {
                        "selectButtonText" => "선택 가능한 카드의 버튼 글입니다.",
                        "completedButtonText" => "선택을 완료한 뒤 버튼 또는 결과 상태에 나옵니다.",
                        _ => "해당 선택지가 비활성 상태를 표시하도록 설정된 경우에 나옵니다."
                    };
                    break;
                case "format":
                    section = OfferLinePlacement(_row.ArrayKind);
                    if (section == null) return;
                    instruction = "이 화면에서 " + section + "에 값을 채워 표시합니다.";
                    break;
                case "defaultErrorText":
                case "text" when _row.Path.Contains(".errors."):
                    section = "오류 안내";
                    instruction = _field == "defaultErrorText" ? "행동이 거절되고 개별 오류에 해당하는 글이 없을 때 표시합니다." :
                        "이 선택을 실행했을 때 해당 오류 사유가 반환되면 화면에 나타납니다. " + _row.ArrayKind;
                    image = null;
                    caption = null;
                    break;
                default: return;
            }
            Add("스테이지 선택 › " + screen + " › " + section, instruction, image: image, caption: caption, highlight: region);
        }

        private static string OfferLinePlacement(string kind) => kind switch
        {
            "UnitLevel" => "고용 카드의 유닛 레벨",
            "UnitOwnedCount" => "고용 카드의 보유 수",
            "ItemDetails" => "아이템 카드의 효과 설명",
            "RecoveryProjected" => "회복 카드의 예상 회복량",
            "RecoveryMaxHealthProjected" => "회복 카드의 예상 최대 체력 증가량",
            "TraitGrowthHeader" => "증강 선택 화면 위의 대상·레벨 안내",
            "TraitAcquireLabel" => "증강 카드의 획득 표시",
            "TraitEnhanceLabel" => "증강 카드의 강화 표시",
            "TrainingPrompt" => "훈련소 제목 아래 안내",
            "TrainingRosterHeader" => "보유 유닛 목록 제목",
            "TrainingUnitLevel" => "보유 유닛 목록의 레벨",
            "TrainingSelectTraitHeader" => "강화할 특성 선택 제목",
            "TrainingEmptySlot" => "보유하지 않은 특성 칸",
            "TrainingCurrentHeader" => "현재 효과 열 제목",
            "TrainingNextHeader" => "강화 후 효과 열 제목",
            "TrainingChooseTrait" => "효과 비교 전 특성 선택 안내",
            "TrainingUpgradeLabel" => "구매 전 강화 버튼",
            "TrainingEffectEnabled" => "해당 등급에서 활성인 효과 설명",
            "TrainingEffectDisabled" => "해당 등급에서 비활성인 효과 설명",
            _ => null
        };

        private void ReadTutorial()
        {
            switch (_field)
            {
                case "explanationText":
                    Add("전투 튜토리얼 › 단계 설명", "이 단계의 설명 상자가 열릴 때 본문으로 표시됩니다.");
                    break;
                case "practiceGuideText":
                    Add("전투 튜토리얼 › 실습 안내", "실습 단계가 시작되면 오른쪽 위의 안내를 읽습니다.",
                        image: Images + "combat-tutorial.png", caption: "배치 예시 · 공격 실습 안내",
                        highlight: new Rect(.447f, .115f, .53f, .132f));
                    break;
                case "blockedInputText":
                    Add("전투 튜토리얼 › 제한된 조작 안내", "해당 단계에서 허용하지 않은 조작을 시도하면 표시됩니다.");
                    break;
            }
        }

        private void ReadSkill()
        {
            const string basic = "playerSkillVisualData";
            int upgradeEnd = _row.Path.IndexOf(']');
            bool upgraded = upgradeEnd >= 0 && _row.Path.StartsWith(basic + ".upgrades.Array.data[", StringComparison.Ordinal);
            string input = upgraded ? _row.Path.Substring(0, upgradeEnd + 1) : basic;
            Sprite icon = SpriteAt(basic + ".icon");
            Sprite cardIcon = SpriteAt(input + ".comparison.illustration") ?? icon;
            bool comparison = _row.Path.StartsWith(input + ".comparison.", StringComparison.Ordinal);
            string card = upgraded ? "강화 후보" : "현재 스킬";
            string condition = upgraded ? "해당 강화가 확정된 여정에서 " : "기본 스킬을 사용할 때 ";
            if (!comparison && (_field is "displayName" or "description"))
            {
                Add("전투 › 행동 패널 › 스킬 버튼", condition + "메인 캐릭터의 스킬 버튼을 가리키면 표시됩니다.", icon);
                Add("유닛 정보 › 메인 캐릭터 › 액티브 스킬", condition + "메인 캐릭터의 유닛 정보를 열어 스킬 카드의 제목과 설명을 확인합니다.", cardIcon);
                if (!upgraded) Add("로비 › 메인 캐릭터 선택 › 스킬", "로비에서 해당 메인 캐릭터를 선택해 스킬 정보를 확인합니다.", cardIcon);
                string instruction = _field == "displayName"
                    ? (upgraded ? "후보에 짧은 제목이 없으면 이 이름을 표시합니다." : "화면 왼쪽의 현재 스킬 카드에 표시됩니다.")
                    : "카드에 별도 요약이 없으면 이 설명을 표시합니다.";
                Add("스킬 강화 › " + card, instruction, cardIcon);
                return;
            }
            if (!comparison) return;
            string section = _field switch
            {
                "shortTitle" => "제목",
                "category" => "분류 띠",
                "summary" => "효과 본문",
                "effectNote" => "하단 효과 문구",
                _ => null
            };
            if (section == null) return;
            bool baseAsBranch = !upgraded && (_field is "shortTitle" or "category");
            if (baseAsBranch) card = "강화 후보";
            string when = baseAsBranch
                ? "이 강화의 외형 줄이 없어 기본 비교 데이터를 사용할 때 후보 카드에 표시됩니다."
                : "보스 격파 보상을 받고 스킬 강화 화면을 열면 이 카드에 표시됩니다.";
            Add("스킬 강화 › " + card + " › " + section, when, cardIcon);
        }
    }
}
