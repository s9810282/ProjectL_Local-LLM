using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.MovePath
{
    /// <summary>빈 목적 칸에서 시작한 누름과, 다음 클릭까지 보이는 이동 후보를 관리합니다.</summary>
    internal sealed class CombatClickMove
    {
        private enum PreviewState
        {
            Waiting,
            Displayed,
            Rejected
        }

        private readonly CombatMovementQuote _quote;
        private readonly CombatMovementRangeTracker _range;
        private readonly ICombatMovementFeedback _display;
        private readonly ICombatActionRejectionSink _rejections;
        private readonly Func<CombatMovementRangeFacts> _current;
        private CombatMovementRangeFacts _candidate;
        private CombatMovementRangeFacts _pressFacts;
        private MovementPath _pressedPath;
        private int _confirmNumber;
        private long _generation;
        private PreviewState _state;
        // 고스트 공격 알림입니다(고스트 공격 설계 GA4 b.5). 견적이 표시·승인된 순간과 후보가 사라진 순간을 묶음에 알립니다.
        // 클릭 이동은 공격 입력을 모르고, 둘을 잇는 것은 묶음(CombatInteraction) 한 곳입니다.
        private Action<CombatGhostCandidate> _ghostReady;
        private Action _ghostEnded;

        internal CombatClickMove(CombatMovementQuote quote, CombatMovementRangeTracker range,
            ICombatMovementFeedback display, ICombatActionRejectionSink rejections, Func<CombatMovementRangeFacts> current)
        {
            _quote = quote ?? throw new ArgumentNullException(nameof(quote));
            _range = range ?? throw new ArgumentNullException(nameof(range));
            _display = display ?? throw new ArgumentNullException(nameof(display));
            _rejections = rejections ?? throw new ArgumentNullException(nameof(rejections));
            _current = current ?? throw new ArgumentNullException(nameof(current));
        }

        internal bool HasCandidate => _candidate.IsInitialized;
        internal bool NeedsPolling => HasCandidate || _pressedPath != null;

        /// <summary>고스트가 승인된 상태(표시 뒤 확정 가능)인지입니다.</summary>
        internal bool IsGhostReady => HasCandidate && _state == PreviewState.Displayed && _quote.IsApproved;

        /// <summary>고스트 알림을 겁니다. 묶음 생성 때 한 번 부릅니다.</summary>
        internal void BindGhost(Action<CombatGhostCandidate> ready, Action ended)
        {
            _ghostReady = ready ?? throw new ArgumentNullException(nameof(ready));
            _ghostEnded = ended ?? throw new ArgumentNullException(nameof(ended));
        }

        /// <summary>
        /// 승인된 고스트의 이동을 제출합니다(고스트 공격 설계 GA2). 제출하면 후보·표시를 정리하고 명령 번호를 돌려줍니다.
        /// 승인되지 않았거나 제출할 수 없으면 false이고 아무것도 바꾸지 않습니다.
        /// </summary>
        internal bool TrySubmitGhost(out int commandNumber)
        {
            commandNumber = 0;
            if (!IsGhostReady)
                return false;
            _state = PreviewState.Waiting;
            try
            {
                return _quote.TrySubmit(out commandNumber);
            }
            finally
            {
                Cancel();
            }
        }

        /// <summary>
        /// 고스트 공격 중 다른 빈 칸을 골랐을 때 그 칸으로 새 후보를 세웁니다(누름 + 같은 칸 뗌과 같음). 출발 칸 기준 이동 범위 안이 아니면
        /// 지금 후보를 정리하고 false입니다. 지금 고스트 칸은 이 길로 오지 않습니다(그 칸은 이동만 확정).
        /// </summary>
        internal bool Retarget(in CombatMovementRangeFacts facts, CellCoord cell, CharacterData actor)
        {
            if (HasCandidate && cell == _quote.Path?.Endpoint)
                throw new InvalidOperationException("지금 고스트 칸은 새 후보가 아니라 이동만 확정입니다.");
            if (!Press(facts, cell, false, awaitingAvailability: false))
                return false;
            Release(cell, actor);
            return HasCandidate;
        }

        internal bool Press(in CombatMovementRangeFacts facts, CellCoord? cell, bool occupied, bool awaitingAvailability)
        {
            ResetPress();
            bool expired = HasCandidate && !IsCurrent(facts);
            if (!cell.HasValue || occupied || (facts.IsInitialized && cell == facts.Origin))
            {
                Cancel();
                return false;
            }
            if (expired)
            {
                Cancel();
                return true;
            }
            if (!facts.IsInitialized)
                return false;
            if (!_range.TryGetShown(facts, out var range))
                return true;
            if (awaitingAvailability && !HasCandidate && range.Succeeded && range.Destinations.Length > 0)
                return true;
            if (!range.TryGetRoute(cell.Value, out var route))
            {
                Cancel();
                return false;
            }
            if (route.Origin != facts.Origin)
                throw new InvalidOperationException("이동 범위 경로의 출발 칸이 요청과 다릅니다.");

            if (HasCandidate && cell == _quote.Path.Endpoint)
            {
                if (_state == PreviewState.Waiting)
                    return true;
                if (_state == PreviewState.Displayed)
                    _confirmNumber = _quote.Number;
            }
            _pressFacts = facts;
            _pressedPath = route;
            return true;
        }

        internal void Release(CellCoord? cell, CharacterData actor)
        {
            var path = _pressedPath;
            var facts = _pressFacts;
            int confirm = _confirmNumber;
            ResetPress();
            if (path == null)
            {
                if (HasCandidate && cell != _quote.Path.Endpoint)
                    Cancel();
                return;
            }
            if (actor == null || cell != path.Endpoint || actor.EntityId != facts.ActorId || !facts.Matches(_current())
                || !_range.TryGetShown(facts, out var range) || !range.TryGetRoute(path.Endpoint, out var currentPath)
                || !ReferenceEquals(currentPath, path) || (HasCandidate && !IsCurrent(facts)))
            {
                Cancel();
                return;
            }
            if (confirm != 0)
            {
                // 표시 뒤 누른 같은 후보의 자격을 소비하고, 재진입해도 이 클릭으로는 한 번만 제출합니다.
                bool canSubmit = _state == PreviewState.Displayed && confirm == _quote.Number && _quote.IsApproved;
                _state = PreviewState.Waiting;
                try
                {
                    if (canSubmit)
                        _quote.TrySubmit();
                }
                finally
                {
                    Cancel();
                }
                return;
            }

            long replacementGeneration = _generation + 1;
            Cancel();
            if (_generation != replacementGeneration || !facts.Matches(_current()))
                return;
            _candidate = facts;
            long generation = ++_generation;
            try
            {
                _quote.Request(actor.EntityId, path, generation);
                _display.SetPathPlanning(true);
                if (generation != _generation) return;
                _display.BeginMovementPlanning(actor.EntityId, actor.CharacterKey, actor.Rotation.Value, facts.Origin);
                if (generation != _generation) return;
                _display.UpdateMovementPointer(null, null);
                if (generation == _generation)
                    _display.ShowDraft(path, null, true, path.Endpoint);
            }
            catch
            {
                if (generation == _generation) Cancel();
                throw;
            }
        }

        internal void Poll(CombatPreviewResult response)
        {
            var current = _current();
            if (_pressedPath != null && !_pressFacts.Matches(current))
                ResetPress();
            if (!HasCandidate)
                return;
            if (!IsCurrent(current))
            {
                Cancel();
                return;
            }
            if (_state != PreviewState.Waiting || !_quote.Matches(response, _generation))
                return;

            var move = response.Move.Value;
            bool approved = _quote.Accept(response);
            if (move.CanMove && !approved)
            {
                Cancel();
                return;
            }
            long generation = _generation;
            var path = _quote.Path;
            try
            {
                _display.ShowDraft(path, move, true, path.Endpoint);
                if (generation != _generation) return;
                if (approved && !_display.TryShowMovementStop(move.PathMovement.FinalStop))
                {
                    if (generation == _generation) Cancel();
                    return;
                }
                if (!approved)
                    _rejections.MovementRejected(move.FailureReason);
                if (generation != _generation) return;
                if (!IsCurrent(_current()))
                {
                    Cancel();
                    return;
                }
                _state = approved ? PreviewState.Displayed : PreviewState.Rejected;
                // 표시가 끝나고 같은 세대가 살아 있을 때만 고스트 공격을 엽니다. 알림 안에서 후보가 바뀌면 그 뒤를 보지 않습니다.
                // 공격 기준 칸은 Core가 이동을 끝까지 투영한 행위자 자리입니다. 토네이도 같은 위치 이동이 보이면 경로의 정지 칸과 다를 수 있습니다(리뷰 지적).
                if (approved && generation == _generation)
                    _ghostReady?.Invoke(new CombatGhostCandidate(_candidate.ActorId, path,
                        move.ProjectedActor?.Anchor ?? move.PathMovement.FinalStop));
            }
            catch
            {
                if (generation == _generation) Cancel();
                throw;
            }
        }

        private bool IsCurrent(in CombatMovementRangeFacts facts) =>
            _candidate.Matches(facts) && _quote.IsCurrent(_generation);

        private void ResetPress()
        {
            _pressFacts = default;
            _pressedPath = null;
            _confirmNumber = 0;
        }

        internal void Cancel()
        {
            ++_generation;
            ResetPress();
            if (!HasCandidate)
                return;
            _candidate = default;
            _state = PreviewState.Waiting;
            CleanupErrors.RunAll("클릭 이동 표시를 정리하지 못했습니다.",
                _quote.Clear, _display.EndMovementPlanning, _display.ClearDraft, () => _display.SetPathPlanning(false),
                () => _ghostEnded?.Invoke());
        }
    }
}
