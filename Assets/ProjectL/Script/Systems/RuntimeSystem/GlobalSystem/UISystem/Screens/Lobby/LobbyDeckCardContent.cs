using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby
{
    /// <summary>로비 덱 카드에 필요한 표현 값입니다.</summary>
    public sealed class LobbyDeckCardContent
    {
        public LobbyDeckCardContent(EntityKey key, string displayName, Sprite icon)
        {
            Key = key;
            DisplayName = displayName ?? string.Empty;
            Icon = icon;
        }

        internal LobbyDeckCardContent(OwnedCharacterStatsSnapshot preview, UnitInfoContent infoContent,
            LobbyDeckAbilityContent uniqueTrait, LobbyDeckAbilityContent activeSkill, Sprite categoryIcon)
            : this(preview.CharacterKey, infoContent.Name, infoContent.Portrait)
        {
            UniqueTrait = uniqueTrait;
            ActiveSkill = activeSkill;
            InfoContent = infoContent;
            Preview = preview;
            CategoryIcon = categoryIcon;
        }

        public EntityKey Key { get; }
        public string DisplayName { get; }
        public Sprite Icon { get; }
        internal Sprite CategoryIcon { get; }
        internal LobbyDeckAbilityContent UniqueTrait { get; }
        internal LobbyDeckAbilityContent ActiveSkill { get; }
        internal UnitInfoContent InfoContent { get; }
        internal OwnedCharacterStatsSnapshot Preview { get; }
    }

    internal readonly struct LobbyDeckAbilityContent
    {
        internal LobbyDeckAbilityContent(Sprite icon, string title, string description)
        {
            Icon = icon;
            Title = title;
            Description = description;
        }

        internal Sprite Icon { get; }
        internal string Title { get; }
        internal string Description { get; }
    }
}
