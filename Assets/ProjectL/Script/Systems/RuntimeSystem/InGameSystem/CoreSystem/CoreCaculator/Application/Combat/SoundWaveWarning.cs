using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat
{
    internal static class SoundWaveWarning
    {
        internal const int NormalColumnLimit = 2;
        internal const int LowHealthColumnLimit = 3;
        internal const int LowHealthPercent = 50;

        internal static CombatCommandTransition Reserve(CombatCommandTransition started)
        {
            var state = started.FinalState;
            if (!started.Accepted || started.Outcome.IsStageEnded || state.SoundWave.IsActive ||
                started.Input.State.Turn.ControllerPhase != CombatControllerPhase.StartingPlayer ||
                state.Turn.ControllerPhase != CombatControllerPhase.Player ||
                state.Objective.Kind != BattleObjectiveKind.DesignatedBossDefeated)
                return started;

            var world = CombatCommandComposition.Project(started);
            var progress = state.EnvironmentProgress;
            uint before = progress.RandomState;
            uint after = before;
            var reservation = Select(state, world.Characters, world.Profiles, ref after);
            if (!reservation.IsActive) return started;

            bool drew = before != after;
            var final = state.With(soundWave: reservation, environmentProgress: drew
                ? new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, after)
                : progress);
            // 예고 순간 닿는 범위(시작 줄·멈출 칸)를 함께 싣습니다(음파 예고 끊기 설계 WB3·WB8, 계획 TP-5). 턴 시작 정산을 마친 상태·캐릭터로 훑고,
            // 공개 검증도 같은 상태·게시 캐릭터로 다시 훑습니다.
            var reach = Stage1PatternShadow.WaveReach(final, started.Input.EnvironmentBindings, world.Characters, reservation);
            var warning = new CombatSoundWaveWarningEvent(reservation, drew ? before : null, drew ? after : null, reach);
            return CombatCommandComposition.WithEvents(started.WithFinalState(final), started.Events.Append(warning).ToArray());
        }

        // 턴 시작 효과를 정산한 필드에서 계산한다. 공개 검증도 같은 필드와 난수로 이 선택을 재현한다.
        internal static SoundWaveReservation Select(CombatCommandState state, IReadOnlyList<CharacterCombatFacts> characters,
            IReadOnlyList<CombatAttackProfile> profiles, ref uint randomState)
        {
            var boss = characters.FirstOrDefault(c => c.EntityId == state.Objective.TargetEntityId && c.Owner == Owner.Enemy &&
                c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead);
            if (Stage1BossSchedule.WaveProfile(profiles, boss) == null)
                return SoundWaveReservation.Empty;

            var candidates = new SortedSet<int>();
            foreach (var ally in characters)
            {
                if (ally.Owner != Owner.Player || ally.Area != CharacterRuntimeArea.Field || ally.Health.IsDead) continue;
                int column = ally.Anchor.Value.X;
                for (int offset = -1; offset <= 1; offset++)
                {
                    int candidate = column + offset;
                    if (candidate >= 0 && candidate < state.BoardWidth) candidates.Add(candidate);
                }
            }

            int quota = (long)boss.Health.CurrentHealth * 100 <= (long)boss.Health.MaxHealth * LowHealthPercent
                ? LowHealthColumnLimit : NormalColumnLimit;
            long sequence = state.Turn.ControllerTurnSequence;
            if (candidates.Count <= quota)
                return new SoundWaveReservation(boss.EntityId, sequence, candidates);

            var remaining = candidates.ToList();
            var selected = new int[quota];
            for (int i = 0; i < selected.Length; i++)
            {
                int index = EnvironmentRandom.NextIndex(ref randomState, remaining.Count);
                selected[i] = remaining[index];
                remaining.RemoveAt(index);
            }
            return new SoundWaveReservation(boss.EntityId, sequence, selected);
        }
    }
}
