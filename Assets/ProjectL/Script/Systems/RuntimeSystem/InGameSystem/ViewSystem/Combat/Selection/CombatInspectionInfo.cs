using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.ConsumableItem.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Selection
{
    /// <summary>정보창이 한 번 적용하는 불변 표시값입니다.</summary>
    internal sealed class CombatInspectionInfo
    {
        internal CombatInspectionInfo(CombatInspectionFacts facts, string name, string description, Sprite icon, CharacterInfoSection character)
        {
            Id = facts.Id;
            Name = name;
            Description = description;
            Icon = icon;
            Owner = facts.Owner;
            Health = facts.Health;
            MaxHealth = facts.MaxHealth;
            Shield = facts.Character?.TraitEffects.ActiveShieldTotal ?? 0;
            Character = character;
            StructureAttackPower = facts.StructureAttackPower;
        }
        internal EntityId Id { get; }
        internal string Name { get; }
        internal string Description { get; }
        internal Sprite Icon { get; }
        internal Owner Owner { get; }
        internal int Health { get; }
        internal int MaxHealth { get; }
        internal int Shield { get; }
        internal CharacterInfoSection Character { get; }
        internal int? StructureAttackPower { get; }
    }

    internal sealed class CharacterInfoSection
    {
        internal CharacterInfoSection(int? level, UnitCardTraitContent? featuredAbility, UnitCardTraitContent[] traits,
            bool hasBossPatternRows, IReadOnlyList<UnitHUDStatus> statuses, int attack, int defense,
            ConsumableItemVisualData item, bool itemConsumed)
        {
            Level = level;
            FeaturedAbility = featuredAbility;
            Traits = traits;
            HasBossPatternRows = hasBossPatternRows;
            Statuses = statuses;
            Attack = attack;
            Defense = defense;
            Item = item;
            ItemConsumed = itemConsumed;
        }
        internal int? Level { get; }
        internal UnitCardTraitContent? FeaturedAbility { get; }
        internal UnitCardTraitContent[] Traits { get; }
        internal bool HasBossPatternRows { get; }
        internal IReadOnlyList<UnitHUDStatus> Statuses { get; }
        internal int Attack { get; }
        internal int Defense { get; }
        internal ConsumableItemVisualData Item { get; }
        internal bool ItemConsumed { get; }
    }

    /// <summary>외형 의존성과 종류별 표시 변환을 정보창 밖에 둡니다. HP는 항상 입력 사실을 사용합니다.</summary>
    internal sealed class CombatInspectionInfoMapper
    {
        private readonly IUnitVisualTableQuery _units;
        private readonly ITraitVisualTableQuery _traits;
        private readonly ICategoryVisualTableQuery _categories;
        private readonly IPlayerSkillVisualTableQuery _playerSkills;
        private readonly CombatUnitStatuses _statuses;
        private readonly IConsumableItemVisualTableQuery _items;
        // 특성이 아닌 보스 패턴 줄입니다(보스 패턴 정보창 설계 BI5). 고른 유닛이 보스인지는 이 객체가 판단합니다.
        private readonly CombatBossPatternTexts _bossPatterns;
        internal CombatInspectionInfoMapper(IUnitVisualTableQuery units, ITraitVisualTableQuery traits,
            ICategoryVisualTableQuery categories, IPlayerSkillVisualTableQuery playerSkills, CombatUnitStatuses statuses,
            IConsumableItemVisualTableQuery items, CombatBossPatternTexts bossPatterns)
        {
            _units = units ?? throw new ArgumentNullException(nameof(units));
            _traits = traits ?? throw new ArgumentNullException(nameof(traits));
            _categories = categories ?? throw new ArgumentNullException(nameof(categories));
            _playerSkills = playerSkills ?? throw new ArgumentNullException(nameof(playerSkills));
            _statuses = statuses ?? throw new ArgumentNullException(nameof(statuses));
            _items = items ?? throw new ArgumentNullException(nameof(items));
            _bossPatterns = bossPatterns ?? throw new ArgumentNullException(nameof(bossPatterns));
        }
        /// <param name="tailBoss">2장 꼬리 보스 표시 사실입니다(같은 게시). 일반 전투면 null입니다.</param>
        /// <param name="rangeAnswer">고른 유닛과 일치하는 범위 답입니다. 1장 음파 보스 표시와 전투 공격 방식을 담습니다.</param>
        internal CombatInspectionInfo Map(CombatInspectionFacts facts, IReadOnlyList<OwnedCharacterRecord> owned,
            TraitSettingsSet settings, IReadOnlyList<OwnedCharacterStatsSnapshot> ownedStats,
            TailBossPresentation tailBoss, UnitAttackRangeResult? rangeAnswer, PlayerSkillBattleState playerSkill)
        {
            var visual = _units.GetUnitVisual(facts.Key);
            return new CombatInspectionInfo(facts, visual.DisplayName, visual.Description, visual.InfoIcon,
                facts.Character != null ? Character(facts, owned, settings, ownedStats, tailBoss, rangeAnswer, playerSkill) : null);
        }
        private CharacterInfoSection Character(CombatInspectionFacts facts, IReadOnlyList<OwnedCharacterRecord> owned,
            TraitSettingsSet settings, IReadOnlyList<OwnedCharacterStatsSnapshot> ownedStats,
            TailBossPresentation tailBoss, UnitAttackRangeResult? rangeAnswer, PlayerSkillBattleState playerSkill)
        {
            var character = facts.Character;
            int? level = character.Experience.EnemyLevel;
            var attackKind = rangeAnswer?.AttackMethod?.Kind;
            IReadOnlyDictionary<TraitKey, int> traitRanks = null;
            if (character.OwnedId is CharacterInstanceId ownedId)
            {
                foreach (OwnedCharacterRecord item in owned)
                    if (item.Id == ownedId) { level = item.Level; break; }
                foreach (OwnedCharacterStatsSnapshot item in ownedStats)
                {
                    if (item.OwnedId != ownedId) continue;
                    traitRanks = item.TraitRanks;
                    // 범위 응답을 기다리는 동안 같은 아군의 보유 스냅샷에서 기본 공격 방식을 표시합니다.
                    if (!rangeAnswer.HasValue)
                        attackKind = item.AttackPattern?.AttackMethod?.Kind;
                    break;
                }
            }
            var statuses = new List<UnitHUDStatus>();
            _statuses.AddTo(character, statuses);
            int? equipped = character.Items.EquippedItemKey;
            int? itemKey = equipped ?? facts.ConsumedItemKey;
            ConsumableItemVisualData itemVisual = null;
            if (itemKey is int key) _items.TryGet(key, out itemVisual);
            var traits = UnitCardTraitContent.Create(_traits, character.Stats.TraitStatuses.Span, settings, traitRanks);
            var category = character.Stats.Category.Key;
            UnitCardTraitContent? featuredAbility = null;
            if (character.OwnershipRole == CharacterOwnershipRole.Main)
            {
                if (playerSkill != null && playerSkill.ActorId == facts.Id)
                {
                    var look = _playerSkills.Get(playerSkill.Definition.Key, playerSkill.UpgradeKey);
                    // 스킬 효과 설명은 기존 전투 스킬 버튼에서 표시합니다.
                    featuredAbility = new UnitCardTraitContent(TraitKey.None, TraitOrigin.None,
                        look.Icon, look.DisplayName, description: null, level: null);
                }
            }
            else if (UnitCardTraitContent.ReadLobbedAttack(_categories, category, attackKind) is UnitCardTraitContent lobbed)
                featuredAbility = lobbed;
            else
            {
                // 병종 고유 특성은 초상 아래로 옮겨 한 번만 표시합니다.
                int index = Array.FindIndex(traits, static trait => trait.IsInSection(TraitOrigin.Category));
                if (index >= 0)
                {
                    featuredAbility = traits[index];
                    var remaining = new UnitCardTraitContent[traits.Length - 1];
                    Array.Copy(traits, remaining, index);
                    Array.Copy(traits, index + 1, remaining, index, traits.Length - index - 1);
                    traits = remaining;
                }
                else if (facts.Owner != Owner.Enemy || category != CategoryKey.Main)
                {
                    featuredAbility = new UnitCardTraitContent(TraitKey.None, TraitOrigin.None,
                        _categories.GetCategoryVisual(category).WhiteIcon, category.ToString().ToUpperInvariant(),
                        description: null, level: null);
                }
            }
            // 특성이 아닌 보스 패턴은 특성 줄 뒤에 붙습니다(보스 패턴 정보창 설계 BI5). 보스가 아니면 같은 배열입니다.
            var traitRows = _bossPatterns.Append(traits, facts.Id, tailBoss, rangeAnswer?.Stage1Boss);
            return new CharacterInfoSection(level, featuredAbility, traitRows, !ReferenceEquals(traits, traitRows), statuses.AsReadOnly(),
                CombatEffectiveStatsCalculator.AttackPower(character), CombatEffectiveStatsCalculator.PhysicalDefense(character),
                itemVisual, itemConsumed: !equipped.HasValue && facts.ConsumedItemKey.HasValue);
        }
    }
}
