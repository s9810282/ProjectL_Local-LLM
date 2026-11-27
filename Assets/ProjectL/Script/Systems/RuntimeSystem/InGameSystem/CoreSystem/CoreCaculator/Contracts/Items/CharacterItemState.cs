using System;
using System.Collections.Generic;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items
{
    /// <summary>장착 슬롯과 대상에게 적용된 아이템 효과를 보관합니다. 재적용은 기존 값을 유지합니다.</summary>
    public sealed class CharacterItemState
    {
        public static CharacterItemState Empty { get; } = new CharacterItemState(null, Array.Empty<ItemTemporaryEffect>());
        public int? EquippedItemKey { get; }
        /// <summary>현재 물양동이 장착 슬롯에서 누적한 상대 진영 턴 종료 횟수입니다.</summary>
        public int WaterBucketOpposingTurnEnds { get; }
        /// <summary>현재 돈주머니를 장착하기 직전까지 팀이 획득한 처치 골드입니다.</summary>
        public int MoneyBagKillGoldAtEquip { get; }
        public IReadOnlyList<ItemTemporaryEffect> Effects { get; }

        public CharacterItemState(int? equippedItemKey, IReadOnlyList<ItemTemporaryEffect> effects)
            : this(equippedItemKey, effects, 0)
        {
        }

        public CharacterItemState(int? equippedItemKey, IReadOnlyList<ItemTemporaryEffect> effects, int waterBucketOpposingTurnEnds)
            : this(equippedItemKey, effects, waterBucketOpposingTurnEnds, 0)
        {
        }

        public CharacterItemState(int? equippedItemKey, IReadOnlyList<ItemTemporaryEffect> effects,
            int waterBucketOpposingTurnEnds, int moneyBagKillGoldAtEquip)
        {
            if (equippedItemKey <= 0) throw new ArgumentOutOfRangeException(nameof(equippedItemKey));
            if (waterBucketOpposingTurnEnds < 0 || (waterBucketOpposingTurnEnds > 0 && !equippedItemKey.HasValue))
                throw new ArgumentOutOfRangeException(nameof(waterBucketOpposingTurnEnds));
            if (moneyBagKillGoldAtEquip < 0 || (moneyBagKillGoldAtEquip > 0 && !equippedItemKey.HasValue))
                throw new ArgumentOutOfRangeException(nameof(moneyBagKillGoldAtEquip));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            var copy = new List<ItemTemporaryEffect>();
            var seen = new HashSet<(int, ItemStatKind)>();
            foreach (var effect in effects)
            {
                if (effect == null) throw new ArgumentException("아이템 효과에 null을 넣을 수 없습니다.", nameof(effects));
                if (seen.Add((effect.ItemKey, effect.Stat))) copy.Add(effect);
            }
            EquippedItemKey = equippedItemKey;
            WaterBucketOpposingTurnEnds = waterBucketOpposingTurnEnds;
            MoneyBagKillGoldAtEquip = moneyBagKillGoldAtEquip;
            Effects = copy.AsReadOnly();
        }

        internal CharacterItemState WithEffects(IReadOnlyList<ItemTemporaryEffect> effects) =>
            new CharacterItemState(EquippedItemKey, effects, WaterBucketOpposingTurnEnds, MoneyBagKillGoldAtEquip);

        public bool SameValues(CharacterItemState other)
        {
            if (other == null || EquippedItemKey != other.EquippedItemKey ||
                WaterBucketOpposingTurnEnds != other.WaterBucketOpposingTurnEnds ||
                MoneyBagKillGoldAtEquip != other.MoneyBagKillGoldAtEquip || Effects.Count != other.Effects.Count)
                return false;
            foreach (var effect in Effects)
            {
                bool found = false;
                foreach (var candidate in other.Effects)
                {
                    if (effect.ItemKey == candidate.ItemKey && effect.Stat == candidate.Stat &&
                        effect.Magnitude == candidate.Magnitude)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) return false;
            }
            return true;
        }
    }
}
