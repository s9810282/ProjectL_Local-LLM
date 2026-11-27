using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 1장 보스 패턴 예보의 배경 조회입니다(음파 예고 끊기 설계 WB6·WR3, 계획 TP-8~TP-10·TP-W9·TP-W12). 음파나 포효가 예약된 동안 판마다 한 번 Core에
    /// "지금 상태에서 음파·포효가 어디까지 닿나"(미리보기 종류 18)를 묻고, 받은 닿는 범위를 두 경고에 넘깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 닿는 범위는 Core 답(<see cref="Stage1BossForecastResult.WaveReach"/>·<see cref="Stage1BossForecastResult.RoarReach"/>)만 쓰고 View가 다시 훑지 않습니다.
    /// 사실 정체성은 (전투 번호, 조회 원본 버전, 음파 예약, 포효 예약)이며 같은 정체성에는 한 번만 묻습니다. 빈 답도 "답 받음"입니다.
    /// </para>
    /// <para>
    /// 경고 표시가 아직 받지 못한 답(경고를 그리기 전 등)은 들고 있다가, 같은 정체성인 동안 매 Tick 다시 건넵니다(검토 L1, TP-W12). Core에는 다시 묻지 않습니다.
    /// 예약이 없는 쪽은 건네지 않고 받은 것으로 칩니다.
    /// </para>
    /// <para>
    /// 포효 예고·플랫폼 예보와 달리 **그린 것을 지우지 않습니다**(설계 Q-WB3 A). 두 경고는 재생 중·적 턴에도 보여야 하므로, 닿는 범위의 수명은
    /// 경고 표시(예약이 같은 값인 동안 기억)가 맡고, 이 객체는 묻기·대조·넘기기만 합니다. 결과 재생 중에는 걸린 요청만 비웁니다(답이 낡음).
    /// 새로 묻는 것은 플레이어 입력의 안정 상태(<see cref="CombatInputPolicy.CanQueryStage1BossForecast"/>)에서만이고, 전경 입력 중에는 묻지 않습니다.
    /// 슬롯은 배경 요청 규칙(<see cref="CombatPreviewSlotRule"/>)을 따릅니다. 매 Tick 할당이 없습니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatStage1BossForecastTracker
    {
        private readonly ICombatViewBufferReadSink _read;
        private readonly ICombatViewBufferWriteSink _write;
        private readonly ICombatStage1BossForecastFeedback _display;
        private long _battle;
        private long _revision;
        private SoundWaveReservation _wave = SoundWaveReservation.Empty;
        private Stage1RoarReservation _roar = Stage1RoarReservation.Empty;
        private int _request;
        private bool _answered;
        // 받았지만 경고 표시가 아직 다 받지 않은 답입니다(검토 L1). 둘 다 받으면 비웁니다.
        private Stage1BossForecastResult _pending;
        private bool _waveTaken;
        private bool _roarTaken;

        internal CombatStage1BossForecastTracker(ICombatViewBufferReadSink read, ICombatViewBufferWriteSink write,
            ICombatStage1BossForecastFeedback display)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _write = write ?? throw new ArgumentNullException(nameof(write));
            _display = display ?? throw new ArgumentNullException(nameof(display));
        }

        /// <summary>
        /// 매 Tick 맞춥니다: 물을 사실이 아니면 비우고, 사실이 바뀌었으면 다시 물을 준비를 하고, 자기 응답이면 넘기고, 받지 않은 답은 다시 건네고,
        /// 아직 답이 없으면 묻습니다.
        /// </summary>
        /// <param name="wave">지금 Buffer의 음파 예약입니다(입력 분배가 읽어 넘김, 계획 TP-W13). 예약이 없으면 <see cref="SoundWaveReservation.Empty"/>입니다.</param>
        /// <param name="roar">지금 Buffer의 포효 예약입니다. 예약이 없으면 <see cref="Stage1RoarReservation.Empty"/>입니다.</param>
        /// <param name="hasForeground">전경 입력 소유자가 활성인지입니다. 활성이면 새로 묻지 않습니다.</param>
        /// <param name="answeredNumber">Core가 마지막으로 답한 요청 번호입니다.</param>
        /// <param name="latest">마지막으로 게시된 미리보기 응답입니다(번호 무관). 없으면 null입니다.</param>
        internal void Sync(in CombatInputFacts facts, SoundWaveReservation wave, Stage1RoarReservation roar, bool hasForeground, int answeredNumber,
            CombatPreviewResult latest)
        {
            if (wave == null) throw new ArgumentNullException(nameof(wave));
            if (roar == null) throw new ArgumentNullException(nameof(roar));
            if (!wave.IsActive && !roar.IsActive || !facts.HasBattle || facts.QueryRevision <= 0 || facts.StagePhase != StagePhase.Combat
                || CombatInputPolicy.IsTerminal(facts))
            {
                Clear();
                return;
            }
            if (_battle != facts.BattleInstanceId || _revision != facts.QueryRevision || !_wave.SameValues(wave) || !_roar.SameValues(roar))
            {
                ClearRequest();
                _answered = false;
                _pending = null;
                _battle = facts.BattleInstanceId;
                _revision = facts.QueryRevision;
                _wave = wave;
                _roar = roar;
            }
            // 결과 재생 중이면 걸린 답이 낡으므로 요청만 비웁니다. 그린 닿는 범위는 경고 표시가 그대로 둡니다(계획 TP-8).
            if (facts.IsPresenting)
            {
                ClearRequest();
                return;
            }
            if (_request != 0)
                ConsumeOrForget(latest, answeredNumber);
            OfferPending();

            if (_answered || _request != 0 || hasForeground || !CombatInputPolicy.CanQueryStage1BossForecast(facts))
                return;
            bool hasPreview = _read.HasPreview;
            if (!CombatPreviewSlotRule.ShouldRequestBackground(false, false,
                    hasPreview, hasPreview ? _read.Preview.Number : 0, answeredNumber))
                return;
            _request = _write.SetPreview(CombatViewPreviewData.Stage1BossForecast());
        }

        /// <summary>요청·받지 않은 답과 사실 정체성을 비웁니다(정지·물을 사실 아님). 보이는 닿는 범위는 지우지 않습니다. 비울 것이 없으면 바로 돌아갑니다.</summary>
        internal void Clear()
        {
            if (_request == 0 && _battle == 0)
                return;
            ClearRequest();
            _answered = false;
            _pending = null;
            _battle = 0;
            _revision = 0;
            _wave = SoundWaveReservation.Empty;
            _roar = Stage1RoarReservation.Empty;
        }

        // 자기 응답이면(같은 전투·판·두 예약) 받지 않은 답으로 둡니다. 응답이 아닌데 슬롯을 잃었거나 다른 답이 났으면 기다림을 끝냅니다(다음 Tick에 다시 묻음).
        private void ConsumeOrForget(CombatPreviewResult latest, int answeredNumber)
        {
            Stage1BossForecastResult answer = latest?.Stage1BossForecast;
            if (answer != null && latest.RequestNumber == _request)
            {
                ClearRequest();
                _answered = true;
                if (answer.BattleInstanceId == _battle && answer.QueryRevision == _revision &&
                    answer.Wave.SameValues(_wave) && answer.Roar.SameValues(_roar))
                {
                    _pending = answer;
                    _waveTaken = false;
                    _roarTaken = false;
                }
            }
            else if (!_read.HasPreview || _read.Preview.Number != _request || answeredNumber >= _request)
            {
                ClearRequest();
            }
        }

        // 받지 않은 답을 경고 표시에 건넵니다. 예약이 없는 쪽은 받은 것으로 칩니다. 둘 다 받으면 답을 버립니다(TP-W12).
        private void OfferPending()
        {
            if (_pending == null)
                return;
            if (!_waveTaken)
                _waveTaken = !_pending.Wave.IsActive || _display.SetWaveReach(_pending.Wave, _pending.WaveReach);
            if (!_roarTaken)
                _roarTaken = !_pending.Roar.IsActive || _display.SetRoarReach(_pending.Roar, _pending.RoarReach);
            if (_waveTaken && _roarTaken)
                _pending = null;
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
