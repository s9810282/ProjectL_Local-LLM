using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item
{
    /// <summary>
    /// 분기공이 턴 끝에 분출하는 연출의 불변 설정입니다(분기공 View 설계 FM2). 분출 순간의 큐·소리와, 분출 시작부터 그 대상의 체력 사건이 시작할 때까지의 시간입니다.
    /// 추첨·체력 손실·보호막 같은 규칙은 Core가 정하고 여기에는 없습니다. 분기공 지형 외형(<see cref="TerrainVisualData"/>)만 이 값을 가집니다.
    /// </summary>
    internal sealed class FumarolePresentationSettingsData
    {
        /// <summary>분출 시작부터 대상의 체력 사건(피격)이 시작할 때까지의 시간(초, 0 이상)입니다. 0이면 분출과 같은 순간에 맞습니다.</summary>
        internal float HitDelaySeconds { get; }

        /// <summary>분출 시작 순간의 효과음 프리셋입니다. -1이면 프리셋 없이 냅니다.</summary>
        internal int EruptionSoundPreset { get; }

        /// <summary>분출 시작(Start)의 이펙트·흔들림 큐입니다. 자리는 사건 칸(분기공 칸)·주체 몸(대상)입니다(큐 칸 <see cref="CombatCueEvent.Fumarole"/>).</summary>
        internal CombatEventCues Cues { get; }

        /// <exception cref="ArgumentOutOfRangeException">시간이 유한한 0 이상이 아니거나 프리셋이 -1 미만일 때입니다.</exception>
        /// <exception cref="ArgumentException">큐가 칸 규칙(<see cref="CombatCueEvent.Fumarole"/>)에 맞지 않을 때입니다.</exception>
        internal FumarolePresentationSettingsData(float hitDelaySeconds, int eruptionSoundPreset, CombatEventCues cues)
        {
            CombatPresentationSettingsData.ValidateSeconds(hitDelaySeconds, nameof(hitDelaySeconds));
            CombatPresentationSettingsData.ValidateSoundPreset(eruptionSoundPreset, nameof(eruptionSoundPreset));
            if (cues == null) throw new ArgumentNullException(nameof(cues));
            CombatPresentationCueRules.Require(cues, CombatCueEvent.Fumarole, "[FumarolePresentationSettingsData]");
            HitDelaySeconds = hitDelaySeconds;
            EruptionSoundPreset = eruptionSoundPreset;
            Cues = cues;
        }
    }
}
