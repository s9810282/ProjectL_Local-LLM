#if UNITY_EDITOR || DEVELOPMENT_BUILD
using CombatInputProfiler = global::ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.CombatInputProfiler;
#endif
using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 정보창이 고른 유닛의 범위 답을 받아 표시에 넘기는 입력 기능입니다(보스 패턴 정보창 설계 BI8). 1장 음파 보스 패턴은 이 답(<c>Stage1Boss</c>)으로만 옵니다.
    /// 배경 소유자이고, 유닛 호버처럼 미리보기 슬롯을 배경 요청 규칙(<see cref="CombatPreviewSlotRule"/>)으로 나눠 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>매 Tick(감시 단계) 차례입니다(설계 BI8·BI11, Core → View 인계 "Reading a selected unit").</para>
    /// <list type="number">
    /// <item>고른 캐릭터가 없으면 넘긴 답을 비우고 자기 요청을 거둡니다.</item>
    /// <item>넘긴 답이 지금(고른 유닛·전투 번호·조회 판)과 같으면 아무것도 하지 않습니다.</item>
    /// <item>공유 답 기억(<see cref="CombatUnitRangeAnswers"/>)에 지금 판의 그 유닛 답이 있으면 묻지 않고 넘깁니다. 지난 답은 비우지 않고 바로 바꿔 끼웁니다(정보창을 한 번만 그림, 검토 L13). 호버가 받은 답도 여기 있습니다.</item>
    /// <item>없으면 넘긴 답을 비웁니다. 적 턴·결과 재생 동안은 새 답이 없어 비어 있습니다(Q-BI9 B). 그 뒤 전경 미리보기가 없고(<c>canShow</c>) 유닛 범위 조회가 허락될 때(<see cref="CombatInputPolicy.CanInspectUnit"/>) 슬롯이 한가하면 묻습니다.</item>
    /// </list>
    /// <para>응답 단계는 자기 번호의 답을 공유 기억의 받는 규칙(<see cref="CombatUnitRangeAnswers.Receive"/>)에 넘깁니다. 표시에 넘기는 곳은 감시 단계 하나입니다(계획 TP-21).</para>
    /// <para>고른 캐릭터는 아군도 포함합니다(설계 P5). View가 "1장 보스일 것 같은 유닛"을 미리 거르지 않습니다. 묶음 목록 맨 뒤라 같은 Tick의 다른 배경 요청이 먼저 슬롯을 씁니다.</para>
    /// </remarks>
    internal sealed class CombatSelectedUnitRangeRequest
    {
        private readonly ICombatViewBufferWriteSink _input;
        private readonly ICombatViewBufferReadSink _requests;
        private readonly ICombatStateBufferReadSink _state;
        private readonly ICombatInspectionRangeFeedback _feedback;
        private readonly CombatUnitRangeAnswers _answers;
        private readonly CombatCommandGate _gate;

        // 자기 요청입니다. 번호·유닛·전투가 한 묶음입니다.
        private int _requestNumber;
        private EntityId _requestUnit;
        private long _requestBattle;

        // 표시에 넘긴 답의 열쇠입니다. 이 셋이 지금과 다르면 비웁니다(설계 BI11).
        private bool _shown;
        private EntityId _shownUnit;
        private long _shownBattle;
        private long _shownRevision;

        internal CombatSelectedUnitRangeRequest(
            ICombatViewBufferWriteSink input,
            ICombatViewBufferReadSink requests,
            ICombatStateBufferReadSink state,
            ICombatInspectionRangeFeedback feedback,
            CombatUnitRangeAnswers answers,
            CombatCommandGate gate)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _requests = requests ?? throw new ArgumentNullException(nameof(requests));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
            _answers = answers ?? throw new ArgumentNullException(nameof(answers));
            _gate = gate ?? throw new ArgumentNullException(nameof(gate));
            InputOwner = new OwnerAdapter(this);
        }

        /// <summary>입력 기능 묶음의 공통 수명에 참여하는 창구입니다. 포인터를 받지 않는 배경 소유자입니다(계획 TP-20).</summary>
        internal CombatInputOwner InputOwner { get; }

        /// <summary>매 Tick 맞춥니다(감시 단계). 차례는 클래스 설명의 넷입니다.</summary>
        internal void Poll(in CombatInputFacts facts, bool canShow)
        {
            EntityId selected = _feedback.InspectedCharacterId;
            long battle = facts.HasBattle ? facts.BattleInstanceId : 0;
            long revision = facts.QueryRevision;

            if (selected.IsEmpty || battle == 0)
            {
                ClearShown();
                ClearOwnedRequest();
                return;
            }
            if (_shown && _shownUnit == selected && _shownBattle == battle && _shownRevision == revision)
                return;
            if (_answers.TryGet(battle, revision, selected, out CombatUnitRangeAnswers.Answer answer))
            {
                ClearOwnedRequest();
                _feedback.ShowRangeAnswer(answer.Range);
                _shown = true;
                _shownUnit = selected;
                _shownBattle = battle;
                _shownRevision = revision;
                return;
            }

            ClearShown();
            if (_requestNumber != 0 && (_requestUnit != selected || _requestBattle != battle))
                ClearOwnedRequest();
            ForgetLostRequest();
            if (!canShow || !CombatInputPolicy.CanInspectUnit(facts, _gate.HasPending))
                return;
            bool hasPreview = _requests.HasPreview;
            // 지금 판의 답은 기억에 없다는 것을 위에서 확인했으므로 "답 받음"은 거짓입니다(R-b는 자기 요청이 기다리는 중인지만 봄).
            if (!CombatPreviewSlotRule.ShouldRequestBackground(false, _requestNumber != 0,
                    hasPreview, hasPreview ? _requests.Preview.Number : 0, _state.AnsweredPreviewNumber))
                return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _requestNumber = CombatInputProfiler.SetPreview(_input, CombatViewPreviewData.UnitAttackRange(selected));
#else
            _requestNumber = _input.SetPreview(CombatViewPreviewData.UnitAttackRange(selected));
#endif
            _requestUnit = selected;
            _requestBattle = battle;
        }

        /// <summary>
        /// Core가 현재 요청에 답했습니다. 자기 번호의 답이면 받고 true입니다. 그 유닛의 답이면 공유 기억의 받는 규칙에 넘기고(같은 전투·답의 판 = 지금 판일 때만 기억),
        /// 표시에는 다음 감시 단계가 넘깁니다.
        /// </summary>
        internal bool PreviewAnswered(in CombatInputFacts facts)
        {
            var answer = facts.PreviewAnswer;
            if (answer == null || _requestNumber == 0 || answer.RequestNumber != _requestNumber)
                return false;

            EntityId unit = _requestUnit;
            long requestedBattle = _requestBattle;
            ClearOwnedRequest();
            if (answer.UnitRange is UnitAttackRangeResult range && range.UnitId == unit)
                _answers.Receive(requestedBattle, facts.BattleInstanceId, facts.QueryRevision, range);
            return true;
        }

        /// <summary>자기 요청을 거둡니다. 고른 유닛·넘긴 답은 그대로입니다(전경 진입·결과 재생 전·표현·입력 정리).</summary>
        internal void Release() => ClearOwnedRequest();

        /// <summary>
        /// 자기 요청을 거두고 넘긴 답의 기록을 잊습니다(오류 정지·씬 연결 해제). 표시는 부르지 않습니다 — 정리 중에 정보창을 다시 그리지 않고,
        /// 표시 쪽 사본은 정보창 Presenter의 <c>Clear</c>·<c>Release</c>가 비웁니다(검토 L12).
        /// </summary>
        internal void Stop()
        {
            ClearOwnedRequest();
            ForgetShown();
        }

        private void ClearShown()
        {
            if (!_shown)
                return;
            ForgetShown();
            _feedback.ClearRangeAnswer();
        }

        private void ForgetShown()
        {
            _shown = false;
            _shownUnit = EntityId.Empty;
            _shownBattle = 0;
            _shownRevision = 0;
        }

        // 자기 요청이 슬롯에서 밀려났으면 기다림을 끝냅니다. 슬롯이 다시 한가할 때 새로 요청합니다(R-a).
        private void ForgetLostRequest()
        {
            if (_requestNumber != 0 && (!_requests.HasPreview || _requests.Preview.Number != _requestNumber))
                ForgetRequest();
        }

        // 자기 요청이 슬롯에 있을 때만 비웁니다(판단은 Buffer의 번호 있는 비우기).
        private void ClearOwnedRequest()
        {
            if (_requestNumber == 0)
                return;
            _input.ClearPreview(_requestNumber);
            ForgetRequest();
        }

        private void ForgetRequest()
        {
            _requestNumber = 0;
            _requestUnit = EntityId.Empty;
            _requestBattle = 0;
        }

        /// <summary>
        /// 공통 수명의 단계마다 어느 메서드인지만 답합니다(배경 소유자). 표시를 쉬는 단계·입력이 끊기는 단계는 자기 요청만 거두고,
        /// 정지(씬 연결 해제)는 넘긴 답도 비웁니다. 선택 강제 종료는 정보창 선택과 무관해 아무것도 하지 않습니다.
        /// </summary>
        private sealed class OwnerAdapter : CombatInputOwner
        {
            private readonly CombatSelectedUnitRangeRequest _request;

            internal OwnerAdapter(CombatSelectedUnitRangeRequest request) => _request = request;

            internal override bool IsBackground => true;

            internal override void ObserveTick(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, bool canShow) =>
                _request.Poll(facts, canShow);

            internal override bool PreviewAnswered(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters) =>
                _request.PreviewAnswered(facts);

            internal override void YieldToForeground() => _request.Release();
            internal override void BeforeResult() => _request.Release();
            internal override void CancelPresentation() => _request.Release();
            internal override void CancelInputs() => _request.Release();
            internal override void Stop() => _request.Stop();
        }
    }
}
