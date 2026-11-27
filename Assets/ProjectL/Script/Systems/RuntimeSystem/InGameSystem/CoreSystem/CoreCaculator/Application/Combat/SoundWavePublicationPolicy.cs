using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    public static class SoundWavePublicationPolicy
    {
        public static void Validate(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> characters,
            BattleTraitSettings settings)
        {
            var input = transition.Input;
            var before = input.State;
            var final = transition.FinalState;
            Stage1BossSchedule.Validate(transition, settings);
            var warning = transition.Events.OfType<CombatSoundWaveWarningEvent>().SingleOrDefault();
            var impact = transition.Events.OfType<CombatSoundWaveImpactEvent>().SingleOrDefault();
            if (impact == null)
                Require(!transition.Events.Any(e => e is CombatSoundWaveSettledEvent ||
                    e is CombatCharacterEvent c && c.MovementCause?.TraitKey == TraitKey.SoundWave ||
                    e is CombatStructureEvent s && s.MovementCause?.TraitKey == TraitKey.SoundWave), "충격 없는 음파 정산 또는 밀기");
            bool playerStart = transition.Accepted && !transition.Outcome.IsStageEnded &&
                before.Turn.ControllerPhase == CombatControllerPhase.StartingPlayer &&
                final.Turn.ControllerPhase == CombatControllerPhase.Player &&
                before.Objective.Kind == BattleObjectiveKind.DesignatedBossDefeated;

            if (playerStart)
            {
                Require(!before.SoundWave.IsActive && impact == null, "시작 전 미소비 예약 또는 충격");
                if (!final.Stage1Pattern.Roar.IsActive && HasPreparedWave(input, settings) && characters.Any(c => c.EntityId == before.Objective.TargetEntityId &&
                    c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead))
                {
                    RequireAdvance(input, CombatCommandKind.StartControllerTurn);
                    ValidateWarning(transition, characters, warning);
                    return;
                }
            }
            Require(warning == null, "플레이어 턴 시작 밖의 예고");

            if (impact != null)
            {
                RequireAdvance(input, CombatCommandKind.CompleteEnemyTurn);
                Require(transition.Accepted && before.Turn.ControllerPhase == CombatControllerPhase.Enemy &&
                    before.SoundWave.IsActive && before.SoundWave.SameValues(impact.Reservation) &&
                    before.Turn.ControllerTurnSequence - 1 == impact.Reservation.ControllerTurnSequence &&
                    ReferenceEquals(transition.Events[0], impact) && transition.ActionUseSettlement == null &&
                    !final.SoundWave.IsActive && HasPreparedWave(input, settings), "충격의 예약·순서·행동 출처");
                ValidateEnemyEnd(transition);
                SoundWaveImpact.ValidateEvidence(transition, impact);
                return;
            }

            // 적 행동 도중 전투가 끝나면 미사용 예고만 취소한다. 정상 적 턴 종료에는 충격이 필요하다.
            if (before.SoundWave.IsActive && before.Turn.ControllerPhase == CombatControllerPhase.Enemy)
                Require(before.Turn.CompletedControllerTurnCount == final.Turn.CompletedControllerTurnCount &&
                    !transition.Events.Any(e => e.Kind == CombatEventKind.EnemyPhaseEnded), "충격 없는 적 턴 종료");
            Require(transition.Outcome.IsStageEnded ? !final.SoundWave.IsActive : before.SoundWave.SameValues(final.SoundWave),
                "근거 없는 예고 변경");
        }

        internal static bool HasPreparedWave(CombatCommandInput input, BattleTraitSettings settings)
        {
            var boss = input.Characters.FirstOrDefault(c => c.EntityId == input.State.Objective.TargetEntityId);
            if (boss == null) return false;
            var profile = input.Profiles.FirstOrDefault(p => !p.OwnedId.HasValue && p.Definition.Key == boss.CharacterKey);
            if (profile?.IsSoundWaveBoss != true &&
                !boss.Stats.TraitStatuses.ToArray().Any(t => t is SoundWaveTraitStatusSnapshot)) return false;
            Require(settings.For(boss).TryGet<SoundWaveTraitSpec>(out var prepared) && profile?.IsSoundWaveBoss == true &&
                profile.Definition.Traits.ToArray().Any(prepared.SameValues), "전투 준비 때의 음파 정의");
            return true;
        }

        private static void ValidateWarning(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> characters,
            CombatSoundWaveWarningEvent warning)
        {
            var input = transition.Input;
            var final = transition.FinalState;
            var started = transition.Events.OfType<CombatTurnEvent>().SingleOrDefault(e => e.Kind == CombatEventKind.ControllerTurnStarted);
            Require(warning != null && ReferenceEquals(transition.Events.LastOrDefault(), warning) &&
                started != null && started.Expected.SameValues(input.State.Turn) && SameTurnBoundary(started.Final, final.Turn),
                "정산을 마친 턴 시작과 예고 순서");

            // 경고 이전의 착지·특성이 남긴 난수에서 같은 선택만 재현한다. 난수를 실제 상태에 다시 소비하지 않는다.
            var random = new EnvironmentRandomTrace(input.State.EnvironmentProgress.RandomState, declaredDrawsOnly: true);
            foreach (var occurrence in transition.Events.Take(transition.Events.Count - 1)) random.Observe(occurrence);
            uint seed = warning.ExpectedRandomState ?? final.EnvironmentProgress.RandomState;
            Require(random.Matches(seed), "예고 직전 난수");
            uint after = seed;
            var selected = SoundWaveWarning.Select(final, characters, input.Profiles, ref after);
            Require(selected.IsActive && selected.SameValues(warning.Reservation) && selected.SameValues(final.SoundWave) &&
                (after != seed) == warning.ExpectedRandomState.HasValue &&
                (warning.FinalRandomState ?? seed) == after && after == final.EnvironmentProgress.RandomState,
                "선택된 예고와 최종 난수");
            // 닿는 범위 대조는 기존 검사 뒤에 둡니다(음파 예고 끊기 계획 TP-5). 같은 상태·게시 캐릭터·같은 훑기(Stage1PatternShadow)로 다시 만듭니다.
            Require(warning.Reach.SameValues(Stage1PatternShadow.WaveReach(final, input.EnvironmentBindings, characters, warning.Reservation)),
                "예고의 시작 줄·멈춘 칸");
        }

        internal static void ValidateEnemyEnd(CombatCommandTransition transition)
        {
            var before = transition.Input.State.Turn;
            var final = transition.FinalState.Turn;
            var end = transition.Events.OfType<CombatTurnEvent>().SingleOrDefault(e => e.Kind == CombatEventKind.EnemyPhaseEnded);
            Require(end == null ? transition.Outcome.IsStageEnded && SameTurnBoundary(before, final) :
                SameTurnBoundary(end.Expected, before) && end.Final.ControllerPhase == CombatControllerPhase.StartingPlayer &&
                end.Final.CompletedControllerTurnCount == checked(before.CompletedControllerTurnCount + 1) &&
                end.Final.CompletedControllerTurnCount == final.CompletedControllerTurnCount &&
                end.Final.ControllerTurnSequence == before.ControllerTurnSequence &&
                (final.StagePhase == StagePhase.Deployment || SameTurnBoundary(final, end.Final)), "충격 후 적 턴 종료");
        }

        internal static void RequireAdvance(CombatCommandInput input, CombatCommandKind kind)
        {
            Require(input.ProcessingKind == CombatProcessingKind.Advance && input.Kind == kind &&
                input.State.Phase == CombatFlowPhase.Automatic && input.State.Turn.StagePhase == StagePhase.Combat &&
                input.ExpectedBattleInstanceId == input.BattleInstanceId &&
                input.ExpectedControllerTurnSequence == input.State.Turn.ControllerTurnSequence, "자동 진행의 전투·턴 원본");
        }

        // 같은 정산에서 소환 원장은 바뀔 수 있다. 예고와 충격의 시점은 진영과 턴 누계로 대조한다.
        internal static bool SameTurnBoundary(CombatTurnFacts left, CombatTurnFacts right) =>
            left.StagePhase == right.StagePhase && left.ControllerPhase == right.ControllerPhase &&
            left.ControllerTurnSequence == right.ControllerTurnSequence && left.CompletedPlayerTurnCount == right.CompletedPlayerTurnCount &&
            left.CompletedControllerTurnCount == right.CompletedControllerTurnCount;

        private static void Require(bool valid, string reason)
        {
            if (!valid) throw new InvalidOperationException("음파 게시 근거가 일치하지 않습니다: " + reason);
        }
    }
}
