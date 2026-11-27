using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 결과 하나의 사건을 기존 View Tick 안에서 Core 순서대로 표시에 넘기는 연출입니다(설계 §9·§9.2).
    /// 걸음은 표시(<see cref="ICombatMovementPlaybackPresenter.BeginStep"/>)가 유닛별 레인에서 보간하고 걸음 사건 완료를 알리며, 그 밖의 사건은 <see cref="ICombatEventPlayback.BeginEvent"/>가 완료를 알립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Buffer 확인·Flow·최종 표시 반영은 CombatViewSystem의 책임입니다. 세대 번호로 취소 뒤 늦게 온 완료 통지를 무시합니다.
    /// 표시 계약이 없는 사건은 사실 반영 없이 건너뛰고 경고만 남깁니다(리팩토링 설계 D1). 최종 사실은 결과 확인 전 표시 갱신이 맞춥니다.
    /// 표시 쪽 계약은 <see cref="ICombatEventPlayback"/> 하나로 받고 형식 검사로 꺼내 쓰지 않습니다(D6).
    /// </para>
    /// <para>
    /// 시작 순서·의존의 질문은 순서 원본(<see cref="CombatPresentationOrder"/>)에 묻습니다(행동 단위 연출 순서 설계 AO5). 사건이 속한 행동 구간의 계획이 답하고
    /// (공격 행동 = 박자 목록, 그 밖 = 지금 규칙 — 같은 묶음이면서 주체가 다를 때만 겹침), 표시가 허락하면 시작합니다.
    /// 사건의 앞 부분 항목(반사 숫자)은 계기가 오면 사건 시작과 따로 한 번 냅니다(계획 TP-20).
    /// 유닛 자원·Gate 판단(지금 시작해도 되는지)은 표시가 소유합니다.
    /// </para>
    /// <para>
    /// 걸음은 유닛별 레인에서 함께 돌 수 있고, 걸음별 사건 완료는 시작 때 넘긴 통지로 받습니다(동시 처리 설계 C5·C6).
    /// 통지는 상태만 바꾸고, 경로 끝 연출 시작 등 다음 동작은 이 객체의 Tick 훑기가 합니다(걸음 Tick 안 재진입 방지).
    /// </para>
    /// </remarks>
    internal sealed partial class OrderedCombatPresentation : ICombatPresentation, ICombatSourceSettlement, ICombatPlanProgress
    {
        private enum EventState : byte
        {
            Pending,
            Started,
            // 걸음의 사건 완료 통지를 받았고, 경로 끝 판단을 기다립니다(Tick 훑기가 처리).
            StepDone,
            // 마지막 걸음이 끝나고 경로 끝 연출(방향 복귀)을 기다립니다.
            Ending,
            Completed,
        }

        private ICombatEventPlayback _eventPlayback;
        private CombatMovementPlayback _movement;
        private CombatResult _result;
        private Action<CombatPresentationOutcome> _finished;
        // 순서 질문(시작 후보·훑기 멈춤·묶음 주체·출처 후속)의 원본입니다(행동 단위 연출 순서 설계 AO5, 계획 TP-1).
        private readonly CombatPresentationOrder _order = new();
        // 결과 하나의 사건별 상태입니다. 결과마다 새 배열이라 이전 결과의 늦은 완료가 새 상태를 바꾸지 못합니다.
        private EventState[] _states = Array.Empty<EventState>();
        // 첫 미완료 사건 색인입니다. 앞은 모두 완료입니다.
        private int _first;
        private int _generation;
        private bool _isCancelling;
        // 이 연결에서 이미 경고한 사건 형식입니다. 적 턴마다 같은 경고가 쌓이지 않게 연결마다 한 번만 남깁니다.
        private readonly HashSet<Type> _warnedUnsupported = new();

        public void Attach(ICombatEventPlayback playback)
        {
            if (playback == null)
                throw new ArgumentNullException(nameof(playback));

            Cancel();
            _eventPlayback = playback;
            _movement = new CombatMovementPlayback(_eventPlayback);
            _warnedUnsupported.Clear();
            // 후속 정리 질문의 원본은 이 재생기 상태입니다(유닛 행동 계획 TP-13). 표시 쪽은 붙을 때 받습니다.
            _eventPlayback.BindSettlement(this);
        }

        /// <summary>
        /// 출처의 맞는 순간 후속 중 그 유닛 것이 모두 완료됐는지입니다(<see cref="ICombatSourceSettlement"/>). 앞 색인(<c>_first</c>) 앞은 모두 완료라 그 뒤만 봅니다.
        /// 아직 시작하지 않았고 출처가 끝나기 전에는 시작할 수 없는 후속(<see cref="CombatPresentationOrder.CanStartBeforeSourceEnds"/>)은 세지 않습니다(유닛 행동 묶음 끝 검토 M1).
        /// 그 후속 앞의 사건이 출처 전체 종료를 기다리면(예: 공격자 자신의 반사 피해 — Gate 규칙 1), 세는 순간 출처 실행과 서로 기다려 멈추기 때문입니다.
        /// 그때 수호자는 먼저 돌아오고, 그 후속은 돌아온 자리에서 나옵니다. 대상 해제 계기만 기다리는 후속(공격 계획 ②)은 셉니다(행동 단위 연출 순서 묶음 끝 검토 M2).
        /// </summary>
        public bool IsSettled(CombatEvent source, EntityId unit)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (_result == null) return true;
            for (int i = _first; i < _states.Length; i++)
            {
                if (_states[i] == EventState.Completed || !_order.IsHitFollowUpOf(_result.Events[i], source, unit))
                    continue;
                if (_states[i] == EventState.Pending && !_order.CanStartBeforeSourceEnds(i, this))
                    continue;
                return false;
            }
            return true;
        }

        public void Play(CombatResult result, Action<CombatPresentationOutcome> onFinished)
        {
            if (_eventPlayback == null || _result != null)
                throw new InvalidOperationException("연출 연결/순서가 잘못되었습니다.");

            foreach (var e in result.Events)
            {
                if (CombatEventTypeTable.RouteOf(e) == CombatEventRoute.Skip && _warnedUnsupported.Add(e.GetType()))
                    UnityEngine.Debug.LogWarning(
                        $"[OrderedCombatPresentation] 표시 계약이 없는 전투 사건을 건너뜁니다: {e.GetType().Name}({e.Kind}), 결과 {result.Sequence}. " +
                        "최종 상태는 결과 확인 전 표시 갱신으로 맞춥니다.");
            }

            _movement ??= new CombatMovementPlayback(_eventPlayback);
            _result = result;
            _finished = onFinished;
            _states = new EventState[result.Events.Count];
            _first = 0;
            _order.Begin(result);
            TraceResultBegin(result);
            _eventPlayback.BeginPresentation(result);
            Tick(0);
        }

        public void Tick(float deltaTime)
        {
            // 최초 필드 생성은 결과 사건 없이 시작됩니다. 같은 재생기 프레임 경로를 계속 진행합니다.
            _eventPlayback?.TickPresentation(deltaTime);
            if (_result == null)
                return;
            TraceTick(deltaTime);

            int generation = _generation;
            // 계기가 온 앞 부분 항목(반사 숫자)을 사건 훑기보다 먼저 냅니다. 같은 Tick에 시작하는 밀림과 함께 나옵니다(계획 TP-20).
            if (!ShowDueEarlyParts(generation))
                return;
            for (int i = _first; _result != null && i < _states.Length; i++)
            {
                if (_states[i] == EventState.Pending)
                {
                    CombatEvent e = _result.Events[i];
                    // 표시 계약이 없는 사건은 대기·사실 반영 없이 넘긴다(경고는 Play에서 남겼다).
                    if (CombatEventTypeTable.RouteOf(e) == CombatEventRoute.Skip)
                    {
                        _states[i] = EventState.Completed;
                        TraceCompleted(i);
                    }
                    else if (!_order.CanStart(i, this))
                        TraceOrderWait(i);
                    else if (_eventPlayback.CanBeginPresentationEvent(e, ScheduledSubjectOf(i)))
                    {
                        Start(i, e);
                        // 사건 시작 안에서 취소·다시 연결되면 이 Tick을 멈춘다.
                        if (_generation != generation || _result == null)
                            return;
                    }
                    else
                        TraceDisplayWait(i, e);
                }

                if (_states[i] == EventState.StepDone)
                {
                    FinishStep(i);
                    if (_generation != generation || _result == null)
                        return;
                }

                if (_states[i] == EventState.Completed)
                {
                    if (i == _first) _first++;
                    continue;
                }

                // 장벽(묶음 밖 미완료 사건 등)에서 뒤 사건 훑기를 멈춘다(설계 C4). 무엇이 장벽인지는 그 구간의 계획이 정한다.
                if (_order.StopsScan(i, this))
                    break;
            }

            // 이번 훑기에서 시작한 사건이 바로 신호를 냈으면(시작 순간 해제 등) 같은 Tick에 그 앞 부분도 냅니다.
            if (_result == null || !ShowDueEarlyParts(generation))
                return;
            if (_first < _states.Length)
                return;

            if (!_eventPlayback.IsPresentationComplete)
                return;

            var finished = _finished;
            TraceResultEnd(cancelled: false);
            _result = null;
            _finished = null;
            finished(CombatPresentationOutcome.Completed);
        }

        public void Detach()
        {
            try
            {
                Cancel();
            }
            finally
            {
                _eventPlayback = null;
                _movement = null;
            }
        }

        public void Cancel()
        {
            if (_isCancelling)
                return;

            _isCancelling = true;
            _generation++;
            if (_result != null) TraceResultEnd(cancelled: true);
            _result = null;
            _finished = null;
            _states = Array.Empty<EventState>();
            _first = 0;
            _order.Clear();
            var movement = _movement;
            _movement = null;
            List<Exception> errors = null;
            try
            {
                // 한 자원의 해제가 실패해도 다른 연출 정리를 시도한다. 늦은 완료는 이미 무효화했다.
                if (movement != null)
                    CleanupErrors.Try(movement.Detach, ref errors);
                if (_eventPlayback != null)
                    CleanupErrors.Try(_eventPlayback.CancelPresentation, ref errors);
            }
            finally
            {
                _isCancelling = false;
            }

            CleanupErrors.ThrowIfAny(errors, "[OrderedCombatPresentation] 연출 취소 중 정리에 실패했습니다.");
        }

        // 계기가 온 앞 부분 항목을 모두 냅니다. 내는 중 취소·다시 연결되면 거짓입니다(이 Tick을 멈춤).
        private bool ShowDueEarlyParts(int generation)
        {
            int index;
            while (_result != null && (index = _order.TakeDueEarlyPart(this, out CombatEventPart part)) >= 0)
            {
                _eventPlayback.ShowEarlyPart(_result.Events[index], part);
                if (_generation != generation || _result == null)
                    return false;
                TraceEarlyPart(index);
            }
            return _result != null;
        }

        // 묶음 해석이 그 사건을 어느 대상의 일로 정했는지입니다(동시 밀림 대상 차례 계획 TP-1·TP-8). 여러 대상 밀림에서 옮긴 주체 없는 사건만 값이 있고,
        // 표시의 시작 질의·단정이 그 대상의 연출만 기다리게 합니다. 나머지 사건은 null이라 사건 형식 표의 주체를 씁니다.
        private EntityId? ScheduledSubjectOf(int index) =>
            _order.TryGetScheduledSubject(index, out EntityId subject) ? subject : (EntityId?)null;

        // 계획이 읽는 진행 상태입니다(ICombatPlanProgress). 결과를 재생하는 동안만 불립니다.
        int ICombatPlanProgress.First => _first;
        CombatEvent ICombatPlanProgress.EventAt(int index) => _result.Events[index];
        bool ICombatPlanProgress.IsCompleted(int index) => _states[index] == EventState.Completed;
        bool ICombatPlanProgress.IsStarted(int index) => _states[index] == EventState.Started;
        ICombatEventPlayback ICombatPlanProgress.Playback => _eventPlayback;

        // 추적 기록 지점입니다(행동 단위 연출 순서 설계 AO8, 계획 TP-12). 에디터에서만 구현이 있고(OrderedCombatPresentation.Trace.cs), 빌드에서는 부르는 줄도 없어집니다.
        partial void TraceResultBegin(CombatResult result);
        partial void TraceTick(float deltaTime);
        partial void TraceOrderWait(int index);
        partial void TraceDisplayWait(int index, CombatEvent e);
        partial void TraceStarted(int index);
        partial void TraceCompleted(int index);
        partial void TraceEarlyPart(int index);
        partial void TraceResultEnd(bool cancelled);

        private void Start(int index, CombatEvent e)
        {
            _states[index] = EventState.Started;
            TraceStarted(index);
            int generation = _generation;
            EventState[] states = _states;
            CombatEventRoute route = CombatEventTypeTable.RouteOf(e);
            if (route == CombatEventRoute.Step)
            {
                var c = (CombatCharacterEvent)e;
                // 걸음 사건 완료 통지는 상태만 바꾼다. 경로 끝 판단은 Tick 훑기가 한다(걸음 Tick 안에서 다른 연출을 시작하지 않음).
                _movement.BeginStep(c, () =>
                {
                    if (_generation == generation && ReferenceEquals(states, _states) && _states[index] == EventState.Started)
                        _states[index] = EventState.StepDone;
                });
            }
            else if (route == CombatEventRoute.Return)
            {
                _movement.ShowReturn((CombatCharacterEvent)e);
                if (_generation == generation && ReferenceEquals(states, _states) && _states[index] == EventState.Started)
                {
                    _states[index] = EventState.Completed;
                    TraceCompleted(index);
                }
            }
            else
            {
                _eventPlayback.BeginEvent(e, () =>
                {
                    if (_generation == generation && ReferenceEquals(states, _states) && _states[index] == EventState.Started)
                    {
                        _states[index] = EventState.Completed;
                        TraceCompleted(index);
                    }
                }, ScheduledSubjectOf(index));
            }
        }

        // 사건 완료 통지를 받은 걸음을 마친다. 경로 끝 걸음이면 경로 끝 연출(방향 복귀)을 거쳐 완료한다.
        private void FinishStep(int index)
        {
            var step = (CombatCharacterEvent)_result.Events[index];
            if (!IsLastMovementStep(index, step))
            {
                _states[index] = EventState.Completed;
                TraceCompleted(index);
                return;
            }
            // 걸음 완료 뒤에도 필드 외형 등 다른 표시가 경로 종료를 막을 수 있습니다.
            // 시작 가능할 때까지 StepDone을 유지합니다. 보간 중 조기 완료의 복귀 예약 여부는 표시가 판단합니다.
            if (!_eventPlayback.CanBeginMovementEnd(step))
                return;

            _states[index] = EventState.Ending;
            int generation = _generation;
            EventState[] states = _states;
            _eventPlayback.BeginMovementEnd(step, () =>
            {
                if (_generation == generation && ReferenceEquals(states, _states) && _states[index] == EventState.Ending)
                {
                    _states[index] = EventState.Completed;
                    TraceCompleted(index);
                }
            });
        }

        /// <summary>
        /// 중간 표시 사건은 건너뛰되 새 행동(<see cref="CombatEventTypeTable.IsActionStart"/>: 공격·포효·소환·턴)·다른 대상 이동을 경로 경계로 삼습니다.
        /// 포효 뒤 같은 유닛의 넉백 이동을 앞 자발적 경로의 연속으로 보지 않습니다(보스 활성화 설계 D8).
        /// </summary>
        private bool IsLastMovementStep(int index, CombatCharacterEvent step)
        {
            for (int i = index + 1; i < _result.Events.Count; i++)
            {
                CombatEvent next = _result.Events[i];
                if (CombatEventTypeTable.IsActionStart(next))
                    break;
                if (next is CombatCharacterEvent character)
                {
                    if (character.Kind == CombatEventKind.Returned)
                        break;
                    if (character.Kind == CombatEventKind.Moved)
                        return character.Expected.EntityId != step.Expected.EntityId;
                }
            }
            return true;
        }
    }
}
