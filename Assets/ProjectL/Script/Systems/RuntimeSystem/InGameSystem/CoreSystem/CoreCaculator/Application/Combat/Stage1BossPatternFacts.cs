using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class Stage1BossPatternFacts
    {
        internal static Stage1BossPresentation Read(CombatCommandInput input, CharacterCombatFacts unit)
        {
            var state = input.State;
            if (state.Phase == CombatFlowPhase.None || state.Phase == CombatFlowPhase.Finished ||
                state.Objective.Kind != BattleObjectiveKind.DesignatedBossDefeated || state.TailBossPattern != null ||
                unit == null || state.Objective.TargetEntityId != unit.EntityId || unit.Owner != Owner.Enemy ||
                unit.Area != CharacterRuntimeArea.Field || unit.Health.IsDead)
                return null;

            var profile = Stage1BossSchedule.WaveProfile(input.Profiles, unit);
            if (profile == null) return null;

            var pattern = state.Stage1Pattern;
            return new Stage1BossPresentation(unit.EntityId, pattern.Phase,
                new SoundWavePatternFacts(SoundWaveImpact.Definition(profile)),
                new Stage1StompPatternFacts(unit.Health.MaxHealth, pattern.ConsumedThresholdMask),
                new Stage1RoarPatternFacts(Stage1Roar.BaseDamage(input, unit, profile),
                    CombatAttackQueries.BasicRange(input, unit), Stage1Roar.PushDistance(profile)));
        }
    }

    public sealed class SoundWavePatternFacts : BossPatternFacts
    {
        public Stage1PatternTrigger Trigger => Stage1PatternTrigger.WavePlayerStartToEnemyEnd;
        public int Damage { get; }
        public int PushDistance { get; }
        public int NormalColumnLimit => SoundWaveWarning.NormalColumnLimit;
        public int LowHealthColumnLimit => SoundWaveWarning.LowHealthColumnLimit;
        public int LowHealthPercent => SoundWaveWarning.LowHealthPercent;

        internal SoundWavePatternFacts(SoundWaveTraitSpec wave) : base(BossPatternKey.SoundWave)
        {
            Damage = wave.Damage;
            PushDistance = wave.DistanceCells;
        }
    }

    public sealed class Stage1StompPatternFacts : BossPatternFacts
    {
        public Stage1PatternTrigger Trigger => Stage1PatternTrigger.HealthCrossingAfterWave;
        public IReadOnlyList<Stage1StompThreshold> Thresholds { get; }
        public int MaxDebrisCount => Stage1Debris.MaxDebrisCount;
        public int DebrisHitPoints => Stage1Debris.HitPoints;

        internal Stage1StompPatternFacts(int maximumHealth, int consumedMask) : base(BossPatternKey.Stage1Stomp)
        {
            Thresholds = Array.AsReadOnly(Stage1BossSchedule.Thresholds.Select(t =>
                new Stage1StompThreshold(t.Percent, t.HealthAt(maximumHealth), (consumedMask & t.Bit) != 0)).ToArray());
        }
    }

    public readonly struct Stage1StompThreshold
    {
        public int Percent { get; }
        public int Health { get; }
        public bool Consumed { get; }

        internal Stage1StompThreshold(int percent, int health, bool consumed)
        {
            Percent = percent;
            Health = health;
            Consumed = consumed;
        }
    }

    public sealed class Stage1RoarPatternFacts : BossPatternFacts
    {
        public Stage1PatternTrigger Trigger => Stage1PatternTrigger.PostStompPlayerStartToEnemyEnd;
        public int CurrentBaseDamage { get; }
        public int CurrentRange { get; }
        public int PushDistance { get; }

        internal Stage1RoarPatternFacts(int damage, int range, int pushDistance) : base(BossPatternKey.Stage1Roar)
        {
            CurrentBaseDamage = damage;
            CurrentRange = range;
            PushDistance = pushDistance;
        }
    }
}
