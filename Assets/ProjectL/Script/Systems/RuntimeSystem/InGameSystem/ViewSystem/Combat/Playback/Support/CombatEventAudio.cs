using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 결과 재생 사건의 효과음·배경음 호출입니다(Presenter 분리 설계 S5, 결정 Q-S2 A). 무엇을 낼지는 소리 표(<see cref="CombatEventSounds"/>) 한 곳이 답하고,
    /// 이 클래스는 그 단서를 AudioSystem에 냅니다(조각·조립 설계 BP8, 결정 Q-B4 A). 언제 내는지는 시계를 가진 쪽이 정합니다
    /// (틀의 사실 반영 전, 사망 조립의 소리 조각, 공격 연출 콜백, 걸음 레인 콜백).
    /// 프리셋과 유닛 소리 줄(공격·피격·사망)은 View DB에서 고르는 <see cref="CombatSoundPresets"/>가 답하고, AudioSystem에는 인덱스만 넘깁니다.
    /// 오디오·프리셋은 필수입니다(View 3라운드 W9-3).
    /// </summary>
    internal sealed class CombatEventAudio
    {
        private readonly IAudioSystemService _audio;
        private readonly CombatSoundPresets _presets;
        private readonly Func<EntityId, CharacterCombatFacts> _findCharacter;
        private readonly Action _playSniperBulletRoll;
        private readonly Action _stopSniperSkillAttack;
        private CombatUnitSoundSet _playerSkillAttack;
        private int _chapterKey = 1;
        private RailwayGimmickSpec _railway;
        private bool _sniperSkillAttackStarted;
        private IReadOnlyList<CombatEvent> _resultEvents = Array.Empty<CombatEvent>();

        /// <param name="audio">효과음·배경음 서비스입니다(필수).</param>
        /// <param name="presets">칸에 넣을 프리셋 번호를 답합니다(필수).</param>
        /// <param name="findCharacter">프리셋을 고를 유닛을 지금 보인 사실에서 찾습니다(Presenter 분리 설계 S1의 <see cref="CombatShownFacts.FindCharacter"/>).</param>
        internal CombatEventAudio(IAudioSystemService audio, CombatSoundPresets presets, Func<EntityId, CharacterCombatFacts> findCharacter)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _presets = presets ?? throw new ArgumentNullException(nameof(presets));
            _findCharacter = findCharacter ?? throw new ArgumentNullException(nameof(findCharacter));
            _playSniperBulletRoll = PlaySniperBulletRoll;
            _stopSniperSkillAttack = StopSniperSkillAttack;
        }

        internal void BindStage(int chapterKey, IReadOnlyList<StageGimmickSpec> gimmicks)
        {
            _chapterKey = chapterKey;
            _railway = null;
            for (int i = 0; i < gimmicks.Count; i++)
                if (gimmicks[i] is RailwayGimmickSpec railway)
                {
                    _railway = railway;
                    break;
                }
        }

        internal void BeginResult(CombatResult result)
        {
            _playerSkillAttack = CombatEventSounds.PlayerSkillAttackOf(result.PlayerSkill?.SkillKey ?? PlayerSkillKey.None);
            _resultEvents = result.Events;
        }

        internal void ClearResult()
        {
            _playerSkillAttack = null;
            _resultEvents = Array.Empty<CombatEvent>();
            // 발사하기 전 취소되거나 투사체 연출 없이 지나간 경로도 정리합니다.
            StopSniperSkillAttack();
        }

        /// <summary>마탄의 방향 전환과 화면에서 사라지는 시점에 실행할 오디오 콜백입니다.</summary>
        internal (Action Turned, Action Removed) PathAudioFor(CombatSpecialAttackKey? attack) =>
            attack.HasValue && attack.Value.Equals(CombatSpecialAttackKey.Skill(PlayerSkillKey.MagicBullet))
                ? (_playSniperBulletRoll, _stopSniperSkillAttack)
                : default;

        private void PlaySniperBulletRoll() => Play(CombatEventSounds.SniperBulletRoll);

        private void StopSniperSkillAttack()
        {
            if (!_sniperSkillAttackStarted)
                return;
            _audio.Stop(UnitEvent.Special_Sniper, AudioStopMode.Immediate);
            _sniperSkillAttackStarted = false;
        }

        /// <summary>
        /// 사건 하나의 소리를 지금 냅니다. 유닛 소리(공격·스킬·포효·사망)는 그 유닛의 줄을 모두 이 순간에 냅니다 — 시계가 없는 길(연출 없이 지나가는 공격·포효·반응 묶음 없는 사망,
        /// 전용 재생 경로)이라 줄의 시점·지연은 쓰지 않습니다(유닛 소리 계획 TP-5). 클립 시점을 지정한 스킬 전용 소리는 연출에서만 냅니다.
        /// 사망 소리는 보인 사실에 아직 사망이 반영되지 않았을 때만 냅니다(반영 전에 불러야 함).
        /// </summary>
        internal void Play(CombatEvent e)
        {
            if (_railway != null && e is CombatTurnEvent turn && turn.Kind == CombatEventKind.ControllerTurnStarted)
                PlayTrainWarning(turn.Final.CompletedControllerTurnCount + 1);
            if (e is CombatTraitStateEvent state)
                PlayStatusChanges(state);

            CombatUnitSoundSet unit = UnitSoundsOf(e);
            if (unit != null)
                PlayNow(unit);
            else
                Play(CombatEventSounds.For(e, _presets, _findCharacter));
        }

        // 기차는 진영 턴 종료에 발동합니다. 발동하는 턴의 시작에서 한 턴 먼저 경고합니다.
        private void PlayTrainWarning(long nextBoundary)
        {
            long turnsSinceFirst = nextBoundary - _railway.FirstActivationAfterControllerTurns;
            if (turnsSinceFirst >= 0 && turnsSinceFirst % _railway.RepeatIntervalControllerTurns == 0)
                _audio.Play(SfxEvent.TrainBell);
        }

        internal void PlayActivation(TraitActivationSnapshot activation)
        {
            AbilityEvent? ability = CombatEventSounds.AbilityOf(activation);
            if (ability.HasValue)
                _audio.Play(ability.Value);
        }

        internal void PlayAkimboKillChain() => _audio.Play(AbilityEvent.Akimbo);

        internal void PlayKillMark() => _audio.Play(EffectEvent.KillMark);

        private void PlayStatusChanges(CombatTraitStateEvent state)
        {
            if (state.Final.Health.IsDead || state.Final.Area != CharacterRuntimeArea.Field)
                return;
            if (CombatEventSounds.HasNewFire(state) ||
                (CombatEventSounds.IsFireTick(state) && HasHealthLossBefore(state)))
                _audio.Play(EffectEvent.Fire);
            if (CombatEventSounds.HasShieldGain(state))
                _audio.Play(EffectEvent.Shield);
            if (CombatEventSounds.HasMovementGain(state))
                _audio.Play(EffectEvent.MovementUp);
            if (CombatEventSounds.HasNewStatus(state, StatusEffectClassification.Debuff))
                _audio.Play(EffectEvent.StatusDown);
            if (CombatEventSounds.HasNewStatus(state, StatusEffectClassification.Buff))
                _audio.Play(EffectEvent.StatusUp);
        }

        // 생존한 화상 피해의 Core 결과에는 피해 사실 뒤에 그 화상의 남은 횟수를 소비한 상태 사실이 붙습니다.
        private bool HasHealthLossBefore(CombatTraitStateEvent state)
        {
            int index = 0;
            while (index < _resultEvents.Count && !ReferenceEquals(_resultEvents[index], state))
                index++;
            if (index == _resultEvents.Count)
                return false;

            for (int i = index - 1; i >= 0; i--)
            {
                if (_resultEvents[i] is CombatTraitStateEvent previous && previous.Final.EntityId == state.Final.EntityId)
                    return false;
                if (_resultEvents[i] is not CombatCharacterEvent health || health.Final.EntityId != state.Final.EntityId)
                    continue;
                return health.Kind == CombatEventKind.HealthChanged &&
                    health.Final.Health.CurrentHealth == state.Expected.Health.CurrentHealth &&
                    health.Final.Health.CurrentHealth < health.Expected.Health.CurrentHealth;
            }
            return false;
        }

        /// <summary>사건 하나의 유닛 소리 줄입니다(소리 표 <see cref="CombatEventSounds.UnitSoundsOf"/>). 유닛 소리가 없는 사건이거나 줄이 없으면 null입니다.</summary>
        internal CombatUnitSoundSet UnitSoundsOf(CombatEvent e) => CombatEventSounds.UnitSoundsOf(e, _presets, _findCharacter, _playerSkillAttack);

        /// <summary>
        /// 사망 조립(반응·추락·자폭 깜빡임)이 쓸 사망 소리 줄입니다. "보인 사실에 아직 사망이 반영 전"인지를 지금(조립 때) 한 번 판단하고,
        /// 반영 전이면 판단을 끝낸 줄(<see cref="CombatUnitSoundSet.Decided"/>), 이미 사망으로 보였으면 null입니다. 조립은 시작 바로 뒤에 사망을 반영하므로
        /// 낼 때 판단하면 End·지연 줄이 조용히 빠집니다(묶음 끝 검토 M1). 시계 없는 길(<see cref="PlayNow"/>)은 지금처럼 낼 때 판단합니다.
        /// </summary>
        internal CombatUnitSoundSet DeathSoundsForComposition(CombatEvent death)
        {
            CombatUnitSoundSet set = UnitSoundsOf(death);
            if (set?.Death == null) return set;
            return CombatEventSounds.IsUnshownDeath(set.Death, _findCharacter) ? set.Decided() : null;
        }

        /// <summary>맞은 유닛의 피격 소리 줄입니다. 외형에 피격 줄이 비어 있으면 피격 시작에 공용 프리셋을 사용합니다.</summary>
        internal CombatUnitSoundSet HitSoundsOf(EntityId subject)
        {
            CharacterCombatFacts unit = _findCharacter(subject);
            return unit == null ? null : CombatUnitSoundSet.ForHit(unit.CharacterKey, _presets.UnitSounds(unit.CharacterKey), _presets.Damage(unit));
        }

        /// <summary>유닛 소리 줄을 지금 냅니다(유닛 소리 계획 TP-5). 클립 시점을 지정한 스킬 전용 소리는 연출이 없으면 건너뜁니다.</summary>
        internal void PlayNow(CombatUnitSoundSet set)
        {
            if (set == null) return;
            for (int i = 0; i < set.Rows.Count; i++)
            {
                CombatUnitSoundCue row = set.Rows[i];
                if (set.IsPlayerSkillAttack && row.Anchor != CombatCueAnchor.Start)
                    continue;
                Play(CueOf(set, row));
            }
        }

        /// <summary>
        /// 유닛 소리 줄 하나의 단서입니다(소리 표 <see cref="CombatEventSounds.UnitSound"/>). 판단을 끝내지 않은 사망 줄(<see cref="CombatUnitSoundSet.Death"/>가 있음 — 시계 없는 길)은
        /// 보인 사실에 아직 사망이 반영되지 않았을 때만 있으므로 반영 전에 물어야 합니다. 소리 조각이 시작하는 순간에 부릅니다.
        /// </summary>
        internal CombatSoundCue CueOf(CombatUnitSoundSet set, CombatUnitSoundCue row)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (row == null) throw new ArgumentNullException(nameof(row));
            if (set.Death != null && !CombatEventSounds.IsUnshownDeath(set.Death, _findCharacter))
                return CombatSoundCue.None;
            if (set.Slot is CombatUnitSoundSlot.Hit or CombatUnitSoundSlot.Death)
                return CombatEventSounds.UnitSound(set.Slot, _presets.Reaction(set.CharacterKey, row.Sound));
            return CombatEventSounds.SoundOf(set, row);
        }

        /// <summary>걸음 소리입니다. 걸음 레인이 걸음 시작에 부릅니다.</summary>
        internal void PlayMovement(CharacterCombatFacts unit) => Play(CombatEventSounds.Movement(unit, _presets));

        /// <summary>
        /// 소리 표가 고른 단서 하나를 AudioSystem에 냅니다. 소리 없음이면 아무것도 하지 않습니다. 사건 소리·걸음 소리·투사체·피격 소리가 모두 이 입구를 지납니다
        /// (투사체·피격 소리 묶음 끝 검토 낮음 4). 단서는 소리 표(<see cref="CombatEventSounds"/>)의 함수로 만듭니다.
        /// </summary>
        internal void Play(CombatSoundCue cue)
        {
            switch (cue.Kind)
            {
                case CombatSoundCueKind.PlayerSkillAttack:
                    UnitEvent skillSlot = cue.UnitSlot.Value;
                    _audio.RequestPlayerSkillAttackSound(skillSlot);
                    if (skillSlot == UnitEvent.Special_Sniper)
                        _sniperSkillAttackStarted = true;
                    break;
                case CombatSoundCueKind.UnitAttack:
                    _audio.PlayUnitAttack(cue.AttackSlotIndex);
                    break;
                case CombatSoundCueKind.Effect:
                case CombatSoundCueKind.EffectWithoutPreset:
                    if (cue.UnitSlot.HasValue) _audio.Play(cue.UnitSlot.Value, cue.Preset);
                    else if (cue.EffectSlot.HasValue) _audio.Play(cue.EffectSlot.Value, cue.Preset);
                    else _audio.Play(cue.Slot, cue.Preset);
                    break;
                case CombatSoundCueKind.BackgroundPreset:
                    if (cue.PlayStageChanger) _audio.Play(AmbgmEvent.StageChanger);
                    ChapterBgm.Apply(_audio, _chapterKey, cue.Preset);
                    break;
            }
        }
    }
}
