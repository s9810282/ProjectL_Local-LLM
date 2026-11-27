using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap;
using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageOfferText.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;
using ShopFailureReason = ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results.ShopFailureReason;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>
    /// 연결 한 번의 상점 표시·제출 허용·결과와 구매 문구를 관찰합니다. 화면의 입력 의도를 받는 유일한 제출자이고,
    /// "제출 중" 사실은 영수증(<see cref="_pending"/>) 하나만 갖습니다.
    /// 구매는 방문을 끝내지 않습니다. 구매 결과마다 소비하고 같은 방문을 Buffer 값으로 다시 그려 남은 상품을 계속 고르게 하고,
    /// 방문 완료는 떠난다가 내는 완료 명령 하나뿐입니다(2026-11-27 연속 구매 인계, 구매 = 완료였던 SO7을 대신함).
    /// </summary>
    /// <remarks>
    /// 회복·증강과 달리 씬과 독립적인 요청 소유자(<c>ViewRequestExecution</c>)를 쓰지 않고 씬 수명 컨트롤러가 직접 제출합니다.
    /// 씬을 떠나면 제출 전 요청이 취소되는 것이 의도된 정책이기 때문입니다(스테이지 선택 리팩토링 설계 §2.7 Q-SR9 A).
    /// </remarks>
    internal sealed class ShopPopupController : IPopupViewController, IStageOfferInput, IStageMapViewPopup
    {
        private readonly IShopPopupModelBuilder _models;
        private readonly ICurrentProgressBufferReadSink _current;
        private readonly IStageProgressBufferReadSink _stages;
        private readonly IShopViewBufferReadSink _input;
        private readonly IShopViewBufferWriteSink _writer;
        private readonly IStageCommandResultReadSink _results;
        private readonly Action _mapChanged;
        private readonly Action<string> _report;
        private readonly IStageOfferDisplay _screen;
        private readonly bool _trainingVisit;
        private readonly IStageOfferTextTableQuery _texts;
        private readonly IAudioSystemService _audio;
        private readonly StageMapViewNotice _notice;
        private readonly StagePopupViewLifetime _lifetime;
        // 훈련소 단계가 바뀐 직후와 구매 결과로 다시 그린 직후의 입력을 버리는 시간입니다.
        // 더블클릭의 두 번째 클릭이 바뀐 화면의 같은 자리를 눌러 한 번 더 사지 않게 합니다.
        // Unity UI의 다중 클릭 기준(InputSystemUIInputModule kClickSpeed 0.3초)보다 길어야 두 번째 클릭이 다 걸러집니다.
        private const float StepInputLockSeconds = 0.35f;
        private float _stepInputOpensAt;
        private ShopViewCommand _pending;
        private CurrentShopData _displayContext;
        private int _stageKey;
        private bool _displayActive;

        internal ShopPopupController(IShopPopupModelBuilder models, ICurrentProgressBufferReadSink current,
            IStageProgressBufferReadSink stages, IShopViewBufferReadSink input, IShopViewBufferWriteSink writer,
            IStageCommandResultReadSink results, IUISystemService ui, IStageOfferDisplay screen,
            PopupInputSession popupInput, IPopupViewHost host,
            Action mapChanged, Action<string> report, RuntimeFaultBoundary faults, IStageOfferTextTableQuery texts,
            IAudioSystemService audio, StageMapViewNotice notice, StageMapScreenPresentation presentation = null,
            bool trainingVisit = false)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _results = results ?? throw new ArgumentNullException(nameof(results));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _trainingVisit = trainingVisit;
            _mapChanged = mapChanged ?? throw new ArgumentNullException(nameof(mapChanged));
            _report = report ?? throw new ArgumentNullException(nameof(report));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _notice = notice ?? throw new ArgumentNullException(nameof(notice));
            _lifetime = new StagePopupViewLifetime(trainingVisit ? "TrainingPopup" : "ShopPopup", ui, new StageOfferPopupViewScreen(screen), popupInput,
                this, host, faults, presentation);
        }

        internal bool IsOpen => _lifetime.IsOpen;
        internal bool IsWaiting => _pending.Number > 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 구매한 뒤에도 열린 방문이면 개발 골드를 받습니다(Core ReadFundableVisit도 구매 이력을 보지 않음).
        internal bool CanGrantDevelopmentGold => IsOpen && _lifetime.IsContentReady && CanSubmitNow() &&
            !IsStepInputLocked && _displayContext != null && _input.Commands.Count == 0;
