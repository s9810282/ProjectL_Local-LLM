using ProjectL.Systems.ServiceKeys.Runtime;
using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.LoadingSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby.Deck;
using ProjectL.Systems.RuntimeSystem.LifeCycleSystem.Base;
using ProjectL.Systems.RuntimeSystem.LifeCycleSystem.LifeCycles.Lobby;
using ProjectL.Systems.RuntimeSystem.LifeCycleSystem.LifeCycles.RunStart;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// 로비의 Framework 연결입니다. 서비스를 받아 묶음 하나로 모으고, 씬 노드를 등록하고, 씬 연결 Scope의 게시·Tick·폐기와
    /// 씬 배경음을 맡습니다. Scope 조립은 생성 계약(<see cref="ILobbySceneFactory"/>)이 합니다.
    /// </summary>
    internal sealed class LobbyViewSystem : ISystemInitData<IHasViewQuery>, ISystemPostBindService, ISystemInitialize,
        ISystemTick, ISystemShutdown, IExportSystemServices
    {
        internal const int AttachPriority = 100;
        /// <summary>
        /// 로비 씬 이탈 때 View 연결을 떼는 순서입니다. LifeCycle의 이탈 검사(<see cref="LobbyLifeCycle.ExitPreparationPriority"/>)가
        /// 먼저 돌아야 하므로 그 값에서 구합니다(로비 리팩토링 2차 설계 M-08). 값은 -100 그대로입니다.
        /// </summary>
        internal const int DetachPriority = LobbyLifeCycle.ExitPreparationPriority + 100;

        private readonly RuntimeFaultBoundary _faults;
        private readonly ILobbySceneFactory _sceneFactory;
        // InitData·PostBindService가 넘긴 재료입니다. 두 단계의 순서는 Framework가 고정하지 않으므로(가이드 §3)
        // 둘 다 받은 뒤 Initialize에서 묶음을 만들고 비웁니다(로비 리팩토링 3차 설계 LR3-1).
        private IViewQuery _view;
        private ISystemServiceStoreReader _resolver;
        private LobbyViewServices _services;
        private LobbyReturnMain _returnMain;
        // 씬 노드 등록은 System만 쓰므로 묶음에 넣지 않고 직접 갖습니다. 배경음 서비스는 묶음(Audio)이 원본이라 따로 들지 않습니다(N-78).
        private ILodingRegisterService _loading;
        private (LobbySceneRoot Root, Camera Output, LobbyVisualSet Visuals, ArtifactSceneRoot Artifact) _boundScene;
        private LobbyViewScope _scope;
        // 마지막으로 게시한 연결입니다. 뗀 연결도 다음 연결이 게시될 때까지 "현재"로 남깁니다. 팝업 UI 호출 중에 떼어
        // 미뤄 둔 입력 Layer 반환은 그 연결이 현재여야 돌기 때문입니다(로비 리팩토링 2차 R2-c Codex 검수, N-14는 그대로 둠).
        private LobbyViewScope _lastPublishedScope;
        private bool _stopped;

        internal LobbyViewSystem(RuntimeFaultBoundary faults, ILobbySceneFactory sceneFactory)
        {
            _faults = faults ?? throw new ArgumentNullException(nameof(faults));
            _sceneFactory = sceneFactory ?? throw new ArgumentNullException(nameof(sceneFactory));
        }

        private LobbyViewServices Services => _services
            ?? throw new InvalidOperationException("[Lobby] 초기화 뒤에 써야 합니다.");

        public void InitData(IHasViewQuery data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            _view = data.ViewQuery ?? throw new InvalidOperationException("[Lobby] View DB 조회가 필요합니다.");
        }

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        }

        public void Initialize()
        {
            IViewQuery view = _view;
            ISystemServiceStoreReader resolver = _resolver;
            if (view == null || resolver == null)
                throw new InvalidOperationException("[Lobby] InitData와 PostBindService가 모두 끝나야 초기화할 수 있습니다.");
            Compose(view, resolver);
            _view = null;
            _resolver = null;
            _loading.RegisterSceneEnterLoaded(SceneIndices.Lobby, new LodingNode(SceneNodeOrder.BindViewScene, BindScene));
            _loading.RegisterSceneEnterLoaded(SceneIndices.Lobby, new LodingNode(AttachPriority, AttachFromScene));
            _loading.RegisterSceneExitLoaded(SceneIndices.Lobby, new LodingNode(DetachPriority, Detach));
            _loading.RegisterAfterLoad(new LodingNode(AttachPriority, PrepareCameraBeforeReveal));
        }

        /// <summary>카메라 재수집까지 끝난 뒤, 로딩 가림을 풀기 전에 로비 구도를 확정합니다.</summary>
        private void PrepareCameraBeforeReveal()
        {
            if (_stopped || _faults.IsFaulted) return;
            _scope?.PrepareCameraBeforeReveal();
        }

        /// <summary>
        /// 받은 서비스로 하위 묶음 넷(씬 표시·로비 입력·덱 팝업·아티팩트 팝업)을 직접 만들고, 루트 묶음에는 그 넷과 공용 값만 넘깁니다.
        /// 팝업 하나를 더하거나 그 서비스를 바꿀 때 고칠 곳이 그 묶음 한 줄이 되게 합니다(로비 리팩토링 3차 설계 LR3-1).
        /// </summary>
        private void Compose(IViewQuery view, ISystemServiceStoreReader resolver)
        {
            var global = resolver.GetService(SystemGroupsService.Global);
            var inGame = resolver.GetService(SystemGroupsService.InGame);
            var input = inGame.ViewGroup.Input;
            // 메인 후보 조회만 대리자로 넘기고 시작 명령(IRunStartService 전체)은 넘기지 않습니다. 부르는 시점은 씬 연결이라
            // 다른 시스템의 바인딩 순서에 기대지 않습니다. 로드아웃 키는 새 Run Job과 같은 상수 하나입니다(로비 메인 선택 설계 LM2).
            var runStart = inGame.CoreGroup.RunStart;
            var cameraGroup = global.RenderServiceCommand.CoreGroup.CameraGroup;
            IBufferQuery buffers = resolver.GetService(BufferSystemKey.Buffer);
            _returnMain = new LobbyReturnMain(buffers.RunProgressReadSink, buffers.RunDeckReadSink, buffers.CharacterReadSink);
            // View 묶음에는 진행 Reader 전체가 아니라 아티팩트 정지 여부만 넘깁니다(로비 리팩토링 3차 설계 LR3-1, 평가 S5).
            ILobbyProgressReader progress = resolver.GetService(SystemGroupsService.LifeCycle).LobbyProgress;
            // Group Context의 속성은 만들 때 서비스 조회(없으면 예외)로 채워져 다시 검사하지 않습니다(N-23).
            var lobbyVisual = view.LobbyVisualTableQuery;
            var ui = global.UIServiceCommand;
            var layers = global.InputServiceCommand.InputLayerServices;
            var delay = global.UtilityServiceCommand.delayService;
            var audio = global.AudioServiceCommand;
            Func<EntityKey, UnitVisualData> unitVisuals = view.UnitVisualTableQuery.GetUnitVisual;
            var scene = new LobbySceneServices(
                board: lobbyVisual.Board,
                characterPresentation: lobbyVisual.CharacterPresentation,
                unitVisuals: unitVisuals);
            var lobbyInput = new LobbyInputServices(
                layers: layers,
                delay: delay,
                motion: lobbyVisual.Motion,
                facilityHover: lobbyVisual.FacilityHover,
                audio: audio,
                slot: input.Lobby);
            var deck = new LobbyDeckServices(ui, unitVisuals, view.CategoryVisualTableQuery, view.TraitVisualTableQuery,
                view.PlayerSkillVisualTableQuery, buffers.LobbyMainStatsReadSink);
            // 표에 없는 아티팩트 ID는 원인 ID를 담은 예외(KeyNotFoundException)로 멈춥니다(로비 리팩토링 2차 설계 M-03).
            // 아티팩트 도메인 정지(처리 기록 누락)는 LifeCycle 사실이 원본입니다. View는 읽기만 합니다(M-06).
            var artifact = new ArtifactPopupServices(
                ui: ui,
                audio: audio,
                layers: layers,
                board: buffers.ArtifactReadSink,
                input: buffers.ArtifactViewReadSink,
                writer: buffers.ArtifactViewWriteSink,
                results: buffers.ArtifactCommandResults,
                text: global.UITextPresentation,
                slot: input.Artifact,
                findVisual: view.ArtifactViewTableQuery.GetArtifactView,
                config: view.ArtifactPopupConfigTableQuery.Config,
                outputs: cameraGroup.UnityCameraCatalogSystem,
                isStopped: () => progress.Read().IsArtifactStopped,
                // 드롭 이펙트는 Global Context의 Render Core에서 Effect 서비스를 받아 이 시스템 수명으로 한 번 만듭니다(아티팩트 Drop·Idle 설계 §7.1).
                dropEffects: new ArtifactDropEffects(global.RenderServiceCommand.CoreGroup.EffectSystemServices));
            _services = new LobbyViewServices(
                scene: scene,
                input: lobbyInput,
                deck: deck,
                artifact: artifact,
                departure: buffers.LobbyViewWriteSink,
                text: global.UITextPresentation,
                layers: layers,
                audio: audio,
                readMainOptions: () => runStart.ReadMainOptions(RunStartJob.DefaultLoadoutKey),
                bindMainPortrait: global.GlobalUIPresentation.BindLobbyMainPortrait);
            _loading = global.LodingServiceCommand.LodingRegisterService;
        }

        public void Tick(float deltaTime)
        {
            if (_stopped || _faults.IsFaulted) return;
            // 로비 밖에서도 실제 Run 메인을 기억합니다. 포기가 Buffer를 비운 뒤에는 다시 읽을 수 없습니다.
            _returnMain.Observe();
            _scope?.Tick();
        }

        public void Shutdown()
        {
            StopInput();
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            sink.AddModule<ISystemModule>(this);
        }

        internal void Detach()
        {
            _boundScene = default;
            LobbyViewScope scope = _scope;
            try
            {
                scope?.Dispose();
            }
            finally
            {
                // 정리 콜백이 게시한 새 연결은 이전 Detach가 지우지 않습니다.
                if (scope != null && ReferenceEquals(_scope, scope))
                {
                    _scope = null;
                    IAudioSystemService audio = Services.Audio;
                    if (audio.IsPlaying(AmbgmEvent.Lobby)) audio.Stop(AmbgmEvent.Lobby);
                }
            }
        }

        internal void StopInput()
        {
            _stopped = true;
            try { Detach(); }
            finally { _services?.Artifact.Writer.Clear(); }
        }

        private void BindScene()
        {
            if (_stopped || _faults.IsFaulted) return;
            _boundScene = default;
            Scene scene = SceneManager.GetActiveScene();
            LobbySceneRoot root = ViewSceneReferences.RequireSingle<LobbySceneRoot>(scene, FindObjectsInactive.Include);
            root.Validate();
            _boundScene = (root, ReadOutputCamera(), LobbyVisualSet.Bind(root.StartPoint, root.FacilitiesRoot, Services.Input.FacilityHover),
                ArtifactPopupViewFactory.FindSceneRoot(scene));
        }

        private void AttachFromScene()
        {
            if (_stopped || _faults.IsFaulted) return;
            var scene = _boundScene;
            if (scene.Root == null)
                throw new InvalidOperationException("[Lobby] BindScene에서 씬 참조를 먼저 연결해야 합니다.");
            // 새 선택은 실제 Run의 복귀 메인으로 시작하고, 최초 진입만 Core 기본값을 씁니다. 후보 검증은 이전 연결을 떼기 전입니다.
            var selection = new LobbyMainSelection(Services.ReadMainOptions(), RunStartJob.DefaultLoadoutKey, _returnMain.Read());
            LobbyViewPopups popups = _sceneFactory.CreatePopups(scene.Root, scene.Artifact, Services, selection, _faults);
            Attach(scene.Root, popups, selection, scene.Output, scene.Visuals);
        }

        private void Attach(LobbySceneRoot root, LobbyViewPopups popups, LobbyMainSelection selection, Camera output,
            LobbyVisualSet visuals)
        {
            LobbyViewScope previous = _lastPublishedScope;
            Detach();
            RequireRunning();
            // 이전 폐기 중 게시됐다가 다시 해제된 새 연결도 외곽 Attach보다 우선합니다.
            if (!ReferenceEquals(_lastPublishedScope, previous)) return;
            LobbyViewScope scope = _sceneFactory.Create(root, output, visuals, Services, popups, selection, _faults);
            previous?.Supersede();
            _scope = scope;
            _lastPublishedScope = scope;
            try
            {
                // 시작이 끝까지 가지 못한 연결(도중 폐기·교체·오류)에서는 배경음을 바꾸지 않습니다(로비 리팩토링 2차 설계 N-12).
                if (scope.Start(RequireRunning))
                {
                    IAudioSystemService audio = Services.Audio;
                    audio.Stop(AmbgmEvent.BGM, AudioStopMode.Immediate);
                    audio.Stop(AmbgmEvent.Stage2, AudioStopMode.Immediate);
                    if (!audio.IsPlaying(AmbgmEvent.Title)) audio.Play(AmbgmEvent.Title);
                    if (!audio.IsPlaying(AmbgmEvent.Lobby)) audio.Play(AmbgmEvent.Lobby);
                }
            }
            catch
            {
                if (ReferenceEquals(_scope, scope)) Detach();
                else scope.Dispose();
                throw;
            }
        }

        /// <summary>
        /// 출력 카메라는 Boot의 Main Camera 하나입니다(카메라 이전 설계 Q1 A, 검사 후속 정리 TP-R6 뺌).
        /// 렌즈는 Brain이 가상 카메라에서 받아 쓰므로 Brain만 확인합니다.
        /// </summary>
        private static Camera ReadOutputCamera()
        {
            Camera output = Camera.main;
            if (output == null)
                throw new InvalidOperationException("[Lobby] 화면을 그릴 출력 Camera가 없습니다. Boot의 Main Camera가 켜져 있어야 합니다.");
            if (output.GetComponent<CinemachineBrain>() == null)
                throw new InvalidOperationException("[Lobby] 출력 Camera에 CinemachineBrain이 필요합니다.");
            return output;
        }

        private void RequireRunning()
        {
            if (_stopped || _faults.IsFaulted)
                throw new InvalidOperationException("[Lobby] 정지한 런타임에는 씬을 다시 연결할 수 없습니다.");
        }
    }
}
