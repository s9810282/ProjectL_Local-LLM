using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills
{
    public enum PlayerSkillKey
    {
        None = 0,
        PowderBlossom = 1,
        MagicBullet = 2
    }

    public enum PlayerSkillUpgradeKey
    {
        None = 0,
        Bloom = 1,
        Condemnation = 2,
        Distortion = 3,
        Judgment = 4
    }

    public sealed class PlayerSkillDefinition
    {
        private readonly int _baseDamagePercent;
        private readonly (PlayerSkillUpgradeKey Key, int Percent) _firstUpgrade;
        private readonly (PlayerSkillUpgradeKey Key, int Percent) _secondUpgrade;

        public PlayerSkillKey Key { get; }
        public EntityKey MainCharacterKey { get; }
        public int StageUseLimit { get; }

        public PlayerSkillDefinition(PlayerSkillKey key, EntityKey mainCharacterKey, int stageUseLimit)
            : this(key, mainCharacterKey, stageUseLimit, null, null)
        {
        }

        public PlayerSkillDefinition(PlayerSkillKey key, EntityKey mainCharacterKey, int stageUseLimit,
            int? damagePercent, int? judgmentDamagePercent)
            : this(key, mainCharacterKey, stageUseLimit, damagePercent ?? (key == PlayerSkillKey.PowderBlossom ? 50 : 100),
                key == PlayerSkillKey.PowderBlossom ? (PlayerSkillUpgradeKey.Bloom, damagePercent ?? 50)
                    : (PlayerSkillUpgradeKey.Distortion, damagePercent ?? 100),
                key == PlayerSkillKey.PowderBlossom ? (PlayerSkillUpgradeKey.Condemnation, damagePercent ?? 50)
                    : (PlayerSkillUpgradeKey.Judgment, judgmentDamagePercent ?? 150))
        {
            if (judgmentDamagePercent is < 0) throw new ArgumentOutOfRangeException(nameof(judgmentDamagePercent));
        }

        public PlayerSkillDefinition(PlayerSkillKey key, EntityKey mainCharacterKey, int stageUseLimit, int baseDamagePercent,
            (PlayerSkillUpgradeKey Key, int Percent) firstUpgrade, (PlayerSkillUpgradeKey Key, int Percent) secondUpgrade)
        {
            if (key is not (PlayerSkillKey.PowderBlossom or PlayerSkillKey.MagicBullet))
                throw new ArgumentOutOfRangeException(nameof(key));
            if (mainCharacterKey == EntityKey.None || !Enum.IsDefined(typeof(EntityKey), mainCharacterKey))
                throw new ArgumentOutOfRangeException(nameof(mainCharacterKey));
            if (stageUseLimit <= 0)
                throw new ArgumentOutOfRangeException(nameof(stageUseLimit));

            Key = key;
            MainCharacterKey = mainCharacterKey;
            StageUseLimit = stageUseLimit;
            if (baseDamagePercent < 0) throw new ArgumentOutOfRangeException(nameof(baseDamagePercent));
            if (firstUpgrade.Percent < 0) throw new ArgumentOutOfRangeException(nameof(firstUpgrade));
            if (secondUpgrade.Percent < 0) throw new ArgumentOutOfRangeException(nameof(secondUpgrade));
            if (firstUpgrade.Key == secondUpgrade.Key || !SupportsUpgrade(firstUpgrade.Key) || !SupportsUpgrade(secondUpgrade.Key))
                throw new ArgumentException("스킬에 속하는 서로 다른 강화 갈래 두 개가 필요합니다.");

            _baseDamagePercent = baseDamagePercent;
            _firstUpgrade = firstUpgrade;
            _secondUpgrade = secondUpgrade;
        }

        public int GetDamagePercent(PlayerSkillUpgradeKey upgrade)
        {
            if (upgrade == PlayerSkillUpgradeKey.None) return _baseDamagePercent;
            if (upgrade == _firstUpgrade.Key) return _firstUpgrade.Percent;
            if (upgrade == _secondUpgrade.Key) return _secondUpgrade.Percent;
            throw new ArgumentOutOfRangeException(nameof(upgrade));
        }

        public bool SupportsUpgrade(PlayerSkillUpgradeKey upgrade) => Key switch
        {
            PlayerSkillKey.PowderBlossom => upgrade is PlayerSkillUpgradeKey.Bloom or PlayerSkillUpgradeKey.Condemnation,
            PlayerSkillKey.MagicBullet => upgrade is PlayerSkillUpgradeKey.Distortion or PlayerSkillUpgradeKey.Judgment,
            _ => false
        };

        /// <summary>스킬의 지정 방식으로 실행할 수 없는 특성 조합을 한 곳에서 판정한다.</summary>
        public bool SupportsTrait(TraitKey trait) => Key != PlayerSkillKey.PowderBlossom || trait != TraitKey.ImpactBolt;

        public void ValidateTraits(IEnumerable<TraitKey> traits)
        {
            if (traits == null) throw new ArgumentNullException(nameof(traits));
            foreach (var trait in traits)
                if (!SupportsTrait(trait))
                    throw new InvalidOperationException($"스킬과 함께 사용할 수 없는 특성입니다: Skill={Key}, Main={MainCharacterKey}, Trait={trait}.");
        }

        public bool SameValues(PlayerSkillDefinition other) => other != null && Key == other.Key &&
            MainCharacterKey == other.MainCharacterKey && StageUseLimit == other.StageUseLimit &&
            _baseDamagePercent == other._baseDamagePercent &&
            _firstUpgrade.Percent == other.GetDamagePercent(_firstUpgrade.Key) &&
            _secondUpgrade.Percent == other.GetDamagePercent(_secondUpgrade.Key);
    }
}
