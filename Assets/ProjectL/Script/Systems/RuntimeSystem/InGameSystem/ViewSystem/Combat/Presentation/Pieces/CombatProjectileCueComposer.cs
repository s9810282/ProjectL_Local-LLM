using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces
{
    /// <summary>한 탄의 소리를 연결할 발사·접촉 시점입니다. 별도 시각이나 접촉 상태를 소유하지 않습니다.</summary>
    internal readonly struct CombatProjectileCueTiming
    {
        internal CombatProjectileCueTiming(CombatPieceStart flight, CombatPieceStart contact)
        {
            Flight = flight;
            Contact = contact;
        }

        internal CombatPieceStart Flight { get; }
        internal CombatPieceStart Contact { get; }
    }

    /// <summary>원거리 클립의 탄별 시점에 투사체 소리 프리셋·지연을 붙입니다.</summary>
    internal static class CombatProjectileCueComposer
    {
        // 호출 조립이 인자와 시점을 검사합니다. 소리가 없는 프리셋은 시점 조회도 하지 않습니다.
        // 탄별 시점은 기준 시점 표에서 읽습니다. 투사체 소리는 탄별 시점을 넣는 원거리 클립 조립만 넘깁니다
        // (옛 "시점이 없으면 코드 모션의 Event1·첫 실제 피격" 길은 코드 모션과 함께 걷음, 포효 설계 RA8).
        internal static void Add(CombatComposition composition, CombatCueAnchors anchors, CombatEventAudio sound,
            CombatProjectileSounds settings)
        {
            if (settings == null) return;
            IReadOnlyList<CombatProjectileCueTiming> timings = anchors.ProjectileTimings;
            AddSound(composition, sound, CombatEventSounds.ProjectileFlight(settings.FlightPreset), settings.FlightDelay,
                timings, flight: true);
            AddSound(composition, sound, CombatEventSounds.ProjectileImpact(settings.ImpactPreset), settings.ImpactDelay,
                timings, flight: false);
        }

        private static void AddSound(CombatComposition composition, CombatEventAudio sound, CombatSoundCue cue,
            float delay, IReadOnlyList<CombatProjectileCueTiming> timings, bool flight)
        {
            if (cue.Kind == CombatSoundCueKind.None) return;
            if (timings == null)
                throw new InvalidOperationException("[CombatProjectileCueComposer] 투사체 소리는 탄별 시점이 있는 원거리 클립 조립만 받습니다.");
            for (int i = 0; i < timings.Count; i++)
            {
                CombatPieceStart start = flight ? timings[i].Flight : timings[i].Contact;
                CombatPieceStart delayed = start.Kind == CombatPieceStartKind.AtStart
                    ? CombatPieceStart.AtStart(start.Delay + delay)
                    : CombatPieceStart.After(start.Item, start.Signal, start.Delay + delay);
                composition.Add(new CombatEventSoundPiece(sound, () => cue), delayed);
            }
        }
    }
}
