using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.PlayerDirectorSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Entry
{
    /// <summary>등록된 보스 인트로가 끝나기 전까지 게임 UI의 표시를 보류합니다.</summary>
    internal sealed class CombatBossIntroPresentation
    {
        private readonly IViewStageTableQuery _stages;
        private readonly IPlayerDirectorSystemService _directors;
        private readonly Scene _scene;
        private readonly IAudioSystemService _audio;
        private int _chapterKey;
        private readonly List<Behaviour> _hiddenLabels = new();
        private readonly List<CanvasGroup> _uiMasks = new();
        private readonly List<OptionUI> _blockedOptions = new();
        private PlayerDirectorKey _key;
        private PlayerDirectorHandle? _handle;
        private BossIntroTimeline _preparedTimeline;

        internal CombatBossIntroPresentation(IViewStageTableQuery stages, IPlayerDirectorSystemService directors, Scene scene, IAudioSystemService audio)
        {
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
            _directors = directors ?? throw new ArgumentNullException(nameof(directors));
            _scene = scene;
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        }

        internal bool IsPending => _key != PlayerDirectorKey.None;

        internal void Prepare(int stageKey, int chapterKey)
        {
            _chapterKey = chapterKey;
            if (_stages.TryGetViewStage(stageKey, out var stage))
                _key = stage.Intro;
        }

        internal void HideGameplayUI()
        {
            if (!IsPending) return;

            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.GetComponentInParent<PlayerDirectorNotifire>(true) != null)
                        continue;

                    // UI 검증과 씬 바인딩이 진행되는 동안 Canvas와 Raycaster는 켜 둡니다.
                    Mask(canvas.gameObject);
                }
            }

            // 유지 UI를 가려도 로딩 화면은 기존 Reveal을 마쳐야 합니다.
            var globalRoots = new HashSet<Transform>();
            foreach (GlobalUIBase ui in UnityEngine.Object.FindObjectsByType<GlobalUIBase>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ui.gameObject.scene == _scene)
                    continue;
                Canvas[] parents = ui.GetComponentsInParent<Canvas>(true);
                if (parents.Length != 0)
                    globalRoots.Add(parents[parents.Length - 1].transform);
            }

            foreach (Transform root in globalRoots)
            {
                foreach (Transform child in root)
                {
                    GlobalUIBase ui = child.GetComponent<GlobalUIBase>();
                    if (ui != null && ui.ID == UIId.Loading)
                        continue;

                    Mask(child.gameObject);
                    foreach (OptionUI option in child.GetComponentsInChildren<OptionUI>(true))
                    {
                        if (option.CinematicInputBlocked) continue;
                        _blockedOptions.Add(option);
                        option.CinematicInputBlocked = true;
                    }
                }
            }
        }

        internal void HideUnitHealthLabels()
        {
            if (!IsPending) return;

            foreach (GameObject root in _scene.GetRootGameObjects())
                foreach (FieldUnitView unit in root.GetComponentsInChildren<FieldUnitView>(true))
                {
                    Behaviour label = unit.HealthLabel;
                    if (label == null || !label.enabled) continue;
                    _hiddenLabels.Add(label);
                    label.enabled = false;
                }
        }

        internal FieldUnitView PrepareBossEntrance()
        {
            if (!IsPending) return null;

            foreach (GameObject root in _scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent(out PlayerDirectorNotifire notifier) || notifier.Key != _key)
                    continue;

                _preparedTimeline = root.GetComponent<BossIntroTimeline>();
                return _preparedTimeline?.PrepareEntrance();
            }

            return null;
        }

        internal bool Tick()
        {
            try
            {
                if (_handle == null)
                {
                    PlayerDirectorHandle handle = _directors.GetHandle(_key);
                    _handle = handle;
                    handle.Play();
                    _audio.Play(SfxEvent.Cinematic, _chapterKey - 1);
                    return false;
                }
                if (_handle.Value.IsPlaying)
                    return false;

                Release(stop: false);
                return true;
            }
            catch
            {
                Cancel();
                throw;
            }
        }

        internal void Cancel() => Release(stop: true);

        private void Release(bool stop)
        {
            PlayerDirectorHandle? handle = _handle;
            _handle = null;
            _key = PlayerDirectorKey.None;
            try
            {
                if (stop && handle.HasValue)
                {
                    try { handle.Value.Stop(); }
                    finally { _audio.Stop(SfxEvent.Cinematic, AudioStopMode.Immediate); }
                }
            }
            finally
            {
                if (_preparedTimeline != null)
                    _preparedTimeline.CancelEntrance();
                _preparedTimeline = null;
                handle?.Dispose();
                foreach (Behaviour component in _hiddenLabels)
                    if (component != null) component.enabled = true;
                _hiddenLabels.Clear();

                foreach (OptionUI option in _blockedOptions)
                    if (option != null) option.CinematicInputBlocked = false;
                _blockedOptions.Clear();

                foreach (CanvasGroup mask in _uiMasks)
                {
                    if (mask == null) continue;
                    mask.alpha = 1f;
                    mask.interactable = true;
                    mask.blocksRaycasts = true;
                    UnityEngine.Object.Destroy(mask);
                }
                _uiMasks.Clear();
            }
        }

        private void Mask(GameObject target)
        {
            CanvasGroup mask = target.AddComponent<CanvasGroup>();
            mask.alpha = 0f;
            mask.interactable = false;
            mask.blocksRaycasts = false;
            _uiMasks.Add(mask);
        }
    }
}
