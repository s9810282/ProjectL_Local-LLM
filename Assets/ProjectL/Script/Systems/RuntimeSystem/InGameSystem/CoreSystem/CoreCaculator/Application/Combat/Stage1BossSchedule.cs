using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    public static class Stage1BossSchedule
    {
        internal readonly struct HealthThreshold
        {
            internal int Percent { get; }
            internal int Bit { get; }

            internal HealthThreshold(int percent, int bit)
            {
                Percent = percent;
                Bit = bit;
            }

            internal int HealthAt(int maximumHealth) => (int)((long)maximumHealth * Percent / 100);
        }

        internal static IReadOnlyList<HealthThreshold> Thresholds { get; } = Array.AsReadOnly(new[]
        {
            new HealthThreshold(70, Stage1PatternState.UpperThresholdBit),
            new HealthThreshold(30, Stage1PatternState.LowerThresholdBit)
        });

        /// <summary>직접 게시한 체력 변경도 전투 진입 때 지정된 음파 보스의 임계값에 반영한다.</summary>
        public static Stage1PatternState AfterDirectHealthChange(CombatCommandState state,
            IReadOnlyList<CharacterStateChange> changes, BattleTraitSettings settings)
        {
            if (!state.InCombat || state.Phase == CombatFlowPhase.Finished ||
                state.Objective.Kind != BattleObjectiveKind.DesignatedBossDefeated)
                return state.Stage1Pattern;

            var boss = changes.FirstOrDefault(c => c.Final.EntityId == state.Objective.TargetEntityId);
            if (boss == null || boss.Final.Area != CharacterRuntimeArea.Field || boss.Final.Health.IsDead ||
                !settings.For(boss.Expected).TryGet<SoundWaveTraitSpec>(out _))
                return state.Stage1Pattern;

            return state.Stage1Pattern.ObserveCrossings(Crossings(boss.Expected.Health, boss.Final.Health));
        }

        internal static int Crossings(HealthStateSnapshot before, HealthStateSnapshot after)
        {
            if (after.CurrentHealth >= before.CurrentHealth) return 0;
            int mask = 0;
            foreach (var threshold in Thresholds)
            {
                if (before.CurrentHealth > threshold.HealthAt(before.MaxHealth) &&
                    after.CurrentHealth <= threshold.HealthAt(after.MaxHealth))
                    mask |= threshold.Bit;
            }
            return mask;
        }

        internal static CombatAttackProfile WaveProfile(IReadOnlyList<CombatAttackProfile> profiles, CharacterCombatFacts boss) =>
            boss == null ? null : profiles.FirstOrDefault(p => p.IsSoundWaveBoss && !p.OwnedId.HasValue && p.Definition.Key == boss.CharacterKey);

        private static CharacterCombatFacts Boss(CombatCommandInput input)
        {
            if (input.State.Objective.Kind != BattleObjectiveKind.DesignatedBossDefeated || !input.State.InCombat) return null;
            var boss = input.Characters.FirstOrDefault(c => c.EntityId == input.State.Objective.TargetEntityId);
            return WaveProfile(input.Profiles, boss) != null ? boss : null;
        }

        private static HealthStateSnapshot FinalHealth(CombatCommandTransition transition, CharacterCombatFacts boss) =>
            transition.Characters.Characters.FirstOrDefault(c => c.Expected.EntityId == boss.EntityId)?.Final.Health ?? boss.Health;

        internal static CombatCommandTransition AfterWave(CombatCommandTransition impact)
        {
            if (impact.Outcome.IsStageEnded) return impact;
            var boss = Boss(impact.Input) ?? throw new InvalidOperationException("음파의 지정 보스가 없습니다.");
            var pattern = impact.Input.State.Stage1Pattern.ObserveCrossings(Crossings(boss.Health, FinalHealth(impact, boss)));
            if (pattern.Phase != Stage1RoarPhase.StompPending) return impact;
            var damaged = impact.WithFinalState(impact.FinalState.With(stage1Pattern: pattern));
            var stomp = Stage1Debris.Stomp(CombatCommandComposition.Project(damaged));
            return CombatCommandComposition.Merge(impact.Input, new[] { damaged, stomp });
        }

        internal static CombatCommandTransition AfterCommand(CombatCommandTransition settled)
        {
            if (!settled.Accepted || settled.Outcome.IsStageEnded) return settled;
            var boss = Boss(settled.Input);
            if (boss == null) return settled;
            var pattern = Progress(settled, boss);
            if (!pattern.SameValues(settled.FinalState.Stage1Pattern))
                settled = settled.WithFinalState(settled.FinalState.With(stage1Pattern: pattern));
            return IsPlayerStart(settled) && pattern.Phase == Stage1RoarPhase.AwaitingWarning
                ? Stage1Roar.Reserve(settled) : SoundWaveWarning.Reserve(settled);
        }

        internal static bool IsPlayerStart(CombatCommandTransition transition) =>
            transition.Input.State.Turn.ControllerPhase == CombatControllerPhase.StartingPlayer &&
            transition.FinalState.Turn.ControllerPhase == CombatControllerPhase.Player;

        // 일반 명령은 연쇄가 끝난 체력을 본다. 적 턴 종료는 충격과 이후 종료 기믹이 서로 다른 정산이다.
        private static Stage1PatternState Progress(CombatCommandTransition transition, CharacterCombatFacts boss)
        {
            var state = transition.Input.State.Stage1Pattern;
            var health = FinalHealth(transition, boss);
            bool wave = transition.Events.Any(e => e is CombatSoundWaveImpactEvent);
            bool roar = transition.Events.Any(e => e is CombatStage1RoarImpactEvent);
            var stomp = transition.Events.OfType<CombatStage1StompEvent>().SingleOrDefault();
            if (!wave && !roar)
            {
                if (stomp != null) throw new InvalidOperationException("음파 충격 없이 발구르기를 게시할 수 없습니다.");
                return state.ObserveCrossings(Crossings(boss.Health, health));
            }
            var boundary = transition.Events.FirstOrDefault(e => e is CombatStage1StompEvent || e.Kind == CombatEventKind.EnemyPhaseEnded);
            var impactHealth = health;
            if (boundary != null)
            {
                impactHealth = boss.Health;
                var steps = transition.HealthExecutions.SelectMany(e => e.Steps)
                    .Where(s => s.RecipientId == boss.EntityId).ToLookup(s => s.EvidenceEvent);
                foreach (var occurrence in transition.Events.TakeWhile(e => e != boundary))
                    foreach (var step in steps[occurrence].OrderBy(s => s.EvidenceOrdinal)) impactHealth = step.After;
            }

            state = state.ObserveCrossings(Crossings(boss.Health, impactHealth));
            bool needsStomp = wave && state.Phase == Stage1RoarPhase.StompPending &&
                (!transition.Outcome.IsStageEnded || boundary != null);
            if (wave && roar || needsStomp != (stomp != null))
                throw new InvalidOperationException("충격과 발구르기 예약의 순서가 맞지 않습니다.");
            if (roar) state = state.FinishRoar();
            if (stomp != null) state = state.AfterStomp(stomp.LockedRoar);
            return state.ObserveCrossings(Crossings(impactHealth, health));
        }

        internal static void Validate(CombatCommandTransition transition, BattleTraitSettings settings)
        {
            var input = transition.Input;
            var before = input.State.Stage1Pattern;
            var final = transition.FinalState.Stage1Pattern;
            var warning = transition.Events.OfType<CombatStage1RoarWarningEvent>().SingleOrDefault();
            var impact = transition.Events.OfType<CombatStage1RoarImpactEvent>().SingleOrDefault();
            var stomp = transition.Events.OfType<CombatStage1StompEvent>().SingleOrDefault();
            if (impact == null && transition.Events.Any(e => e.Kind == CombatEventKind.Stage1RoarSettled ||
                e is CombatCharacterEvent moved && moved.MovementCause?.Stage1Roar != null ||
                e is CombatStructureEvent structure && structure.MovementCause?.Stage1Roar != null))
                throw new InvalidOperationException("포효 충격 없이 포효 결과를 게시할 수 없습니다.");
            if (!transition.Accepted || !input.State.InCombat ||
                input.State.Objective.Kind != BattleObjectiveKind.DesignatedBossDefeated ||
                !SoundWavePublicationPolicy.HasPreparedWave(input, settings))
            {
                if (warning != null || stomp != null || impact != null || !before.SameValues(final))
                    throw new InvalidOperationException("1장 보스 정산 밖에서 패턴이 변경되었습니다.");
                return;
            }
            var boss = input.Characters.Single(c => c.EntityId == input.State.Objective.TargetEntityId);
            bool enemyEnd = transition.Events.Any(e => e.Kind == CombatEventKind.EnemyPhaseEnded);
            bool expectImpact = before.Roar.IsActive && input.State.Turn.ControllerPhase == CombatControllerPhase.Enemy &&
                (enemyEnd || transition.FinalState.Turn.CompletedControllerTurnCount != input.State.Turn.CompletedControllerTurnCount);
            if (impact != null)
            {
                SoundWavePublicationPolicy.RequireAdvance(input, CombatCommandKind.CompleteEnemyTurn);
                if (!before.Roar.IsActive || input.State.Turn.ControllerPhase != CombatControllerPhase.Enemy ||
                    before.Roar.ControllerTurnSequence != input.State.Turn.ControllerTurnSequence - 1 ||
                    !enemyEnd && !transition.Outcome.IsStageEnded || transition.ActionUseSettlement != null)
                    throw new InvalidOperationException("적 턴 종료와 예약된 포효가 일치하지 않습니다.");
                settings.For(boss).TryGet<KnockbackTraitSpec>(out var preparedPush);
                if ((preparedPush?.DistanceCells ?? 0) != Stage1Roar.PushDistance(input.RequiredProfile(boss)))
                    throw new InvalidOperationException("포효 밀기 거리가 진입 때 확정한 넉백 설정과 다릅니다.");
                Stage1Roar.ValidateImpact(transition);
                SoundWavePublicationPolicy.ValidateEnemyEnd(transition);
            }
            else if (expectImpact) throw new InvalidOperationException("소비할 포효 충격이 누락되었습니다.");
            if (stomp != null)
            {
                var ordered = transition.Events.ToList();
                int waveEnd = ordered.FindIndex(e => e.Kind == CombatEventKind.SoundWaveSettled);
                int turnEnd = ordered.FindIndex(e => e.Kind == CombatEventKind.EnemyPhaseEnded);
                int index = ordered.IndexOf(stomp);
                if (waveEnd < 0 || waveEnd >= index || turnEnd >= 0 && index >= turnEnd)
                    throw new InvalidOperationException("발구르기는 음파 정산 뒤와 적 턴 종료 사이에 있어야 합니다.");
            }
            var expected = Progress(transition, boss);
            bool advertise = !transition.Outcome.IsStageEnded && IsPlayerStart(transition) && expected.Phase == Stage1RoarPhase.AwaitingWarning;
            if (advertise != (warning != null)) throw new InvalidOperationException("포효 예고 시점이 일치하지 않습니다.");
            if (advertise)
            {
                SoundWavePublicationPolicy.RequireAdvance(input, CombatCommandKind.StartControllerTurn);
                Stage1Roar.ValidateWarning(transition);
                expected = expected.Advertise();
            }
            if (transition.Outcome.IsStageEnded) expected = Stage1PatternState.Empty;
            if (!expected.SameValues(final))
                throw new InvalidOperationException("보스의 소비한 체력 경계와 게시할 포효 상태가 일치하지 않습니다.");
        }
    }
}
