using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 한 결과에서 이동 플랫폼 프레임(사건 57 Translation)에 속한 탑승자 이동 사건입니다(기둥·플랫폼 View 설계 PP5, 계획 TP-2).
    /// Core는 한 칸 이동을 프레임 머리(57) → 플랫폼 원본 바뀜(57의 SourceChange) → 탑승자마다 강제 이동(Moved·Forced) 순으로 냅니다.
    /// 넷은 같은 실행의 다른 표현이라, 화면에서는 프레임 하나가 플랫폼과 탑승자를 함께 옮기고 뒤의 강제 이동은 사실만 반영합니다
    /// (따로 걸음을 재생하면 이중 이동). 사건 Presenter가 결과 시작에 채우고 취소·결과 끝에 비웁니다. 결과의 사건 참조(원본)로 묻습니다.
    /// "사실만"의 표지는 모래지옥과 함께 쓰는 공용 표지(<see cref="CombatClaimedMoves"/>)에 넣습니다(모래지옥 View 계획 Tc.2). 그 표지는 사건 Presenter가 비웁니다.
    /// </summary>
    /// <remarks>
    /// 프레임 소속 = 그 프레임의 원본 바뀜 사건 바로 뒤에 이어지는, 프레임 탑승자 목록에 있고 출발 칸이 같은 Moved 사건입니다.
    /// 진입 효과(토네이도 던짐·지형 진입·사망)는 그 뒤에 오므로 소속이 아니고 지금 처리기가 Core 순서대로 재생합니다.
    /// 던져지거나 죽은 탑승자는 Core가 다음 프레임 탑승자 목록에서 빼므로 View가 따로 기억하지 않습니다.
    /// </remarks>
    internal sealed class CombatPlatformFrames
    {
        private readonly Dictionary<CombatPlatformStepEvent, List<CombatCharacterEvent>> _moves = new();
        private readonly CombatClaimedMoves _claimed;

        /// <param name="claimed">이미 보인 이동의 공용 표지입니다. 프레임 소속 이동을 여기에 넣습니다.</param>
        internal CombatPlatformFrames(CombatClaimedMoves claimed)
        {
            _claimed = claimed ?? throw new ArgumentNullException(nameof(claimed));
        }

        /// <summary>결과 하나의 프레임 소속을 새로 채웁니다. 공용 표지는 사건 Presenter가 먼저 비웁니다.</summary>
        internal void Begin(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            Clear();
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is not CombatPlatformStepEvent step || step.StepKind != PlatformStepKind.Translation) continue;
                int source = IndexOf(events, step.SourceChange, i + 1);
                if (source < 0) continue;
                var moves = new List<CombatCharacterEvent>(step.Passengers.Count);
                for (int k = source + 1; k < events.Count; k++)
                {
                    if (events[k] is not CombatCharacterEvent moved || moved.Kind != CombatEventKind.Moved ||
                        !IsPassengerMove(step, moved)) break;
                    moves.Add(moved);
                    _claimed.Claim(moved);
                }
                _moves.Add(step, moves);
            }
        }

        /// <summary>그 프레임에 속한 탑승자 이동 사건입니다. 없으면 빈 목록입니다.</summary>
        internal IReadOnlyList<CombatCharacterEvent> MovesOf(CombatPlatformStepEvent step) =>
            step != null && _moves.TryGetValue(step, out List<CombatCharacterEvent> moves) ? moves : Array.Empty<CombatCharacterEvent>();

        /// <summary>프레임 목록을 비웁니다(재생 취소·결과 끝). 공용 표지는 사건 Presenter가 비웁니다.</summary>
        internal void Clear() => _moves.Clear();

        private static int IndexOf(IReadOnlyList<CombatEvent> events, CombatEvent target, int from)
        {
            if (target == null) return -1;
            for (int i = from; i < events.Count; i++)
            {
                if (ReferenceEquals(events[i], target)) return i;
            }
            return -1;
        }

        private static bool IsPassengerMove(CombatPlatformStepEvent step, CombatCharacterEvent moved)
        {
            EntityId id = moved.Final?.EntityId ?? EntityId.Empty;
            if (id.IsEmpty || moved.Expected?.Anchor == null) return false;
            IReadOnlyList<PlatformPassengerStep> passengers = step.Passengers;
            for (int i = 0; i < passengers.Count; i++)
            {
                if (passengers[i].EntityId == id && passengers[i].From == moved.Expected.Anchor.Value) return true;
            }
            return false;
        }
    }
}
