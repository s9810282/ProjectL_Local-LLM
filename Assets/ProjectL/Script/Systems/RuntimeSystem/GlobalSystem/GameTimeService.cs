using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.ServiceKeys.Runtime;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem
{
    public interface IGameTimeService : IServiceModule
    {
        int SelectedCombatRate { get; }
        void EnterCombatScene();
        void ExitCombatScene();
        void SetCombatPlaybackActive(bool active);
        int CycleCombatRate();
        IDisposable Pause();
    }

    /// <summary>전투 배속과 설정창 일시정지를 Unity 시간과 FMOD에 함께 적용합니다.</summary>
    internal sealed class GameTimeService : IGameTimeService, ISystemPostBindService, ISystemShutdown
    {
        private const int DefaultRate = 1;
        private const int MaxRate = 3;
        private const string CombatRatePreferenceKey = "ProjectL.Combat.Speed";

        private IAudioSystemService _audio;
        private bool _combatSceneActive;
        private bool _combatPlaybackActive;
        private bool _combatRateDirty;
        private PauseScope _pause;
        private float _resumeTimeScale;
        private bool _resumeAudioPaused;

        public int SelectedCombatRate { get; private set; } = DefaultRate;

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            _audio = resolver.GetService(SystemGroupsService.Global).AudioServiceCommand
                ?? throw new InvalidOperationException("[GameTimeService] AudioServiceCommand가 필요합니다.");
            int savedRate = PlayerPrefs.GetInt(CombatRatePreferenceKey, DefaultRate);
            SelectedCombatRate = savedRate is >= DefaultRate and <= MaxRate ? savedRate : DefaultRate;
        }

        public void EnterCombatScene()
        {
            if (_combatSceneActive)
                throw new InvalidOperationException("[GameTimeService] 전투 배속 수명이 이미 시작되었습니다.");

            _audio.BeginCombatPlayback();
            _combatSceneActive = true;
            ApplyTimeScale(DefaultRate);
        }

        public void ExitCombatScene()
        {
            if (!_combatSceneActive) return;

            _combatSceneActive = false;
            _combatPlaybackActive = false;
            try
            {
                _audio.EndCombatPlayback();
            }
            finally
            {
                ApplyTimeScale(DefaultRate);
                SaveCombatRate();
            }
        }

        public void SetCombatPlaybackActive(bool active)
        {
            // 씬 이탈 뒤의 정리 및 같은 국면의 반복 관측은 배속을 다시 쓰지 않습니다.
            if (!_combatSceneActive || _combatPlaybackActive == active) return;

            ApplyCombatRate(active ? SelectedCombatRate : DefaultRate);
            _combatPlaybackActive = active;
        }

        public int CycleCombatRate()
        {
            // 씬 이탈 직전의 입력과 설정창이 열린 동안의 입력은 무시합니다.
            if (!_combatSceneActive || _pause != null) return SelectedCombatRate;

            int nextRate = SelectedCombatRate == MaxRate ? DefaultRate : SelectedCombatRate + 1;
            if (_combatPlaybackActive) ApplyCombatRate(nextRate);
            SelectedCombatRate = nextRate;
            _combatRateDirty = true;
            return SelectedCombatRate;
        }

        public IDisposable Pause()
        {
            if (_pause != null)
                throw new InvalidOperationException("[GameTimeService] 일시정지가 이미 적용되었습니다.");

            var scope = new PauseScope(this);
            _resumeTimeScale = Time.timeScale;
            _resumeAudioPaused = _audio.IsGamePaused;
            _audio.SetGamePaused(true);
            Time.timeScale = 0f;
            _pause = scope;
            return scope;
        }

        private void ApplyCombatRate(int rate)
        {
            float audioRate = 1f + (rate - 1f) / 2f;
            _audio.SetCombatPlaybackRate(audioRate);
            ApplyTimeScale(rate);
        }

        private void SaveCombatRate()
        {
            if (!_combatRateDirty) return;

            // 배속 버튼을 누르는 프레임의 디스크 쓰기를 피합니다.
            PlayerPrefs.SetInt(CombatRatePreferenceKey, SelectedCombatRate);
            PlayerPrefs.Save();
            _combatRateDirty = false;
        }

        private void ApplyTimeScale(float scale)
        {
            if (_pause == null) Time.timeScale = scale;
            else _resumeTimeScale = scale;
        }

        private void Resume(PauseScope scope)
        {
            if (_pause != scope) return;

            _pause = null;
            try { _audio.SetGamePaused(_resumeAudioPaused); }
            finally { Time.timeScale = _resumeTimeScale; }
        }

        public void Shutdown()
        {
            try { ExitCombatScene(); }
            finally { _pause?.Dispose(); }
        }

        private sealed class PauseScope : IDisposable
        {
            private readonly GameTimeService _owner;

            internal PauseScope(GameTimeService owner) => _owner = owner;

            public void Dispose() => _owner.Resume(this);
        }
    }
}
