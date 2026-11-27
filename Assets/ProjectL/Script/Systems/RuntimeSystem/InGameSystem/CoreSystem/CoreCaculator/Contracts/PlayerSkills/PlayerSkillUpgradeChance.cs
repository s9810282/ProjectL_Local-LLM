using System;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills
{
    /// <summary>
    /// 이번 Run에서 액티브 스킬 강화를 한 번 고를 수 있는 기회다. 원본은 Run 진행 Buffer 한 칸이며 Run 수명이다.
    /// 보스를 깨고 다음 챕터로 넘어갈 때 생기고, 강화를 적용하는 거래에서 사라진다.
    /// </summary>
    /// <remarks>
    /// 강화는 Run당 한 번(한 방향)이라 기회는 있음/없음만 있다. <see cref="SourceChapterKey"/>는 화면 문구·진단용이며 규칙은 읽지 않는다.
    /// </remarks>
    public readonly struct PlayerSkillUpgradeChance : IEquatable<PlayerSkillUpgradeChance>
    {
        public static readonly PlayerSkillUpgradeChance None = default;

        /// <summary>기회를 준 챕터 키다. 기회가 없으면 0이다.</summary>
        public int SourceChapterKey { get; }

        public bool IsEmpty => SourceChapterKey == 0;

        private PlayerSkillUpgradeChance(int sourceChapterKey) => SourceChapterKey = sourceChapterKey;

        /// <summary>그 챕터의 보스를 깨서 생긴 기회다.</summary>
        public static PlayerSkillUpgradeChance For(int sourceChapterKey)
        {
            if (sourceChapterKey < 1) throw new ArgumentOutOfRangeException(nameof(sourceChapterKey));
            return new PlayerSkillUpgradeChance(sourceChapterKey);
        }

        public bool Equals(PlayerSkillUpgradeChance other) => SourceChapterKey == other.SourceChapterKey;
        public override bool Equals(object obj) => obj is PlayerSkillUpgradeChance other && Equals(other);
        public override int GetHashCode() => SourceChapterKey;
        public override string ToString() => IsEmpty ? "None" : $"Chapter {SourceChapterKey}";

        public static bool operator ==(PlayerSkillUpgradeChance left, PlayerSkillUpgradeChance right) => left.Equals(right);
        public static bool operator !=(PlayerSkillUpgradeChance left, PlayerSkillUpgradeChance right) => !left.Equals(right);
    }
}
