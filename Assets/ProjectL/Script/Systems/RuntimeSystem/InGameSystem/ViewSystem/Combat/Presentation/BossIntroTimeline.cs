using System;
using System.Collections.Generic;
using Cinemachine;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.PlayerDirectorSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Entry;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.Timeline;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation
{
    /// <summary>
    /// 고정 카메라와 Canvas를 씬에 연결하고, 전투에서 생성된 보스를 재생 전에 연결합니다.
    /// 보스 등장은 이 시네마틱이 맡습니다. 진입 준비 때 보스를 숨겨 맵 생성 연출의 적 상승에서 빠지게 하고, 시네마틱이 보스를 처음 보입니다
    /// (보스 예외 설계 BE1·BE2, 2026-11-24). 숨김은 이 클래스 하나가 쥐고, 보이는 순간은 파열 부품이 있으면 그 신호, 없으면 재생 직전입니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    [MovedFrom(true, sourceClassName: "Stage1BossIntro")]
    public sealed class BossIntroTimeline : MonoBehaviour, IPlayerDirectorPreparation
    {
        [SerializeField] private EntityKey bossKey = EntityKey.Unit_Stage1Boss;
        [SerializeField] private AnimationTrack bossTrack;
        [SerializeField] private TrackAsset cameraTrack;
        [SerializeField] private CinemachineShot combatCameraShot;
        [SerializeField] private CinemachineVirtualCameraBase combatCamera;
        [Tooltip("카메라의 조준 오프셋을 보스 콜라이더 중심 대신 보스 루트에서 잽니다.")]
        [SerializeField] private bool aimFromBossRoot;
        [SerializeField] private Canvas cinematicCanvas;
        [SerializeField] private CartoonBossRoar cartoonRoar;
        [SerializeField] private CartoonBossEruption cartoonEruption;

        private PlayableDirector _director;
        private bool _sceneBound;
        private UnitClipChannel _bossChannel;
        private readonly List<(CinemachineVirtualCamera Camera, Transform LookAt,
            CinemachineComposer Composer, Vector3 Offset)> _cameraTargets = new();
        // 진입 준비부터 시네마틱이 보스를 보일 때까지 보스 Renderer를 끕니다. 비어 있으면 숨긴 보스가 없습니다.
        private FieldUnitView _heldBoss;
        private CombatEntryVisibility _heldVisibility;

        private void OnEnable()
        {
            _director = GetComponent<PlayableDirector>();
            _director.stopped += Finish;
        }

        private void OnDisable()
        {
            if (_director != null)
            {
                _director.stopped -= Finish;
            }

            Finish(_director);
        }

        [ContextMenu("Play Boss Intro")]
        private void PlayInCombat()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            _director.Stop();
            _director.time = _director.initialTime;
            if (!_sceneBound)
            {
                BindScene(_director);
            }
            Prepare(_director);
            _director.Play();
        }

        void IPlayerDirectorPreparation.BindScene(PlayableDirector director) => BindScene(director);

        private void BindScene(PlayableDirector director)
        {
            _sceneBound = false;
            Camera mainCamera = Camera.main;
            CinemachineBrain brain = mainCamera != null ? mainCamera.GetComponent<CinemachineBrain>() : null;

            if (bossTrack == null || cameraTrack == null || combatCameraShot == null ||
                combatCamera == null || cinematicCanvas == null || brain == null)
            {
                throw new InvalidOperationException($"[BossIntroTimeline] {name}의 씬 또는 타임라인 바인딩이 없습니다.");
            }

            director.SetGenericBinding(cameraTrack, brain);
            director.SetReferenceValue(combatCameraShot.VirtualCamera.exposedName, combatCamera);
            cinematicCanvas.enabled = false;
            _sceneBound = true;
        }

        void IPlayerDirectorPreparation.Prepare(PlayableDirector director) => Prepare(director);

        /// <summary>
        /// 시네마틱이 등장시킬 보스를 찾아 숨기고 돌려줍니다. 진입 연출은 돌려받은 보스를 맵 생성의 적 상승에서 뺍니다(설계 BE1).
        /// 파열 부품 유무와 상관없이 늘 숨깁니다. 같은 보스를 이미 숨겼으면 그대로 돌려줍니다.
        /// </summary>
        internal FieldUnitView PrepareEntrance()
        {
            FieldUnitView boss = FindBoss();
            if (boss == null)
                throw new InvalidOperationException($"[BossIntroTimeline] 등장 연출 대상 {bossKey}가 씬에 없습니다.");
            if (_heldVisibility != null && _heldBoss == boss) return boss;

            RevealEntrance();
            _heldBoss = boss;
            _heldVisibility = new CombatEntryVisibility(boss.transform);
            _heldVisibility.Hide();
            return boss;
        }

        /// <summary>숨긴 보스를 보입니다. 숨긴 보스가 없으면 아무것도 하지 않습니다(한 번만 보임).</summary>
        private void RevealEntrance()
        {
            CombatEntryVisibility visibility = _heldVisibility;
            _heldVisibility = null;
            _heldBoss = null;
            visibility?.Restore();
        }

        /// <summary>파열 효과를 끄고, 아직 숨어 있는 보스를 보입니다(시네마틱 끝·취소). 보스가 숨은 채 남지 않습니다.</summary>
        internal void CancelEntrance()
        {
            try
            {
                if (cartoonEruption != null)
                    cartoonEruption.ResetEffect();
            }
            finally
            {
                RevealEntrance();
            }
        }

        private void Prepare(PlayableDirector director)
        {
            FieldUnitView boss = _sceneBound ? FindBoss() : null;
            Animator animator = boss != null ? boss.GetComponent<Animator>() : null;
            if (animator == null)
            {
                throw new InvalidOperationException($"[BossIntroTimeline] {bossKey}의 씬 바인딩과 Animator가 필요합니다.");
            }

            director.SetGenericBinding(bossTrack, animator);
            BindCameraTargets(director, boss);
            if (cartoonRoar != null)
                cartoonRoar.Bind(director, animator.transform);
            // 파열 부품이 있으면 그 신호 순간에, 없으면 재생 직전(지금)에 보스를 보입니다(설계 BE2·Q-BE3 A).
            // 재생은 이 함수 바로 뒤라, 첫 자세는 같은 프레임의 Director 평가가 적용합니다.
            if (cartoonEruption != null)
                cartoonEruption.Bind(director, boss, RevealEntrance);
            else
                RevealEntrance();
            _bossChannel = boss.ClipChannel;
            _bossChannel?.SuspendForTimeline();
            cinematicCanvas.enabled = true;
        }

        /// <summary>컷씬의 카메라가 실제 생성된 보스를 바라보도록 샷별 조준점을 적용합니다.</summary>
        private void BindCameraTargets(PlayableDirector director, FieldUnitView boss)
        {
            RestoreCameraTargets();
            foreach (TimelineClip clip in cameraTrack.GetClips())
            {
                if (clip.asset is not CinemachineShot shot || shot == combatCameraShot)
                {
                    continue;
                }

                CinemachineVirtualCamera camera = shot.VirtualCamera.Resolve(director) as CinemachineVirtualCamera;
                CinemachineComposer composer = camera != null
                    ? camera.GetCinemachineComponent<CinemachineComposer>() : null;
                if (camera == null || composer == null)
                {
                    throw new InvalidOperationException($"[BossIntroTimeline] {name}의 {clip.displayName}에 카메라와 Composer가 필요합니다.");
                }

                _cameraTargets.Add((camera, camera.LookAt, composer, composer.m_TrackedObjectOffset));
            }

            Vector3 center = Vector3.zero;
            if (!aimFromBossRoot)
            {
                BoxCollider body = boss.GetComponent<BoxCollider>();
                center = body != null ? body.center : Vector3.up;
            }
            foreach (var target in _cameraTargets)
            {
                target.Composer.m_TrackedObjectOffset = center + target.Offset;
                target.Camera.LookAt = boss.transform;
                target.Camera.PreviousStateIsValid = false;
            }
        }

        /// <summary>재생 종료·취소 때 보스 참조와 임시 조준 설정을 원래대로 돌립니다.</summary>
        private void RestoreCameraTargets()
        {
            foreach (var target in _cameraTargets)
            {
                if (target.Camera != null)
                {
                    target.Camera.LookAt = target.LookAt;
                }
                if (target.Composer != null)
                {
                    target.Composer.m_TrackedObjectOffset = target.Offset;
                }
            }
            _cameraTargets.Clear();
        }

        private FieldUnitView FindBoss()
        {
            var scene = gameObject.scene;
            foreach (FieldUnitView unit in FindObjectsByType<FieldUnitView>(FindObjectsSortMode.None))
            {
                if (unit.isActiveAndEnabled && unit.gameObject.scene == scene && unit.EntityKey == bossKey)
                {
                    return unit;
                }
            }

            return null;
        }

        private void Finish(PlayableDirector director)
        {
            RestoreCameraTargets();
            CancelEntrance();
            if (cartoonRoar != null)
                cartoonRoar.Hide();
            if (cinematicCanvas != null)
            {
                cinematicCanvas.enabled = false;
            }
            UnitClipChannel channel = _bossChannel;
            _bossChannel = null;
            channel?.RestoreAfterTimeline();
        }
    }
}
