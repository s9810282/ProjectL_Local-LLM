using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 모래지옥 발동(사건 89)의 해석입니다(모래지옥 View 설계 QS3, 계획 Tc.4). Core는 발동마다 89 → 발동자 Moved → (교환이면) 상대 Moved → 착지 효과 순으로 내고,
    /// 89가 두 Moved 사건 객체를 그대로 가리킵니다(<see cref="CombatQuicksandEvent.InitiatorMove"/>·<see cref="CombatQuicksandEvent.PartnerMove"/>).
    /// 이동 원인의 모래지옥 표지는 Core 계약 안쪽이라 View는 이 참조로만 모래지옥 이동을 알아봅니다(칸·이름으로 추측하지 않음).
    /// 89의 연출이 두 유닛을 옮기므로 결과 시작에 두 Moved를 공용 표지(<see cref="CombatClaimedMoves"/>)에 넣어 이동 표시가 사실만 맞추게 합니다.
    /// "누가 어느 모래지옥을 떠나 어느 모래지옥에 닿나"(발동자 = 입구 → 출구, 상대 = 출구 → 입구)의 원본도 여기 한 곳입니다.
    /// </summary>
    internal static class CombatQuicksandActivations
    {
        /// <summary>발동 하나의 참가자 하나입니다.</summary>
        internal readonly struct Participant
        {
            internal Participant(CombatCharacterEvent move, StaticTerrainFact leaving, StaticTerrainFact arriving)
            {
                Move = move;
                Leaving = leaving;
                Arriving = arriving;
            }

            /// <summary>그 참가자의 강제 이동 사건(결과의 원본)입니다. <c>Final</c>이 도착 배치입니다.</summary>
            internal CombatCharacterEvent Move { get; }

            /// <summary>떠나는 모래지옥입니다(발동자 = 입구, 상대 = 출구).</summary>
            internal StaticTerrainFact Leaving { get; }

            /// <summary>닿는 모래지옥입니다(발동자 = 출구, 상대 = 입구).</summary>
            internal StaticTerrainFact Arriving { get; }
        }

        /// <summary>결과의 모든 모래지옥 발동이 옮긴 이동을 공용 표지에 넣습니다. 결과 시작에 사건 Presenter가 부릅니다(표지는 먼저 비워 둠).</summary>
        internal static void Claim(CombatResult result, CombatClaimedMoves claimed)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (claimed == null) throw new ArgumentNullException(nameof(claimed));
            IReadOnlyList<CombatEvent> events = result.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is not CombatQuicksandEvent pit) continue;
                foreach (Participant participant in ParticipantsOf(pit))
                    claimed.Claim(participant.Move);
            }
        }

        /// <summary>
        /// 발동의 참가자입니다. 순간 이동이면 하나(발동자), 교환이면 둘(발동자, 상대) 순입니다.
        /// 참가자 나열의 원본은 이것 하나입니다 — 표지 채우기(<see cref="Claim"/>)·처리기의 조립·사실 반영이 모두 부릅니다(묶음 끝 검토 L4).
        /// </summary>
        internal static Participant[] ParticipantsOf(CombatQuicksandEvent pit)
        {
            if (pit == null) throw new ArgumentNullException(nameof(pit));
            var initiator = new Participant(pit.InitiatorMove, pit.Entry, pit.Exit);
            return pit.PartnerMove == null
                ? new[] { initiator }
                : new[] { initiator, new Participant(pit.PartnerMove, pit.Exit, pit.Entry) };
        }

        /// <summary>
        /// 큐 묶음에서 한 기준 시점의 이펙트·흔들림만 고른 묶음입니다(계획 TP-6). 숨은 모래지옥 쪽 시점의 큐를 통째로 빼려고 시작·끝을 나눠 붙입니다.
        /// 모래지옥 칸은 플래시를 둘 수 없어 플래시는 늘 없습니다.
        /// </summary>
        internal static CombatEventCues CuesAt(CombatEventCues cues, CombatCueAnchor anchor)
        {
            if (cues == null) throw new ArgumentNullException(nameof(cues));
            var effects = new List<CombatEffectCue>(cues.Effects.Count);
            for (int i = 0; i < cues.Effects.Count; i++)
            {
                if (cues.Effects[i].Anchor == anchor) effects.Add(cues.Effects[i]);
            }
            var shakes = new List<CombatShakeCue>(cues.Shakes.Count);
            for (int i = 0; i < cues.Shakes.Count; i++)
            {
                if (cues.Shakes[i].Anchor == anchor) shakes.Add(cues.Shakes[i]);
            }
            return new CombatEventCues(effects, shakes, null);
        }
    }
}
