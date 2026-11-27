using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>훈련소 한 화면의 표시값입니다. 규칙 값은 Buffer에서 받은 값만 옮깁니다.</summary>
    internal sealed class TrainingScreenModel : StageOfferPopupModel
    {
        internal const int UnitCapacity = 7;
        internal const int TraitCapacity = 2;
        internal const int TraitSlotStart = UnitCapacity;
        internal const int UpgradeSlot = UnitCapacity + TraitCapacity;
        internal const int ExitSlot = UpgradeSlot + 1;
        internal readonly List<TrainingSelectionContent> Units = new();
        internal readonly List<TrainingSelectionContent> Traits = new();
        internal string RosterHeader;
        internal string TraitHeader;
        internal string CurrentHeader;
        internal string NextHeader;
        internal string SelectedUnitName;
        internal Sprite SelectedUnitIcon;
        internal string DetailTitle;
        internal string CurrentDescription;
        internal string NextDescription;
        internal string CurrentRank;
        internal string NextRank;
        internal string UpgradeLabel;
        internal string Price;
        internal bool CanUpgrade;
    }

    internal readonly struct TrainingSelectionContent
    {
        internal readonly Sprite Icon;
        internal readonly CharacterInstanceId OwnedId;
        internal readonly string Title;
        internal readonly string Subtitle;
        internal readonly string Rank;
        internal readonly bool Selected;
        internal readonly bool CanSelect;
        internal TrainingSelectionContent(Sprite icon, string title, string subtitle, string rank, bool selected, bool canSelect, CharacterInstanceId ownedId = default)
        {
            Icon = icon;
            OwnedId = ownedId;
            Title = title ?? string.Empty;
            Subtitle = subtitle ?? string.Empty;
            Rank = rank ?? string.Empty;
            Selected = selected;
            CanSelect = canSelect;
        }
    }
}
