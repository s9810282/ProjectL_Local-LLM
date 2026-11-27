using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 입력(배치 Drag·전투 유닛 선택·공격 조준)이 내는 유닛 효과음 창구입니다. 오디오와 프리셋 번호를 함께 가져,
    /// "소리를 내면 번호도 있어야 한다"는 짝을 한 객체로 둡니다. 번호가 없으면(<see cref="CombatSoundPresets.None"/>) 내지 않는 규칙은
    /// <see cref="CombatSoundPresets.IsSound"/> 한 곳입니다.
    /// </summary>
    /// <remarks>씬 조립 때 오디오 서비스와 공용 프리셋 조회를 연결합니다.</remarks>
    internal sealed class CombatInputSounds
    {
        private readonly IAudioSystemService _audio;
        private readonly CombatSoundPresets _presets;

        internal CombatInputSounds(IAudioSystemService audio, CombatSoundPresets presets)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _presets = presets ?? throw new ArgumentNullException(nameof(presets));
        }

        /// <summary>유닛 하나의 선택·취소 소리 번호입니다. 배치 Drag는 집을 때 받아 두었다가 취소 때 같은 번호를 냅니다.</summary>
        internal int PresetOf(UnitEvent slot, CharacterData unit)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            return _presets.Unit(slot, unit.CharacterKey, unit.Owner);
        }

        internal void PlayPick(EntityKey key, Owner owner) =>
            Play(UnitEvent.UnitPick, _presets.Unit(UnitEvent.UnitPick, key, owner));

        /// <summary>번호가 있으면 효과음 칸 하나를 냅니다.</summary>
        internal void Play(UnitEvent slot, int preset)
        {
            if (CombatSoundPresets.IsSound(preset))
                _audio.Play(slot, preset);
        }
    }
}
