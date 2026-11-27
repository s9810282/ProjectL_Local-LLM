using System;
using System.Collections.Generic;
using System.Globalization;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.TraitGrowthView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Enhancements;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Descriptions.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.TraitGrowth
{
    /// <summary>
    /// 증강 제안과 View 외형·글을 공통 레이아웃 값으로 바꿉니다. 설명의 수치는 읽기 전용 설정을 사용합니다.
    /// 카드 수와 순서는 제안 그대로이며 채우거나 거르지 않습니다. 모델 하나를 다시 채워 씁니다.
    /// </summary>
    internal sealed class TraitGrowthPopupModelBuilder
    {
        private readonly IUnitVisualTableQuery _units;
        private readonly ITraitVisualTableQuery _traits;
        private readonly ICharacterBufferReadSink _characters;
        private readonly IStageOfferTextTableQuery _texts;
        private readonly ITraitGrowthDescriptionReadSink _settings;
        private readonly StageOfferPopupModel _model = new();

        internal TraitGrowthPopupModelBuilder(IUnitVisualTableQuery units, ITraitVisualTableQuery traits,
            ICharacterBufferReadSink characters, IStageOfferTextTableQuery texts, ITraitGrowthDescriptionReadSink settings)
        {
            _units = units ?? throw new ArgumentNullException(nameof(units));
            _traits = traits ?? throw new ArgumentNullException(nameof(traits));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        internal StageOfferPopupModel Offer(TraitGrowthOffer offer)
        {
            if (offer == null) throw new ArgumentNullException(nameof(offer));
            StageOfferTextData text = _texts.TraitGrowth;
            // 유닛을 모르면 대상 안내와 얼굴을 생략합니다. 유닛은 아는데 외형 행이 없으면 예외입니다(팝업마다 같은 정책, 평가 N-23).
            OwnedCharacterRecord record = _characters.TryGetOwned(offer.OwnedId, out var owned) ? owned : null;
            UnitVisualData visual = null;
            if (record != null && !_units.TryGetUnitVisual(record.CharacterKey, out visual))
                throw new KeyNotFoundException($"[TraitGrowthPopup] 유닛 외형이 등록되지 않았습니다: {record.CharacterKey}");
            // 골드를 쓰지 않고 반드시 골라야 하므로 골드 칸과 나가기를 끕니다(R4).
            _model.Reset(text.EventName, SelectionPrompt(text, offer, record, visual), string.Empty, false, false);
            // 얼굴은 덱 편집·유닛 카드와 같은 유닛 외형 InfoIcon입니다(비어 있으면 얼굴 칸이 꺼집니다).
            _model.SetPortrait(visual?.InfoIcon, offer.OwnedId);
            for (int i = 0; i < offer.Choices.Count; i++)
                _model.Add(Card(text, offer.Choices[i]));
            return _model;
        }

        /// <summary>다음 제안을 준비하는 동안의 화면입니다. 카드와 대상 안내 없이 제목만 보입니다.</summary>
        internal StageOfferPopupModel Preparing()
        {
            StageOfferTextData text = _texts.TraitGrowth;
            _model.Reset(text.EventName, string.Empty, string.Empty, false, false);
            return _model;
        }

        /// <summary>Core 실패 사유의 안내 글입니다. 옛 요청을 자동으로 다시 보내지 않으므로 다시 고르라고 안내합니다(설계 §14 TG4).</summary>
        internal string ErrorText(TraitGrowthFailureReason reason) => _texts.TraitGrowth.ErrorOf(ErrorOf(reason));

        private static StageOfferErrorKind ErrorOf(TraitGrowthFailureReason reason)
        {
            switch (reason)
            {
                case TraitGrowthFailureReason.NotCandidate:
                case TraitGrowthFailureReason.StaleOffer:
                case TraitGrowthFailureReason.NotOwned:
                case TraitGrowthFailureReason.NotUnlocked:
                case TraitGrowthFailureReason.SourceChanged:
                    return StageOfferErrorKind.SelectionChanged;
                case TraitGrowthFailureReason.InBattle:
                case TraitGrowthFailureReason.RunEnded:
                    return StageOfferErrorKind.CannotChooseNow;
                default:
                    return StageOfferErrorKind.None; // 사유별 글이 없어 기본 글입니다.
            }
        }

        private StageOfferCardContent Card(StageOfferTextData text, TraitGrowthChoice choice)
        {
            // 외형 행이 없으면 멈춥니다(Q-TG4 A). 후보 풀에 넣는 특성마다 외형 행이 필요합니다.
            if (!_traits.TryGetTraitVisual(choice.TraitKey, out var visual))
                throw new InvalidOperationException($"[TraitGrowthPopup] 특성 외형 행이 없습니다: {choice.TraitKey}");
            // 증강은 돈을 쓰지 않아 가격을 비웁니다(가격 글·그림이 꺼집니다).
            bool enhanced = choice.Kind == TraitGrowthKind.Enhance;
            string name = enhanced ? visual.EnhancedGrowthName : visual.GrowthName;
            var values = _settings.Get(choice.TraitKey);
            var source = enhanced ? values.Enhanced : values.Normal;
            string template = enhanced ? visual.EnhancedGrowthDescription : visual.GrowthDescription;
            if (source is BleedingTraitSpec bleeding && template.Contains("{등급별중첩당출혈피해}"))
                template = template.Replace("{등급별중첩당출혈피해}", BleedingDamageByRank(bleeding, values));
            string description = name == null && string.IsNullOrEmpty(template)
                ? TraitDescriptionFormatter.Format(visual, source)
                : TraitDescriptionFormatter.FormatGrowth(choice.TraitKey, template, source, enhanced);
            return new StageOfferCardContent(visual.Icon, name ?? choice.Name, string.Empty, description,
                text.SelectButtonText, true, false, KindLabel(text, choice.Kind));
        }

        private static string BleedingDamageByRank(BleedingTraitSpec bleeding, TraitGrowthDescriptionValues values)
        {
            string damage = bleeding.DamagePerStack.ToString(CultureInfo.InvariantCulture);
            if (values.Rank2 != null)
                damage += "/" + values.Rank2.Amount.ToString(CultureInfo.InvariantCulture);
            if (values.Rank3 != null)
                damage += "/" + values.Rank3.Amount.ToString(CultureInfo.InvariantCulture);
            return damage;
        }

        // 선택에 필요한 대상 유닛·레벨·종류만 표시합니다. 일반 설명은 붙이지 않습니다.
        private static string SelectionPrompt(StageOfferTextData text, TraitGrowthOffer offer, OwnedCharacterRecord record,
            UnitVisualData visual)
        {
            if (record == null) return string.Empty;
            string name = visual.DisplayName;
            return text.FormatLine(StageOfferLineKind.TraitGrowthHeader, name, record.Level, KindLabel(text, offer.Kind));
        }

        private static string KindLabel(StageOfferTextData text, TraitGrowthKind kind) => text.FormatLine(
            kind == TraitGrowthKind.Enhance ? StageOfferLineKind.TraitEnhanceLabel : StageOfferLineKind.TraitAcquireLabel);
    }
}
