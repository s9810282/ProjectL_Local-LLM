using System;
using System.Linq;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Unit.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.PlayerSkill.Item
{
    [CreateAssetMenu(fileName = "NewPlayerActiveSkillData", menuName = "ProjectL/Database/InGame/PlayerActiveSkillData")]
    internal sealed class PlayerActiveSkillDataSO : DatabaseItem
    {
        [SerializeField] private PlayerSkillKey skillKey;
        [SerializeField] private UnitDataSO mainCharacter;
        [SerializeField, Min(1)] private int stageUseLimit = 1;
        [SerializeField, Min(0), InspectorName("기본 피해 배율 (%)")]
        [Tooltip("강화 전 스킬의 피해 배율입니다. 50을 입력하면 50%가 적용됩니다.")]
        private int baseDamagePercent = 100;
        [SerializeField] private PlayerSkillUpgradeKey firstUpgrade;
        [SerializeField, Min(0), InspectorName("첫 번째 강화 피해 배율 (%)")]
        [Tooltip("첫 번째 강화의 피해 배율입니다. 100을 입력하면 100%가 적용됩니다.")]
        private int firstUpgradeDamagePercent = 100;
        [SerializeField] private PlayerSkillUpgradeKey secondUpgrade;
        [SerializeField, Min(0), InspectorName("두 번째 강화 피해 배율 (%)")]
        [Tooltip("두 번째 강화의 피해 배율입니다. 150을 입력하면 150%가 적용됩니다.")]
        private int secondUpgradeDamagePercent = 100;

        public override IData GetData()
        {
            string identity = $"[{nameof(PlayerActiveSkillDataSO)}] {name}, Skill={skillKey}, Main={mainCharacter?.Key}";
            try
            {
                if (mainCharacter == null)
                    throw new InvalidOperationException("메인 유닛 참조가 필요합니다.");
                var unit = (UnitData)mainCharacter.GetData();
                if (unit.Role != UnitRole.MainCharacter)
                    throw new InvalidOperationException("스킬 소유 유닛은 메인 역할이어야 합니다.");
                PlayerMainDefinitionPolicy.Validate(unit.Key, unit.Role, unit.Category, unit.OwnerEligibility);
                var definition = new PlayerSkillDefinition(skillKey, unit.Key, stageUseLimit, baseDamagePercent,
                    (firstUpgrade, firstUpgradeDamagePercent), (secondUpgrade, secondUpgradeDamagePercent));
                definition.ValidateTraits(unit.Traits.Select(t => t.TraitKey));
                return new PlayerActiveSkillData(definition);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                throw new InvalidOperationException($"{identity}: {exception.Message}", exception);
            }
        }
    }
}
