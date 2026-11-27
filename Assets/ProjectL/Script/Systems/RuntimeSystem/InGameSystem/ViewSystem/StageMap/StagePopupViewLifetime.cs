using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageSelectionInput;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap
{
    /// <summary>
    /// 스테이지 맵 팝업(상점·회복·덱 편집) 컨트롤러가 함께 갖는 수명 부품입니다. 열기·닫기 공통 Scope, 연결 확인,
    /// 시작 실패 정리, 닫고 선택 화면으로 돌아가기, 오류 보고를 한 곳에 둡니다. 컨트롤러는 자기 내용만 다룹니다
    /// (상속 대신 조합, 검사 후속 정리 설계 §12.2 B5).
    /// 접기 위젯이 있는 화면은 종이를 접어 두고 맵을 둘러본 뒤 다시 펴는 접힘 상태도 여기서 맡습니다(비전투 팝업 접기 설계 MN1).
    /// </summary>
    internal sealed class StagePopupViewLifetime : IScrollPopupMinimizeReceiver
    {
        private readonly string _name;
        private readonly PopupViewScope _scope;
        private readonly IPopupViewHost _host;
        private readonly RuntimeFaultBoundary _faults;
        private readonly StageMapScreenPresentation _presentation;
        private readonly ScrollPanelPresentation _scroll;
        private readonly IUISystemService _ui;
        private readonly UIId _screenId;
        // 접기 위젯이 있는 화면(이벤트·아이템 상점·용병 고용·훈련)만 접습니다. 없으면 접힘 상태에 들어가지 않습니다.
        private readonly ScrollPopupMinimizeControl _minimize;
        private CloseRequest _pendingClose;
        // 접힘 상태의 원본입니다. 접어도 팝업은 논리적으로 열린 채(화면·입력 세션·컨트롤러 그대로)입니다(접기 설계 MN1).
        private bool _minimized;
        private bool _restoreShown;

        private sealed class CloseRequest
        {
            private readonly StagePopupViewLifetime _owner;
            internal readonly bool ReturnToSelection;
            internal readonly Action AfterClose;

            internal CloseRequest(StagePopupViewLifetime owner, bool returnToSelection, Action afterClose)
            {
                _owner = owner;
                ReturnToSelection = returnToSelection;
                AfterClose = afterClose;
            }

            internal void Complete() => _owner.FinishClose(this);
        }

        /// <param name="name">예외 문구 머리 이름(예: "ShopPopup")입니다.</param>
        /// <param name="presentation">선택 화면 복귀를 맡는 표시 관찰자입니다. 없으면 닫을 때 복귀하지 않습니다.</param>
        internal StagePopupViewLifetime(string name, IUISystemService ui, IPopupViewScreen screen, PopupInputSession input,
            IPopupViewController controller, IPopupViewHost host, RuntimeFaultBoundary faults,
            StageMapScreenPresentation presentation = null)
        {
            _name = string.IsNullOrEmpty(name) ? throw new ArgumentException("이름이 필요합니다.", nameof(name)) : name;
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _faults = faults ?? throw new ArgumentNullException(nameof(faults));
            _presentation = presentation;
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _screenId = (screen ?? throw new ArgumentNullException(nameof(screen))).Id;
            _scroll = (screen as IScrollPopupDisplay)?.ScrollPresentation;
            _minimize = (screen as IMinimizableScrollPopup)?.MinimizeControl;
            if (_minimize != null && _scroll == null)
                throw new InvalidOperationException($"[{_name}] 접기 위젯은 두루마리(ScrollPanelPresentation)가 있는 화면에서만 씁니다.");
            _scope = new PopupViewScope(ui, screen, input, StageSelectionInputLayers.Popup, controller, host, faults);
        }

        internal bool IsStarted { get; private set; }
        internal bool IsDisposed { get; private set; }
        /// <summary>부모 연결이 현재입니다. 폐기 뒤에도 공유 화면을 건드려도 되는지 볼 때 씁니다.</summary>
        internal bool IsCurrent => _host.IsCurrent;
        /// <summary>폐기 전이고 부모 연결이 현재입니다. 오류 정지 여부는 보지 않습니다.</summary>
        internal bool IsActive => !IsDisposed && _host.IsCurrent;
        internal bool CanWork => IsActive && !_faults.IsFaulted && _pendingClose == null;
        internal bool IsOpen => !IsDisposed && _scope.IsOpen;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool IsContentReady => _scroll == null || _scroll.IsFullyOpen;
#endif
        internal bool CanOpen => CanWork && (_presentation == null || _presentation.CanOpen) && _scope.CanOpen;
        /// <summary>열린 팝업을 접어 두었습니다. 맵 둘러보기 판정이 읽습니다. 노드 진입은 열린 팝업으로 계속 막힙니다.</summary>
        internal bool IsMinimized => _minimized && IsOpen;

        /// <summary>
        /// 화면을 연결(<paramref name="connectScreen"/>)한 뒤 표시 관찰과 공통 Scope를 시작합니다. 이미 열린 UI는 Scope가 즉시 인수합니다.
        /// 실패하면 컨트롤러 폐기(<paramref name="disposeOwner"/>)까지 시도하고 모아서 던집니다.
        /// </summary>
        internal void Start(Action connectScreen, Action disposeOwner)
        {
            if (connectScreen == null) throw new ArgumentNullException(nameof(connectScreen));
            if (disposeOwner == null) throw new ArgumentNullException(nameof(disposeOwner));
            if (IsStarted || !CanWork) return;
            IsStarted = true;
            try
            {
                connectScreen();
                if (!CanWork) return;
                // 공유 화면의 위젯에는 연결마다 이번 수명을 겁니다. 끊기는 폐기 때 현재 연결일 때만 합니다.
                if (_minimize != null) _minimize.Bind(this);
                _presentation?.Start();
                if (CanWork) _scope.Start();
            }
            catch (Exception error)
            {
                var failures = new List<Exception> { error };
                CleanupErrors.Try(disposeOwner, ref failures);
                throw new AggregateException($"[{_name}] 화면 연결 중 실패했습니다.", failures);
            }
        }

        internal void Open()
        {
            if (CanWork) _scope.Open();
        }

        internal void Tick()
        {
            _scope.Tick();
            // 외부 동기 Hide는 정상 완료 후속을 실행하지 않습니다.
            if (_pendingClose != null && (!_scope.IsOpen || !IsActive || _faults.IsFaulted))
            {
                CancelPendingClose();
            }
            else if (_pendingClose != null && (_scroll == null || !_scroll.isActiveAndEnabled ||
                (!_scroll.IsVisible && !_scroll.IsAnimating)))
            {
                // 부모 비활성화로 완료 알림이 취소돼도 논리 화면·입력 세션을 남기지 않습니다.
                CancelPendingClose();
                CloseImmediately(false, null);
            }
            if (_minimized) TickMinimized();
        }

        /// <summary>
        /// 접힌 동안의 표시를 원본(팝업 열림·두루마리 진행)에 맞춥니다. 펴기 버튼은 말림이 끝나 두루마리가 다 숨은 뒤 보입니다.
        /// 완료 알림을 구독하지 않고 Tick에서 상태만 봐서, 부모 비활성화 등으로 알림이 빠져도 어긋나지 않습니다(접기 계획 TP-6).
        /// </summary>
        private void TickMinimized()
        {
            if (!IsActive || _faults.IsFaulted || !_scope.IsOpen || !_scroll.isActiveAndEnabled)
            {
                // 접힌 채 닫혔습니다(외부 Hide·씬 이탈·오류). 입력 Layer는 입력 세션이 닫힐 때 맵 선택으로 돌립니다.
                ClearMinimized();
                return;
            }
            if (_scroll.IsFullyOpen || (_restoreShown && _scroll.IsVisible))
            {
                // 펴기 버튼이 아닌 다른 길로 두루마리가 다시 열렸습니다. 입력 Layer·버튼을 펴진 상태로 맞춥니다.
                if (_restoreShown)
                {
                    _restoreShown = false;
                    _minimize.SetMinimized(true);
                }
                // 되돌리지 못하면(설정 창 덮어쓰기 등) 다음 Tick에 다시 시도합니다.
                if (_scope.ChangeInputLayer(StageSelectionInputLayers.Popup)) LeaveMinimized();
                return;
            }
            if (!_restoreShown && !_scroll.IsVisible && !_scroll.IsAnimating)
            {
                _restoreShown = true;
                _minimize.ShowRestore();
            }
        }

        void IScrollPopupMinimizeReceiver.MinimizeRequested()
        {
            // EventSystem 콜백(Tick 밖)이라 예외를 오류 경계로 보냅니다(EventSystem은 수신부 예외를 기록만 합니다).
            try
            {
                Minimize();
            }
            catch (Exception error)
            {
                _faults.Report(error);
            }
        }

        void IScrollPopupMinimizeReceiver.RestoreRequested()
        {
            try
            {
                Restore();
            }
            catch (Exception error)
            {
                _faults.Report(error);
            }
        }

        /// <summary>
        /// 종이를 말아 접습니다. 열려 있고 닫는 중이 아니고 두루마리가 다 펴졌을 때만입니다. 팝업 안에서 연 하위 UI는 닫고(접기 설계 Q-MN1 A),
        /// 입력 Layer를 접힘 Layer로 바꾼 뒤 말림을 시작합니다. Layer를 바꾸지 못하면(설정 창 덮어쓰기 등) 접지 않습니다.
        /// </summary>
        private void Minimize()
        {
            if (_minimized || _minimize == null || !CanWork || !_scope.IsOpen || !_scroll.isActiveAndEnabled ||
                !_scroll.IsFullyOpen) return;
            _ui.CloseChildUI(_screenId);
            if (!CanWork || !_scope.IsOpen || !_scroll.IsFullyOpen) return;
            if (!_scope.ChangeInputLayer(StageSelectionInputLayers.PopupMinimized)) return;
            _minimized = true;
            _restoreShown = false;
            _minimize.SetMinimized(true);
            // 이미 숨어 있으면 말림 없이 다음 Tick이 펴기 버튼을 보입니다.
            _scroll.PlayClose();
        }

        /// <summary>
        /// 종이를 다시 펼칩니다. 접힌 뒤 두루마리가 다 숨었을 때(펴기 버튼이 보일 때)만입니다. 입력 Layer를 팝업 Layer로 먼저 되돌리고,
        /// 되돌리지 못하면 펴지 않습니다(버튼은 그대로 남음).
        /// </summary>
        private void Restore()
        {
            if (!_minimized || !_restoreShown || !CanWork || !_scope.IsOpen || !_scroll.isActiveAndEnabled ||
                _scroll.IsVisible || _scroll.IsAnimating) return;
            if (!_scope.ChangeInputLayer(StageSelectionInputLayers.Popup)) return;
            LeaveMinimized();
            _scroll.PlayOpen();
        }

        /// <summary>입력 Layer를 팝업 Layer로 되돌린 뒤 접힘 상태와 위젯 표시를 지웁니다.</summary>
        private void LeaveMinimized()
        {
            _minimized = false;
            _restoreShown = false;
            _minimize.SetMinimized(false);
        }

        /// <summary>팝업이 접힌 채 닫힐 때 접힘 상태를 지웁니다. 공유 화면 위젯은 현재 연결일 때만 되돌립니다.</summary>
        private void ClearMinimized()
        {
            if (!_minimized) return;
            _minimized = false;
            _restoreShown = false;
            if (_host.IsCurrent && _minimize != null) _minimize.ResetState();
        }

        /// <summary>팝업을 닫습니다. 표시 관찰자가 있으면 <paramref name="returnToSelection"/>일 때 선택 화면 복귀를 요청합니다.</summary>
        internal void Close(bool returnToSelection) => CloseThen(returnToSelection, null);

        /// <summary>정상 닫기가 끝난 뒤 현재 연결에서 후속 동작을 한 번 실행합니다.</summary>
        internal void CloseThen(bool returnToSelection, Action afterClose)
        {
            if (!CanWork) return;
            // 접힌 채 닫히면(결과로 닫힘 등) 펴지 않습니다. 이미 숨은 두루마리는 아래 PlayClose가 false라 바로 닫힙니다.
            if (_minimized) ClearMinimized();
            // 두루마리 계약이 없는 기존 화면은 원래 동기 닫기를 유지합니다.
            if (_scroll == null || !_scope.IsOpen)
            {
                CloseImmediately(returnToSelection, afterClose);
                return;
            }
            var request = new CloseRequest(this, returnToSelection, afterClose);
            _pendingClose = request;
            _scroll.Closed += request.Complete;
            try
            {
                if (!_scroll.PlayClose()) FinishClose(request);
            }
            catch
            {
                CancelPendingClose();
                throw;
            }
        }

        private void CloseImmediately(bool returnToSelection, Action afterClose)
        {
            if (_presentation == null) _scope.Close();
            else _presentation.Close(_scope.Close, returnToSelection);
            if (CanWork && !_scope.IsOpen) afterClose?.Invoke();
        }

        private void FinishClose(CloseRequest request)
        {
            if (!ReferenceEquals(_pendingClose, request)) return;
            CancelPendingClose();
            try
            {
                if (CanWork) CloseImmediately(request.ReturnToSelection, request.AfterClose);
            }
            catch (Exception error)
            {
                _faults.Report(error);
            }
        }

        private void CancelPendingClose()
        {
            CloseRequest pending = _pendingClose;
            _pendingClose = null;
            if (pending != null && _scroll != null) _scroll.Closed -= pending.Complete;
        }

        internal void Report(Exception error) => _faults.Report(error);

        /// <summary>
        /// 표시 관찰 → 컨트롤러 정리(<paramref name="ownerCleanup"/>) → 화면 연결 끊기(<paramref name="unbindScreen"/>) → 공통 Scope 순으로 정리합니다.
        /// 공유 화면은 다음 연결이 이미 걸었을 수 있으므로 끊기는 시작한 현재 연결일 때만 합니다.
        /// </summary>
        internal void Dispose(Action ownerCleanup, Action unbindScreen)
        {
            if (IsDisposed) return;
            IsDisposed = true;
            CancelPendingClose();
            List<Exception> errors = null;
            if (_presentation != null) CleanupErrors.Try(_presentation.Dispose, ref errors);
            if (ownerCleanup != null) CleanupErrors.Try(ownerCleanup, ref errors);
            if (IsStarted && unbindScreen != null)
                CleanupErrors.Try(() => { if (_host.IsCurrent) unbindScreen(); }, ref errors);
            // 접기 위젯도 공유 화면이라 현재 연결일 때만 끊고 되돌립니다. 입력 Layer는 아래 Scope 정리가 반환합니다.
            if (IsStarted && _minimize != null)
                CleanupErrors.Try(() =>
                {
                    _minimized = false;
                    _restoreShown = false;
                    if (!_host.IsCurrent || _minimize == null) return;
                    _minimize.Unbind(this);
                    _minimize.ResetState();
                }, ref errors);
            CleanupErrors.Try(_scope.Dispose, ref errors);
            CleanupErrors.ThrowIfAny(errors, $"[{_name}] 화면 정리 중 실패했습니다.");
        }
    }
}
