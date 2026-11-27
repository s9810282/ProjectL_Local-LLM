#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.BufferSystems.StageView;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Development;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.Development;
using ProjectL.Systems.ServiceKeys.Runtime;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>
    /// 화면 수명과 표시 상태를 확인한 뒤 Core에 개발 명령을 위임한다.
    /// 여러 프레임에 걸친 보스 바로 진입 요청 하나(<see cref="DevBossEntry"/>)도 Tick으로 진행한다(그 요청이 StageView 입력에 노드 진입을 쓴다, 개발 보스 진입 설계 DB4).
    /// </summary>
    internal sealed class DevelopmentTools :
        IDevelopmentTools,
        ISystemPostBindService,
        ISystemTick,
        ISystemShutdown,
        IExportSystemServices
    {
        private Func<bool> _canUse;
        private Func<bool> _canGrantCurrentGold;
        private Action _requestMapRedraw;
        private readonly RuntimeFaultBoundary _faults;
        private IDevelopmentStateCommands _commands;
        private bool _stopped;
        // 보스 바로 진입 요청(F8·F9 기본)이 읽고 쓰는 Buffer 셋과 진행 중인 요청 하나입니다(개발 보스 진입 설계 DB3·DB4).
        // 챕터 이동으로 씬을 다시 들어가도 이어 가야 해서 씬보다 오래 사는 이 도구가 갖습니다.
        private IStageProgressBufferReadSink _stageProgress;
        private IStageViewBufferWriteSink _stageWriter;
        private IStageCommandResultReadSink _stageResults;
        private DevBossEntry _bossEntry;

        internal DevelopmentTools(Func<bool> canUse, Func<bool> canGrantCurrentGold, Action requestMapRedraw,
            RuntimeFaultBoundary faults)
        {
            _canUse = canUse ?? throw new ArgumentNullException(nameof(canUse));
            _canGrantCurrentGold = canGrantCurrentGold ?? throw new ArgumentNullException(nameof(canGrantCurrentGold));
            _requestMapRedraw = requestMapRedraw ?? throw new ArgumentNullException(nameof(requestMapRedraw));
            _faults = faults ?? throw new ArgumentNullException(nameof(faults));
        }

        public void PostBindService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            if (_stopped || _commands != null)
                throw new InvalidOperationException("개발 도구는 실행 수명에 한 번만 연결할 수 있습니다.");
            var inGame = resolver.GetService(SystemGroupsService.InGame);
            if (!(inGame.CoreGroup is IDevelopmentStateProvider provider) || provider.DevelopmentState == null)
                throw new InvalidOperationException("개발 도구에는 같은 인게임 그룹의 Core 개발 명령이 필요합니다.");
            var buffers = resolver.GetService(BufferSystemKey.Buffer);
            _stageProgress = buffers.StageProgressReadSink
                ?? throw new InvalidOperationException("개발 도구에는 Stage 진행 Buffer가 필요합니다.");
            _stageWriter = buffers.StageViewWriteSink
                ?? throw new InvalidOperationException("개발 도구에는 StageView 입력 Buffer 쓰기가 필요합니다.");
            _stageResults = buffers.StageCommandResults
                ?? throw new InvalidOperationException("개발 도구에는 Stage 명령 결과 Buffer가 필요합니다.");
            _commands = provider.DevelopmentState;
        }

        public DevelopmentContext ReadContext() =>
            Invoke(() => _commands.ReadContext(), UnavailableContext);

        public DevelopmentGoldResult GrantGold(DevelopmentContext expected, int amount) =>
            Invoke(() => _commands.GrantGold(expected, amount),
                () => DevelopmentGoldResult.Refused(DevelopmentFailureReason.Unavailable));

        public DevelopmentGoldResult GrantCurrentGold(int amount) =>
            Invoke(() => _commands.GrantCurrentGold(amount),
                () => DevelopmentGoldResult.Refused(DevelopmentFailureReason.Unavailable), _canGrantCurrentGold);

        public DevelopmentUnitResult GrantUnit(DevelopmentContext expected, EntityKey key) =>
            Invoke(() => _commands.GrantUnit(expected, key),
                () => DevelopmentUnitResult.Refused(DevelopmentFailureReason.Unavailable));

        public DevelopmentNavigationResult SkipNextNode(DevelopmentContext expected, StageNodeId nodeId) =>
            Invoke(() => RedrawChanged(_commands.SkipNextNode(expected, nodeId)),
                () => UnavailableNavigation(nodeId));

        public DevelopmentNavigationResult PrepareJumpToNode(DevelopmentContext expected, StageNodeId targetNodeId) =>
            Invoke(() => RedrawChanged(_commands.PrepareJumpToNode(expected, targetNodeId)),
                () => UnavailableNavigation(targetNodeId));

        public DevelopmentNavigationResult PrepareBossJump(DevelopmentContext expected, StageNodeId bossNodeId) =>
            Invoke(() => RedrawChanged(_commands.PrepareBossJump(expected, bossNodeId)),
                () => UnavailableNavigation(bossNodeId));

        public DevelopmentChapterResult GoToNextChapter(DevelopmentContext expected) =>
            Invoke(() =>
            {
                var result = _commands.GoToNextChapter(expected)
                    ?? throw new InvalidOperationException("개발 챕터 이동 결과가 없습니다.");
                // 진행을 한 번 게시한 뒤에만 표시를 갱신한다. 표시 실패는 진행을 되돌리지 않는다.
                if (result.Applied) _requestMapRedraw();
                return result;
            }, () => DevelopmentChapterResult.Refused(DevelopmentFailureReason.Unavailable));

        public bool RequestBossEntry(int chapterKey, out string refusal)
        {
            if (_bossEntry != null)
            {
                refusal = "이미 진행 중인 보스 진입 요청이 있습니다.";
                return false;
            }
            if (_stopped || _commands == null || _faults.IsFaulted)
            {
                refusal = "개발 도구를 쓸 수 없습니다.";
                return false;
            }
            // 갈래 판단(같은 챕터·다음 챕터 이동·거절)은 맵이 준비된 뒤 요청의 첫 Tick이 합니다. 배치 연출 중에 눌러도 끝난 뒤 이어 갑니다.
            // 문맥 읽기·챕터 이동·건너뛰기는 이 도구의 입구(가용성 확인·오류 보고 포함)를 지납니다.
            _bossEntry = new DevBossEntry(this, _stageProgress, _stageWriter, _stageResults, chapterKey);
            refusal = null;
            return true;
        }

        public void Tick(float deltatime)
        {
            if (_bossEntry == null) return;
            if (_stopped || _faults.IsFaulted)
            {
                _bossEntry = null;
                return;
            }
            try
            {
                if (_bossEntry.Tick(deltatime)) _bossEntry = null;
            }
            catch (Exception error)
            {
                _bossEntry = null;
                // 도구 입구가 이미 보고한 예외는 다시 보고하지 않습니다. Framework Tick으로는 던지지 않습니다.
                if (!_faults.IsFaulted) _faults.Report(error);
            }
        }

        private T Invoke<T>(Func<T> command, Func<T> unavailable, Func<bool> canUse = null) where T : class
        {
            try
            {
                if (_stopped || _commands == null || _faults.IsFaulted || !(canUse ?? _canUse)())
                    return unavailable();
                // 준비 확인 도중 종료나 오류가 발생했다면 보관한 호출자도 더 진행하지 않는다.
                if (_stopped || _commands == null || _faults.IsFaulted)
                    return unavailable();
                return command() ?? throw new InvalidOperationException("개발 명령 결과가 없습니다.");
            }
            catch (Exception error)
            {
                _faults.Report(error);
                throw;
            }
        }

        private DevelopmentNavigationResult RedrawChanged(DevelopmentNavigationResult result)
        {
            if (result == null) throw new InvalidOperationException("개발 이동 결과가 없습니다.");
            // 게시가 끝난 뒤 표시를 갱신한다. 표시 실패는 이미 게시한 진행을 되돌리지 않는다.
            if (result.Changed) _requestMapRedraw();
            return result;
        }

        private static DevelopmentContext UnavailableContext() =>
            new DevelopmentContext(default, 0, false, default, default, DevelopmentFailureReason.Unavailable);

        private static DevelopmentNavigationResult UnavailableNavigation(StageNodeId nodeId) =>
            new DevelopmentNavigationResult(DevelopmentFailureReason.Unavailable, nodeId, default,
                Array.Empty<StageNodeId>(), UnavailableContext());

        public void Shutdown()
        {
            _stopped = true;
            _bossEntry = null;
            _stageProgress = null;
            _stageWriter = null;
            _stageResults = null;
            _commands = null;
            _canUse = null;
            _canGrantCurrentGold = null;
            _requestMapRedraw = null;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            sink.AddService<IDevelopmentTools>(this);
            sink.AddModule<ISystemModule>(this);
        }
    }
}
#endif
