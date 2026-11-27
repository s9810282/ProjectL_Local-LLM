using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 이동 플랫폼 예보의 배경 조회입니다(기둥·플랫폼 View 설계 PP6, 결정 Q-PP6 A — 플레이어 입력 동안 늘). 플랫폼이 있는 전투에서 판마다 한 번
    /// Core에 "다음 경계에 플랫폼이 어디로 가나"(미리보기 종류 15)를 묻고, 받은 경로의 끝 자리를 그립니다. 사실이 바뀌면 지우고 다시 묻습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 경로는 Core 답(<see cref="PlatformForecastResult.Paths"/>)만 쓰고 View가 다시 계산하지 않습니다. 낡은 답(전투·조회 판·컨트롤러 턴·경계가 바뀜)은
    /// 읽기 창구(<c>TryGetLatestPreview</c>)가 이미 숨깁니다. 이 객체는 자기 요청 번호의 답만 받습니다.
    /// </para>
    /// <para>
    /// 사실 정체성은 (전투 번호, 조회 원본 버전)입니다. 결과 재생 중·입력 닫힘·종료·전투 국면 아님이면 지웁니다. 새로 묻는 것은 플레이어 입력의 안정 상태
    /// (<see cref="CombatInputPolicy.CanQueryPlatformForecast"/>)에서만이고, 전경 입력 중에는 새로 묻지 않습니다(그린 예보는 남김).
    /// 슬롯은 배경 요청 규칙(<see cref="CombatPreviewSlotRule"/>)을 따릅니다(포효 예고와 같은 꼴).
    /// </para>
    /// </remarks>
    internal sealed class CombatPlatformForecastTracker
    {
        private readonly ICombatViewBufferReadSink _read;
        private readonly ICombatViewBufferWriteSink _write;
        private readonly ICombatPlatformForecastFeedback _display;
        private long _battle;
        private long _revision;
        private int _request;
        private bool _answered;
        private bool _shown;

        internal CombatPlatformForecastTracker(ICombatViewBufferReadSink read, ICombatViewBufferWriteSink write,
            ICombatPlatformForecastFeedback display)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _write = write ?? throw new ArgumentNullException(nameof(write));
            _display = display ?? throw new ArgumentNullException(nameof(display));
        }

        /// <summary>매 Tick 맞춥니다: 지울 사실이면 지우고, 사실이 바뀌었으면 다시 묻고, 자기 응답이면 그립니다.</summary>
        /// <param name="hasPlatforms">이 전투에 보이는 이동 플랫폼이 있는지입니다. 없으면 묻지 않습니다.</param>
        /// <param name="hasForeground">전경 입력 소유자가 활성인지입니다. 활성이면 새로 묻지 않습니다.</param>
        /// <param name="answeredNumber">Core가 마지막으로 답한 요청 번호입니다.</param>
        /// <param name="latest">마지막으로 게시된 미리보기 응답입니다(낡은 플랫폼 예보는 읽기 창구가 숨김). 없으면 null입니다.</param>
        internal void Sync(in CombatInputFacts facts, bool hasPlatforms, bool hasForeground, int answeredNumber, CombatPreviewResult latest)
        {
            if (!hasPlatforms || !CanKeep(facts))
            {
                Clear();
                return;
            }
            if (_battle != facts.BattleInstanceId || _revision != facts.QueryRevision)
            {
                Clear();
                _battle = facts.BattleInstanceId;
                _revision = facts.QueryRevision;
            }
            if (_request != 0)
                ConsumeOrForget(latest, answeredNumber);

            if (_answered || _request != 0 || hasForeground || !CombatInputPolicy.CanQueryPlatformForecast(facts))
                return;
            bool hasPreview = _read.HasPreview;
            if (!CombatPreviewSlotRule.ShouldRequestBackground(false, false,
                    hasPreview, hasPreview ? _read.Preview.Number : 0, answeredNumber))
                return;
            _request = _write.SetPreview(CombatViewPreviewData.PlatformForecast());
        }

        /// <summary>요청·그린 예보를 모두 지웁니다(표현 정리·정지·지울 사실). 지울 것이 없으면 바로 돌아갑니다.</summary>
        internal void Clear()
        {
            if (_request == 0 && !_shown && _battle == 0)
                return;
            ClearRequest();
            _answered = false;
            _battle = 0;
            _revision = 0;
            if (!_shown)
                return;
            _shown = false;
            _display.ClearPlatformForecast();
        }

        private static bool CanKeep(in CombatInputFacts facts) =>
            facts.HasBattle && facts.QueryRevision > 0 && facts.StagePhase == StagePhase.Combat && !facts.IsPresenting
                && !CombatInputPolicy.IsInputClosed(facts) && !CombatInputPolicy.IsTerminal(facts);

        // 자기 응답이면 그립니다. 응답이 아닌데 슬롯을 잃었거나 다른 답이 났으면 기다림을 끝냅니다(다음 Tick에 다시 묻음).
        private void ConsumeOrForget(CombatPreviewResult latest, int answeredNumber)
        {
            PlatformForecastResult answer = latest?.PlatformForecast;
            if (answer != null && latest.RequestNumber == _request)
            {
                ClearRequest();
                _answered = true;
                if (answer.Paths.Count > 0)
                {
                    _shown = true;
                    _display.ShowPlatformForecast(answer.Paths, answer.Coverage == PlatformForecastCoverage.KnownInformationConditional);
                }
                else if (_shown)
                {
                    _shown = false;
                    _display.ClearPlatformForecast();
                }
            }
            else if (!_read.HasPreview || _read.Preview.Number != _request || answeredNumber >= _request)
            {
                ClearRequest();
            }
        }

        // 자기 요청이 슬롯에 있을 때만 비웁니다(판단은 Buffer의 번호 있는 비우기).
        private void ClearRequest()
        {
            if (_request != 0)
                _write.ClearPreview(_request);
            _request = 0;
        }
    }
}
