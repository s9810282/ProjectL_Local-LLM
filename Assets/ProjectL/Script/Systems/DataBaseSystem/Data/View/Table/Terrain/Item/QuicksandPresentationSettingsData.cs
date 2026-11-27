using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item
{
    /// <summary>
    /// 모래지옥이 유닛을 옮기는 연출의 불변 설정입니다(모래지옥 View 설계 QS2). 입구에서 가라앉기 → 바닥 아래에서 숨음 → 출구에서 올라오기의 시간·깊이와
    /// 두 순간(가라앉기 시작·올라오기 끝)의 큐, 두 순간(가라앉기 시작·올라오기 시작)의 소리 프리셋입니다. 출구 고르기·착지 같은 규칙은 Core가 정하고 여기에는 없습니다.
    /// 모래지옥 지형 외형(<see cref="TerrainVisualData"/>)만 이 값을 가집니다.
    /// </summary>
    internal sealed class QuicksandPresentationSettingsData
    {
        /// <summary>입구에서 깊이만큼 가라앉는 시간(초, 0 이상)입니다.</summary>
        internal float SinkSeconds { get; }

        /// <summary>가라앉는 깊이이자 출구에서 올라오기 시작하는 깊이입니다(필드 위쪽 축 기준 월드 단위, 0 이상).</summary>
        internal float Depth { get; }

        /// <summary>바닥 아래에 숨어 있는 시간(초, 0 이상)입니다. 이 동안 몸은 출구 아래 깊이에 있습니다.</summary>
        internal float HiddenSeconds { get; }

        /// <summary>출구에서 올라오는 시간(초, 0 이상)입니다.</summary>
        internal float RiseSeconds { get; }

        /// <summary>올라오며 위쪽 축으로 도는 바퀴 수(0 이상)입니다. 0이면 돌지 않습니다.</summary>
        internal float RiseTurns { get; }

        /// <summary>가라앉기 시작 순간의 효과음 프리셋입니다. -1이면 프리셋 없이 냅니다.</summary>
        internal int SinkSoundPreset { get; }

        /// <summary>올라오기 시작 순간의 효과음 프리셋입니다. -1이면 프리셋 없이 냅니다.</summary>
        internal int RiseSoundPreset { get; }

        /// <summary>가라앉기 시작(Start)·올라오기 끝(End)의 이펙트·흔들림 큐입니다. 자리는 참가자 몸이고 지연은 0입니다(큐 칸 <see cref="CombatCueEvent.Quicksand"/>).</summary>
        internal CombatEventCues Cues { get; }

        /// <summary>올라오기가 시작하는 시각(조립 시작부터 초)입니다.</summary>
        internal float RiseStartSeconds => SinkSeconds + HiddenSeconds;

        /// <summary>옮기기 전체 시간(초)입니다.</summary>
        internal float TotalSeconds => SinkSeconds + HiddenSeconds + RiseSeconds;

        /// <exception cref="ArgumentOutOfRangeException">시간·깊이·바퀴 수가 유한한 0 이상이 아니거나 프리셋이 -1 미만일 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙(<see cref="CombatCueEvent.Quicksand"/>)에 맞지 않을 때입니다.</exception>
        internal QuicksandPresentationSettingsData(float sinkSeconds, float depth, float hiddenSeconds, float riseSeconds, float riseTurns,
            int sinkSoundPreset, int riseSoundPreset, CombatEventCues cues)
        {
            CombatPresentationSettingsData.ValidateSeconds(sinkSeconds, nameof(sinkSeconds));
            RequireNonNegative(depth, nameof(depth), "모래지옥 깊이");
            CombatPresentationSettingsData.ValidateSeconds(hiddenSeconds, nameof(hiddenSeconds));
            CombatPresentationSettingsData.ValidateSeconds(riseSeconds, nameof(riseSeconds));
            RequireNonNegative(riseTurns, nameof(riseTurns), "모래지옥 올라오기 바퀴 수");
            CombatPresentationSettingsData.ValidateSoundPreset(sinkSoundPreset, nameof(sinkSoundPreset));
            CombatPresentationSettingsData.ValidateSoundPreset(riseSoundPreset, nameof(riseSoundPreset));
            if (cues == null) throw new ArgumentNullException(nameof(cues));
            CombatPresentationCueRules.Require(cues, CombatCueEvent.Quicksand, "[QuicksandPresentationSettingsData]");
            SinkSeconds = sinkSeconds;
            Depth = depth;
            HiddenSeconds = hiddenSeconds;
            RiseSeconds = riseSeconds;
            RiseTurns = riseTurns;
            SinkSoundPreset = sinkSoundPreset;
            RiseSoundPreset = riseSoundPreset;
            Cues = cues;
        }

        private static void RequireNonNegative(float value, string name, string what)
        {
            if (!CombatPresentationValueRules.IsNonNegative(value))
                throw new ArgumentOutOfRangeException(name, $"{what}는 유한한 0 이상의 값이어야 합니다.");
        }
    }
}
