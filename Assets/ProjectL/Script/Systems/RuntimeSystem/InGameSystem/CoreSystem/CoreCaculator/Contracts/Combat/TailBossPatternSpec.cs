using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat
{
    /// <summary>전투 진입 시 고정하는 꼬리 보스 설정이다. 체력과 몸체 점유는 유닛 정의가 소유한다.</summary>
    public sealed class TailBossPatternSpec
    {
        public int CenterDamage { get; }
        public int SurroundingFireDamage { get; }
        public int SweepDamage { get; }
        public int SweepRadius { get; }
        public int SweepPushDistance { get; }
        public IReadOnlyList<int> HealthThresholdPercents { get; }
        public IReadOnlyList<int> ForbiddenCenterRows { get; }
        public bool FriendlyFire { get; }
        public int CenterScore { get; }
        public int SurroundingScore { get; }

        public TailBossPatternSpec(int centerDamage, int surroundingFireDamage, int sweepDamage,
            int sweepRadius, int sweepPushDistance, IReadOnlyList<int> healthThresholdPercents,
            IReadOnlyList<int> forbiddenCenterRows, bool friendlyFire, int centerScore, int surroundingScore)
        {
            if (centerDamage < 0) throw new ArgumentOutOfRangeException(nameof(centerDamage));
            if (surroundingFireDamage < 0) throw new ArgumentOutOfRangeException(nameof(surroundingFireDamage));
            if (sweepDamage < 0) throw new ArgumentOutOfRangeException(nameof(sweepDamage));
            if (sweepRadius <= 0) throw new ArgumentOutOfRangeException(nameof(sweepRadius));
            if (sweepPushDistance <= 0) throw new ArgumentOutOfRangeException(nameof(sweepPushDistance));
            if (centerScore < 0) throw new ArgumentOutOfRangeException(nameof(centerScore));
            if (surroundingScore < 0) throw new ArgumentOutOfRangeException(nameof(surroundingScore));
            if (healthThresholdPercents == null) throw new ArgumentNullException(nameof(healthThresholdPercents));
            if (forbiddenCenterRows == null) throw new ArgumentNullException(nameof(forbiddenCenterRows));

            var thresholds = healthThresholdPercents.ToArray();
            if (thresholds.Length is < 1 or > 32 ||
                thresholds.Any(value => value is < 1 or > 99) ||
                thresholds.Where((value, index) => index > 0 && value >= thresholds[index - 1]).Any())
                throw new ArgumentException("체력 임계값은 1~99 사이의 내림차순 정수 1~32개여야 합니다.", nameof(healthThresholdPercents));

            var rows = forbiddenCenterRows.ToArray();
            if (rows.Any(row => row < 0) || rows.Distinct().Count() != rows.Length)
                throw new ArgumentException("금지 행은 중복되지 않는 0 이상의 Core 행이어야 합니다.", nameof(forbiddenCenterRows));

            CenterDamage = centerDamage;
            SurroundingFireDamage = surroundingFireDamage;
            SweepDamage = sweepDamage;
            SweepRadius = sweepRadius;
            SweepPushDistance = sweepPushDistance;
            HealthThresholdPercents = Array.AsReadOnly(thresholds);
            ForbiddenCenterRows = Array.AsReadOnly(rows);
            FriendlyFire = friendlyFire;
            CenterScore = centerScore;
            SurroundingScore = surroundingScore;
        }

        public void ValidateBoardHeight(int boardHeight)
        {
            if (ForbiddenCenterRows.Any(row => row >= boardHeight))
                throw new ArgumentException("지형 분쇄 금지 행이 보드 범위를 벗어났습니다.", nameof(boardHeight));
        }

        internal bool SupportsThresholdMask(uint mask) =>
            (mask & ~(uint.MaxValue >> (32 - HealthThresholdPercents.Count))) == 0;
    }
}
