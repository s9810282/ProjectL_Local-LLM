using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    /// <summary>
    /// 패턴 식별자에 대응하는 읽기 전용 표시 사실이다.
    /// </summary>
    public abstract class BossPatternFacts : IBossPatternFacts
    {
        private protected BossPatternFacts(BossPatternKey key)
        {
            Key = key;
        }

        public BossPatternKey Key { get; }
    }

    /// <summary>꼬리 보스 지형 분쇄의 표시 사실이다.</summary>
    public sealed class TerrainShatterPatternFacts : BossPatternFacts
    {
        internal TerrainShatterPatternFacts(TailBossPatternSpec spec) : base(BossPatternKey.TerrainShatter)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            CenterDamage = spec.CenterDamage;
            SurroundingFireDamage = spec.SurroundingFireDamage;
            FriendlyFire = spec.FriendlyFire;
        }

        public int CenterDamage { get; }
        public int SurroundingFireDamage { get; }
        /// <summary>참이면 보스의 아군도 피해를 입는다. 거짓이면 플레이어 진영만 입는다.</summary>
        public bool FriendlyFire { get; }
    }

    /// <summary>꼬리 보스 꼬리 휩쓸기의 표시 사실이다. 임계값 목록은 설정 순서(높은 비율부터)다.</summary>
    public sealed class TailSweepPatternFacts : BossPatternFacts
    {
        internal TailSweepPatternFacts(TailBossPatternSpec spec, int maximumHealth, uint consumedThresholdMask)
            : base(BossPatternKey.TailSweep)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (maximumHealth <= 0) throw new ArgumentOutOfRangeException(nameof(maximumHealth));

            Damage = spec.SweepDamage;
            Radius = spec.SweepRadius;
            PushDistance = spec.SweepPushDistance;
            FriendlyFire = spec.FriendlyFire;
            var thresholds = new TailSweepThreshold[spec.HealthThresholdPercents.Count];
            for (int index = 0; index < thresholds.Length; index++)
            {
                int percent = spec.HealthThresholdPercents[index];
                thresholds[index] = new TailSweepThreshold(percent, TailBossThresholds.HealthAt(maximumHealth, percent),
                    (consumedThresholdMask & (1u << index)) != 0);
            }
            Thresholds = Array.AsReadOnly(thresholds);
        }

        public int Damage { get; }
        public int Radius { get; }
        public int PushDistance { get; }
        /// <summary>참이면 보스의 아군도 휩쓸린다. 거짓이면 플레이어 진영만 휩쓸린다.</summary>
        public bool FriendlyFire { get; }
        public IReadOnlyList<TailSweepThreshold> Thresholds { get; }
    }

    /// <summary>휩쓸기를 예약하는 체력 임계값 하나다.</summary>
    public sealed class TailSweepThreshold
    {
        internal TailSweepThreshold(int percent, int health, bool consumed)
        {
            Percent = percent;
            Health = health;
            Consumed = consumed;
        }

        /// <summary>설정 최대 체력에 대한 비율(1~99)이다.</summary>
        public int Percent { get; }
        /// <summary>이 체력 이하로 내려가면 임계값을 지난다.</summary>
        public int Health { get; }
        /// <summary>이미 지나 휩쓸기 예약에 쓰였다. 회복해도 되돌아오지 않는다.</summary>
        public bool Consumed { get; }
    }
}
