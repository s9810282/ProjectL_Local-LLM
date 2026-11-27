using System;
using System.Globalization;
using System.Text.RegularExpressions;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Trait.Item;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Enhancements;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Descriptions.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>같은 SO 문장에 게시된 등급 수치를 넣고, 다음 등급의 달라진 값만 강조합니다.</summary>
    internal static class TrainingRankDescription
    {
        private const string BetterColor = "#007A1F";
        private const string WorseColor = "#B6342A";
        private const string ActivationThresholdColor = "#8A6500";
        private static readonly Regex ParagraphBreaks = new(@"\n[ \t\n]*\n");

        internal static string Format(TraitVisualData visual, TraitRankValues values, TraitSpec settings,
            StageOfferTextData text, TraitRankValues comparedTo = null)
        {
            if (visual == null || values == null || visual.Key != values.Key ||
                settings == null || settings.TraitKey != values.Key || comparedTo != null && comparedTo.Key != values.Key)
                throw new InvalidOperationException("[TrainingRankDescription] 외형·등급·특성 설정의 키가 같아야 합니다.");
            if (string.IsNullOrWhiteSpace(visual.RankDescriptionFormat))
                throw new InvalidOperationException($"[TrainingRankDescription] {visual.Key}의 rankDescriptionFormat이 필요합니다.");

            string effect = string.Empty;
            if (TrainingTraitValueBindings.TryGet(values.Key, out TrainingTraitValueBinding effectBinding))
            {
                bool enabled = effectBinding.ReadEffect(values);
                effect = text.FormatLine(enabled ? StageOfferLineKind.TrainingEffectEnabled : StageOfferLineKind.TrainingEffectDisabled);
                if (comparedTo != null && enabled != effectBinding.ReadEffect(comparedTo))
                    effect = ColorValue(effect, enabled);
            }
            string template = visual.RankDescriptionFormat
                .Replace("{0}", Number(values.Amount, comparedTo?.Amount, visual.RankAmountHigherIsBetter,
                    visual.RankAmountIsActivationThreshold))
                .Replace("{1}", Number(values.SecondAmount ?? 0, comparedTo?.SecondAmount, visual.RankSecondAmountHigherIsBetter))
                .Replace("{2}", effect).Replace("\\n", "\n").Replace("\r\n", "\n");
            template = ParagraphBreaks.Replace(template, "\n").Trim();
            string context = $"TraitVisual.{visual.Key}.RankDescriptionFormat";
            return TraitDescriptionBindings.TryGet(visual.Key, out var binding)
                ? binding.Prepare(context, template).Format(settings)
                : new DescriptionTemplate<TraitSpec>(context, template).Format(settings);
        }

        private static string Number(int value, int? previous, bool higherIsBetter, bool isActivationThreshold = false)
        {
            string number = value.ToString(CultureInfo.InvariantCulture);
            if (!previous.HasValue || value == previous.Value)
                return number;

            if (isActivationThreshold)
                return $"<color={ActivationThresholdColor}><b>{number}</b></color>";

            return ColorValue(number, (value > previous.Value) == higherIsBetter);
        }

        private static string ColorValue(string value, bool better) => better
            ? $"<color={BetterColor}><b>{value}</b></color>"
            : $"<color={WorseColor}>{value}</color>";
    }
}
