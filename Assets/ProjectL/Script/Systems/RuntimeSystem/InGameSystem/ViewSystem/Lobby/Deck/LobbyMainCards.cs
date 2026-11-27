using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby.Deck
{
    /// <summary>
    /// Core 메인 후보의 시작 정보와 View 외형을 덱 팝업 카드로 바꿉니다.
    /// 이름·아이콘은 View DB의 유닛·병종 외형에서 읽고, 후보 자격은 받은 키 목록 그대로입니다.
    /// </summary>
    internal static class LobbyMainCards
    {
        /// <summary>
        /// 후보마다 카드 하나를 같은 순서로 만듭니다. 외형 행이 없으면 표가 원인 키를 담은 예외를 던지고,
        /// 정보 아이콘이 없으면 구성 오류로 멈춥니다. 카드가 아이콘을 쓰는 순간이 여기라서입니다. 모델 프리팹은 쓰는 순간
        /// (씬 시작의 첫 표시·메인 교체) <see cref="LobbyViewScene"/>이 검사합니다(로비 리팩토링 3차 설계 LR3-9).
        /// 덱 팝업 Factory가 연결마다 한 번 부릅니다.
        /// </summary>
        internal static IReadOnlyList<LobbyDeckCardContent> Build(IReadOnlyList<RunStartMainCandidate> candidates,
            LobbyDeckServices deck)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            if (deck == null) throw new ArgumentNullException(nameof(deck));
            var cards = new LobbyDeckCardContent[candidates.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                var candidate = candidates[i];
                EntityKey key = candidate.Key;
                UnitVisualData visual = deck.UnitVisuals(key)
                    ?? throw new InvalidOperationException($"[Lobby] 메인 후보 {key}의 유닛 외형이 없습니다.");
                if (visual.InfoIcon == null)
                    throw new InvalidOperationException($"[Lobby] 메인 후보 {key}의 유닛 외형에 정보 아이콘(infoIcon)이 없습니다.");
                var preview = deck.MainStats.GetStartingPreview(key);
                var categoryIcon = deck.CategoryVisuals.GetCategoryVisual(preview.Stats.CombatCategoryKey).BlackIcon;
                var abilities = UnitCardTraitContent.Create(deck.TraitVisuals, preview);
                var traits = ReadTraits(abilities);
                LobbyDeckAbilityContent skill = default;
                if (candidate.ActiveSkill != PlayerSkillKey.None)
                {
                    var look = deck.SkillVisuals.Get(candidate.ActiveSkill, PlayerSkillUpgradeKey.None);
                    skill = new LobbyDeckAbilityContent(look.Icon, look.DisplayName, look.Description);
                    abilities = UnitCardTraitContent.WithPlayerSkill(abilities, look, PlayerSkillUpgradeKey.None);
                }
                var info = UnitInfoContent.FromStats(preview, visual, abilities);
                cards[i] = new LobbyDeckCardContent(preview, info, traits, skill, categoryIcon);
            }
            return Array.AsReadOnly(cards);
        }

        private static LobbyDeckAbilityContent ReadTraits(UnitCardTraitContent[] abilities)
        {
            var traits = abilities.Where(ability => ability.Origin == TraitOrigin.Unit).ToArray();
            if (traits.Length == 0)
                return default;

            var first = traits[0];
            if (traits.Length == 1)
                return new LobbyDeckAbilityContent(first.Icon, first.Name, first.Description);

            string titles = string.Join(" · ", traits.Select(trait => trait.Name));
            string descriptions = string.Join("\n\n", traits.Select(trait =>
                $"{trait.Name}\n{trait.Description}".TrimEnd()));
            return new LobbyDeckAbilityContent(first.Icon, titles, descriptions);
        }

    }
}