#endif
        bool IStageMapViewPopup.IsOpen => IsOpen;
        bool IStageMapViewPopup.IsWaiting => IsWaiting;
        bool IStageMapViewPopup.IsMinimized => _lifetime.IsMinimized;
        void IStageMapViewPopup.Start() => Start();
        void IStageMapViewPopup.Tick() => Tick();
        internal int ChapterKey { get; private set; }
        internal StageNodeId NodeId { get; private set; }
        private bool CanWork => _lifetime.CanWork;
        private bool CanPermit() => CanWork && MatchesDisplayContext() && !_stages.IsCleared(ChapterKey, NodeId.Value);
        // 화면에 내리는 제출 허용의 한 원본입니다. 영수증이 있는 동안에는 늘 잠급니다.
        private bool CanSubmitNow() => CanWork && _displayActive && !IsWaiting && CanPermit();
        private bool IsStepInputLocked => UnityEngine.Time.unscaledTime < _stepInputOpensAt;

        /// <summary>기본 입력 연결 뒤 화면을 준비하고 이미 열린 UI는 즉시 인수합니다.</summary>
        internal void Start() => _lifetime.Start(() =>
        {
            _screen.SetCanSubmit(false);
            if (CanWork) _screen.BindInput(this);
        }, Dispose);

        public void Dispose()
        {
            if (_lifetime.IsDisposed) return;
            _pending = default;
            _displayContext = null;
            ChapterKey = 0;
            NodeId = StageNodeId.Empty;
            _stageKey = 0;
            // 공유 화면의 수신자는 수명 부품이 현재 연결일 때만 끊습니다.
            // 상점 입력 Buffer 비우기는 맵 입력 Buffer와 함께 System 한 곳이 맡습니다(평가 N-06). 여기서는 새 제출만 막습니다.
            _lifetime.Dispose(BlockSubmission, () => _screen.BindInput(null));
        }

        internal bool TryRestore(int mapKey)
        {
            // 완료한 방문은 노드가 클리어돼 문맥 잡기(TryCaptureContext)가 받지 않습니다. 따로 1회 억제 깃발을 두지 않습니다(평가 C-15·N-22).
            if (!_lifetime.CanOpen || IsWaiting || _input.Commands.Count != 0) return false;
            if (!TryCaptureContext(mapKey) || !CanWork) return false;
            try
            {
                _lifetime.Open();
                return CanWork && IsOpen;
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
                return false;
            }
        }

        void IPopupViewController.Show()
        {
            if (!CanWork || !IsOpen || _displayActive) return;
            _displayActive = true;
            if (!MatchesDisplayContext() && !IsWaiting && _input.Commands.Count == 0)
                TryCaptureContext(_current.CurrentMapKey, true);
            if (!CanWork || !_displayActive) return;
            if (!CanPermit()) { BlockSubmission(); return; }
            StageOfferPopupModel model = _models.Build();
            if (!CanWork || !_displayActive) return;
            _screen.Render(model);
            if (CanWork && _displayActive) _screen.SetCanSubmit(CanSubmitNow());
        }

        void IPopupViewController.Hide(bool explicitClose)
        {
            _displayActive = false;
            // 숨김 중 도착한 소유 요청 결과도 소비하므로 pending은 폐기 때만 지웁니다.
            BlockSubmission();
        }

        private void BlockSubmission()
        {
            if (_lifetime.IsCurrent) _screen.SetCanSubmit(false);
        }

        // 입력 의도는 EventSystem 콜백(Tick 밖)에서 옵니다. 판정·모델 단계 예외도 오류 경계로 보냅니다(평가 N-81).
        void IStageOfferInput.SelectCard(int index)
        {
            try
            {
                if (!CanSubmitNow() || IsStepInputLocked) return;
                if (_models.TrySelectCard(index)) Redraw();
                else if (_models.TryGetCommand(index, out ShopViewCommandData command)) Submit(command);
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        void IStageOfferInput.Exit()
        {
            try
            {
                if (!CanSubmitNow() || IsStepInputLocked) return;
                if (_models.TryBack())
                {
                    Redraw();
                    return;
                }
                // 구매 여부와 관계없이 떠난다만 방문을 완료합니다. 닫기는 완료가 수락된 결과에서 합니다.
                Submit(ShopViewCommandData.Complete(_models.Context));
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        // 훈련소의 단계 이동입니다. Core 요청이 없고, 예외는 오류 경계에 보고합니다(EventSystem은 수신부 예외를 기록만 합니다).
        private void Redraw()
        {
            try
            {
                _stepInputOpensAt = UnityEngine.Time.unscaledTime + StepInputLockSeconds;
                _screen.Render(_models.Build());
                if (CanWork) _screen.SetCanSubmit(CanSubmitNow());
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        /// <summary>
        /// 그린 방문의 의도만 받아 제출합니다. 제출 전에 먼저 잠가 같은 프레임의 두 번째 입력을 막고,
        /// 제출 예외는 오류 경계에 보고합니다(EventSystem은 수신부 예외를 기록만 합니다).
        /// </summary>
        private void Submit(ShopViewCommandData command)
        {
            try
            {
                if (!CanSubmitNow() || command.Context.EntryId != _displayContext.EntryId) return;
                _screen.SetCanSubmit(false);
                if (!CanWork) return;
                int number = _writer.Submit(command);
                _pending = new ShopViewCommand(number, command);
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        // 방문 종류는 Buffer가 소유합니다. 두 화면의 컨트롤러는 각자 맡은 방문만 캡처하고 결과를 처리합니다.
        private bool AcceptsVisit(CurrentShopData shop) => shop != null &&
            (shop.VisitKind == ShopVisitKind.Training) == _trainingVisit;

        private bool TryCaptureContext(int mapKey, bool includeCleared = false)
        {
            if (mapKey <= 0 || _current.CurrentMapKey != mapKey || !_current.HasSelection || !AcceptsVisit(_current.Shop))
                return false;
            var selected = _current.CurrentStage;
            if (selected.NodeId <= 0 || selected.StageKey <= 0) return false;
            // 상점인지는 Buffer의 상점 상태(위 _current.Shop)가 말합니다. 노드 종류 이름(StageType)은 읽지 않습니다(설계 §12.6 Q-R9).
            bool found = false;
            foreach (StageProgressData node in _stages.GetStages(mapKey))
            {
                if (node.NodeId != selected.NodeId) continue;
                found = (includeCleared || !node.IsClear) && node.StageKey == selected.StageKey;
                break;
            }
            if (!found) return false;
            ChapterKey = mapKey;
            NodeId = new StageNodeId(selected.NodeId);
            _stageKey = selected.StageKey;
            _displayContext = _current.Shop;
            return true;
        }

        private bool MatchesDisplayContext()
        {
            if (_displayContext == null || !_current.HasSelection || _current.CurrentMapKey != ChapterKey ||
                _current.CurrentStage.NodeId != NodeId.Value || _current.CurrentStage.StageKey != _stageKey) return false;
            CurrentShopData currentShop = _current.Shop;
            if (!AcceptsVisit(currentShop) || currentShop.EntryId != _displayContext.EntryId) return false;
            return true;
        }

        internal void Tick()
        {
            try
            {
                _lifetime.Tick();
                if (!CanWork) return;
                if (!IsWaiting)
                {
                    // 영수증이 없을 때만 Buffer에 남은 같은 방문의 명령(이전 연결의 제출)을 넘겨받습니다.
                    if (!_input.TryGetNextCommand(0, out var next))
                    {
                        ReconcileWithoutRequest();
                        return;
                    }
                    if (next.Data.ChapterKey != ChapterKey || next.Data.NodeId != NodeId ||
                        _displayContext == null || next.Data.Context.EntryId != _displayContext.EntryId ||
                        next.Data.Context.StageKey.Value != _stageKey) return;
                    _pending = next;
                }
                bool sameContext = MatchesDisplayContext();
                if (!sameContext) BlockSubmission();
                if (!CanWork || !_results.TryGetShopResult(out var result) || !MatchesResult(result)) return;
                if (!sameContext && !IsMismatch(result)) return;
                HandleResult(result);
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        private bool MatchesResult(ShopCommandResult result)
        {
            if (result.RequestNumber != _pending.Number || result.Context != _pending.Data.Context) return false;
            ShopViewCommandData pending = _pending.Data;
            switch (pending.Kind)
            {
                case ShopViewCommandKind.Purchase:
                    return result.Kind == ShopCommandKind.Purchase && result.OfferId == pending.OfferId && result.PurchaseResult != null;
                case ShopViewCommandKind.PurchaseTraining:
                    return result.Kind == ShopCommandKind.PurchaseTraining && result.OwnedId == pending.OwnedId &&
                        result.TraitKey == pending.TraitKey && result.ExpectedRank == pending.ExpectedRank && result.PurchaseResult != null;
                default:
                    return result.Kind == ShopCommandKind.Complete && result.CompletionResult != null;
            }
        }

        private static bool IsMismatch(ShopCommandResult result) => result.Kind != ShopCommandKind.Complete
            ? ShopResultPolicy.ClassifyPurchase(result.PurchaseResult.FailureReason) == ShopResultCategory.Mismatch
            : !result.CompletionResult.Accepted;

        private void HandleResult(ShopCommandResult result)
        {
            // 구매는 방문을 완료하지 않습니다(Core는 구매 결과에 완료를 싣지 않음). 닫는 결과는 수락된 완료 하나뿐입니다.
            bool close = result.Kind == ShopCommandKind.Complete && result.CompletionResult.Accepted;
            bool spentGold = false;
            bool upgradedTrait = false;
            if (result.Kind != ShopCommandKind.Complete)
            {
                var failure = result.PurchaseResult.FailureReason;
                switch (ShopResultPolicy.ClassifyPurchase(failure))
                {
                    case ShopResultCategory.Success:
                        spentGold = PurchasePrice(result) > 0;
                        upgradedTrait = result.Kind == ShopCommandKind.PurchaseTraining;
                        break;
                    case ShopResultCategory.NormalRejection:
                        ShowResultError(ShopResultPolicy.ErrorOf(failure));
                        break;
                    default:
                        if (ShopResultPolicy.IsUnexpected(failure))
                            throw new InvalidOperationException($"상점 구매 이상 거절: {failure}");
                        close = true;
                        _report($"상점 구매 거절: {failure}");
                        break;
                }
            }
            else if (!result.CompletionResult.Accepted)
            {
                if (CanPermit())
                {
                    ShowResultError(StageOfferErrorKind.CompletionRetry);
                    if (CanWork) _report($"상점 완료 재시도 필요: {result.CompletionResult.FailureReason}");
                }
                else
                {
                    close = true;
                    _report($"상점 완료 거절: {result.CompletionResult.FailureReason}");
                }
            }

            if (!CanWork) return;
            if (!close)
            {
                CurrentShopData displayedShop = _current.Shop;
                StageOfferPopupModel model = _models.Build();
                if (!CanWork) return;
                _screen.Render(model);
                if (!CanWork) return;
                // 처리한 스냅샷을 기억해 다음 idle 갱신이 방금 표시한 거절 안내를 덮지 않습니다.
                _displayContext = displayedShop;
                // 남은 상품을 다시 열기 전에 잠깐 입력을 버려 더블클릭이 한 번 더 사지 않게 합니다.
                _stepInputOpensAt = UnityEngine.Time.unscaledTime + StepInputLockSeconds;
            }
            if (!CanWork || (!MatchesDisplayContext() && !IsMismatch(result))) return;
            _writer.RemoveCommandsThrough(_pending.Number);
            _pending = default;
            if (!CanWork) return;
            if (spentGold) _audio.Play(UiEvent.UseMoney);
            if (upgradedTrait) _audio.Play(UiEvent.Upgrade);
            _screen.SetCanSubmit(!close && CanSubmitNow());
            if (CanWork && close) CloseAndRefresh();
        }

        private int PurchasePrice(ShopCommandResult result)
        {
            if (result.Kind == ShopCommandKind.PurchaseTraining)
                return result.PurchaseResult.Training?.Price
                    ?? throw new InvalidOperationException($"[ShopPopup] 요청 {result.RequestNumber}의 훈련 영수증이 없습니다.");

            if (!_displayContext.TryGetOffer(result.OfferId, out var offer))
                throw new InvalidOperationException($"[ShopPopup] 요청 {result.RequestNumber}의 구매 상품({result.OfferId})이 없습니다.");
            return offer.Cost;
        }

        private void ReconcileWithoutRequest()
        {
            if (_displayContext == null) return;
            if (!MatchesDisplayContext() || _stages.IsCleared(ChapterKey, NodeId.Value))
            {
                BlockSubmission();
                if (CanWork) CloseAndRefresh();
                return;
            }
            // 구매 마크가 외부 처리 중 바뀌어도 현재 방문의 Buffer 값으로 다시 그립니다.
            if (_models.NeedsRefresh || !ReferenceEquals(_displayContext, _current.Shop))
            {
                CurrentShopData displayedShop = _current.Shop;
                StageOfferPopupModel model = _models.Build();
                if (!CanWork) return;
                _screen.Render(model);
                if (!CanWork || !MatchesDisplayContext()) return;
                _displayContext = displayedShop;
            }
        }

        /// <summary>
        /// 닫고 맵을 다시 그립니다. 완료든 불일치든 선택 화면으로 돌아갑니다. 다시 그린 맵이 복원을 예약하므로,
        /// 끝나지 않은 방문이면 지금 Buffer의 방문 상태로 다시 열리고, 끝난 방문이면 선택 화면이 돌아옵니다(평가 C-15).
        /// </summary>
        private void CloseAndRefresh()
        {
            if (IsOpen) _lifetime.CloseThen(true, FinishCloseAndRefresh);
            else FinishCloseAndRefresh();
        }

        private void FinishCloseAndRefresh()
        {
            if (!CanWork) return;
            _displayContext = null;
            _mapChanged();
        }

        private void ShowResultError(StageOfferErrorKind kind)
        {
            // 실패 안내는 화면마다 따로 두지 않고 공용 안내창 하나로 냅니다.
            if (IsOpen && _displayActive) _notice.Show(_texts.GetForStage(_stageKey).ErrorOf(kind));
        }
    }
}
