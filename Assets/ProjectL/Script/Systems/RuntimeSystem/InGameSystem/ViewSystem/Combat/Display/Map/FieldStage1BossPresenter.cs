using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 1장 보스 경고 표시입니다(1장 보스 패턴 View 설계 SW2, 계획 Tb.3). 음파는 강조 층 <see cref="FieldHighlightLayer.SoundWaveWarning"/>(예약 열마다 닿는 칸, 보스 칸은 뺌),
    /// 포효는 강조 층 <see cref="FieldHighlightLayer.Stage1RoarWarning"/>(Core 부채꼴 칸 중 닿는 칸)입니다.
    /// 두 경고 모두 칠한 칸 위에 밀리는 방향 큰 화살표를 필드가 그립니다(<see cref="FieldView.ShowPatternArrows"/>, 보스 패턴 큰 화살표 설계 BA4) — 음파는 열마다 하나, 포효는 밀림 방향 묶음마다 하나.
    /// 어느 칸인지는 Core 예약·닿는 범위가 원본이고(칸 규칙은 <see cref="CombatStage1BossCells"/> 한 곳), 사건 재생이 사건 순간에 맞춘 표시를
    /// 결과 끝 <see cref="Render"/>가 Buffer 값으로 다시 맞춥니다(메테오·용암 분출과 같은 규칙). 유닛이 움직이거나 조준해도 바꾸지 않습니다.
    /// </summary>
    /// <remarks>
    /// <para>큰 화살표는 경고로 칠한 칸(닿는 범위 반영)을 덮습니다. 옛 포효 방향 표지(윗줄 가운데, 예약 모양 그대로)를 대신합니다(큰 화살표 설계 §2).</para>
    /// <para>확성기(음파 발동 물체, 설계 §7)도 여기서 맞춥니다(<see cref="FieldStage1BossSpeakers"/>): 음파 경고를 맞출 때마다(진입·결과 끝·음파 예고 사건)
    /// 보스가 있으면 수·자리를 맞추고 없으면 숨깁니다.</para>
    /// <para>
    /// 닿는 범위(시작 줄·멈춘 칸)는 Buffer에 없어, 지금 보이는 (예약, 닿는 범위) 한 쌍을 음파·포효마다 이 표시가 기억합니다(기억 형식 <see cref="Stage1BossReachMemory{TReservation}"/>, 음파 예고 끊기 설계 WB5·WR5,
    /// 계획 TP-6·TP-W10). 들어오는 길은 예고 사건(그 순간 값)과 패턴 예보 답(<see cref="SetWaveReach"/>·<see cref="SetRoarReach"/>) 둘이고,
    /// 결과 끝 다시 맞추기는 Buffer 예약이 같은 값일 때만 기억을 씁니다. 호버 설명은 <see cref="WaveReachFor"/>·<see cref="RoarReachFor"/>로 같은 값을 읽고,
    /// 기억이 바뀔 때마다 <see cref="Version"/>이 오릅니다(검토 M1).
    /// </para>
    /// </remarks>
    internal sealed class FieldStage1BossPresenter : ICombatStage1BossField, ICombatStage1BossForecastFeedback, ICombatStage1BossReach
    {
        private readonly FieldView _field;
        private readonly List<CellCoord> _waveCells = new();
        // 지금 보이는 음파 경고의 예약·닿는 범위·격자입니다(설계 WB5). 예보 답으로 경고 칸만 다시 칠할 때 쓰는 마지막 보스 칸 사본도 함께 둡니다(TP-6).
        private readonly Stage1BossReachMemory<SoundWaveReservation> _wave = new(SoundWaveReservation.Empty,
            r => r.IsActive, (a, b) => a.SameValues(b), r => r.Columns, "음파");
        private readonly List<CellCoord> _waveBossCells = new();
        // 지금 보이는 포효 경고의 예약·닿는 범위·격자입니다(설계 WR5).
        private readonly Stage1BossReachMemory<Stage1RoarReservation> _roar = new(Stage1RoarReservation.Empty,
            r => r.IsActive, (a, b) => a.SameValues(b), r => r.Columns, "포효");
        private readonly List<CellCoord> _roarCells = new();
        // 큰 화살표에 넘기는 칸·밀림 방향입니다. 경고 칸을 칠할 때마다 다시 채웁니다.
        private readonly List<FieldPushCell> _pushes = new();
        private readonly FieldStage1BossSpeakers _speakers;
        private int _reachVersion;
        private bool _isReleased;

        /// <summary>1장 보스 패턴 표현 설정입니다.</summary>
        public Stage1BossVisualData Settings { get; }

        /// <inheritdoc/>
        public int Version => _reachVersion;

        internal FieldStage1BossPresenter(FieldView field, Stage1BossVisualData settings, IAudioSystemService audio)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _speakers = new FieldStage1BossSpeakers(field, settings, audio);
        }

        /// <summary>
        /// 진입·결과 끝에 Buffer 예약으로 두 경고와 확성기를 다시 맞춥니다. 예약이 없으면 경고를 끕니다.
        /// 닿는 범위는 Buffer 예약이 기억한 예약과 같은 값이면 기억한 범위, 아니면 없음(음파 = 판 끝까지, 포효 = 부채꼴 전체)입니다(음파 예고 끊기 설계 WB5·WR5).
        /// </summary>
        internal void Render(in Stage1BossWarnings warnings, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            ShowWave(warnings.Wave, _wave.ReachFor(warnings.Wave), warnings.BossCells, mapper, moveSpeakers: false);
            ShowRoar(warnings.Roar, _roar.ReachFor(warnings.Roar), mapper);
        }

        public void ShowWave(SoundWaveReservation reservation, Stage1PatternReach reach, IReadOnlyList<CellCoord> bossCells, FieldGridMapper mapper,
            bool moveSpeakers)
        {
            ThrowIfReleased();
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (bossCells == null) throw new ArgumentNullException(nameof(bossCells));
            if (_wave.Show(reservation, reach, mapper))
                _reachVersion++;
            _waveBossCells.Clear();
            _waveBossCells.AddRange(bossCells);
            PaintWave(mapper);
            // 확성기는 예고 열에 섭니다(설계 §7.8 SW17). 예고가 확성기보다 많은 열을 고르면 이 순간 모자란 만큼 나옵니다(설계 Q-SP1 A).
            _speakers.Sync(bossCells, reservation.IsActive ? reservation.Columns : Array.Empty<int>(), mapper, moveSpeakers);
        }

        public void ClearWave()
        {
            ThrowIfReleased();
            ForgetWave();
            _field.ClearLayer(FieldHighlightLayer.SoundWaveWarning);
            _field.ClearPatternArrows(FieldPatternArrowChannel.SoundWave);
        }

        /// <summary>
        /// 음파 예보 답입니다(설계 WB6, 계획 TP-6·TP-W12). 지금 보이는 음파 경고의 예약과 같은 값이면 닿는 범위를 바꾸고 경고 칸만 다시 칠합니다(확성기는 그대로).
        /// 예약이 다르거나 아직 그린 경고가 없으면 받지 않고 false입니다. 해제 뒤 호출은 무시하고 false입니다.
        /// </summary>
        public bool SetWaveReach(SoundWaveReservation reservation, Stage1PatternReach reach)
        {
            if (_isReleased) return false;
            if (!_wave.TryAccept(reservation, reach, out bool changed))
                return false;
            if (changed)
            {
                _reachVersion++;
                PaintWave(_wave.Mapper);
            }
            return true;
        }

        public Stage1PatternReach WaveReachFor(SoundWaveReservation reservation) => _wave.ReachFor(reservation);

        // 기억한 예약·닿는 범위로 음파 경고 칸을 칠합니다. 칸 규칙은 CombatStage1BossCells 한 곳입니다.
        private void PaintWave(FieldGridMapper mapper)
        {
            _waveCells.Clear();
            CombatStage1BossCells.WaveCells(_wave.Reservation, _wave.Reach, mapper.RowCount, _waveBossCells, _waveCells);
            if (_waveCells.Count == 0)
            {
                _field.ClearLayer(FieldHighlightLayer.SoundWaveWarning);
                _field.ClearPatternArrows(FieldPatternArrowChannel.SoundWave);
                return;
            }

            _field.SetLayerCells(FieldHighlightLayer.SoundWaveWarning, _waveCells);
            // 음파는 보드 아래쪽(보스 앞 → 열 끝)으로 밉니다. 열마다 따로 묶어 확성기 앞에서 닿는 끝까지 화살표 하나입니다(큰 화살표 설계 §2).
            _pushes.Clear();
            for (int i = 0; i < _waveCells.Count; i++)
                _pushes.Add(new FieldPushCell(_waveCells[i], CellCoord.Down));
            _field.ShowPatternArrows(FieldPatternArrowChannel.SoundWave, _pushes, FieldPushArrowSplit.Column,
                FieldPatternArrowSize.Lane, Settings.WaveArrowColor);
        }

        private void ForgetWave()
        {
            _waveCells.Clear();
            _waveBossCells.Clear();
            if (_wave.Forget())
                _reachVersion++;
        }

        public void ShowRoar(Stage1RoarReservation reservation, Stage1PatternReach reach, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (reservation == null) throw new ArgumentNullException(nameof(reservation));
            if (_roar.Show(reservation, reach, mapper))
                _reachVersion++;
            PaintRoar();
        }

        public void ClearRoar()
        {
            ThrowIfReleased();
            ForgetRoar();
            _field.ClearLayer(FieldHighlightLayer.Stage1RoarWarning);
            _field.ClearPatternArrows(FieldPatternArrowChannel.Stage1Roar);
        }

        /// <summary>
        /// 포효 예보 답입니다(설계 WR5, 계획 TP-W10·TP-W12). 지금 보이는 포효 경고의 예약과 같은 값이면 닿는 범위를 바꾸고 경고 칸·큰 화살표를 다시 그립니다.
        /// 예약이 다르거나 아직 그린 경고가 없으면 받지 않고 false입니다. 해제 뒤 호출은 무시하고 false입니다.
        /// </summary>
        public bool SetRoarReach(Stage1RoarReservation reservation, Stage1PatternReach reach)
        {
            if (_isReleased) return false;
            if (!_roar.TryAccept(reservation, reach, out bool changed))
                return false;
            if (changed)
            {
                _reachVersion++;
                PaintRoar();
            }
            return true;
        }

        public Stage1PatternReach RoarReachFor(Stage1RoarReservation reservation) => _roar.ReachFor(reservation);

        // 기억한 예약·닿는 범위로 포효 경고 칸과 큰 화살표를 그립니다. 칸 규칙은 CombatStage1BossCells 한 곳입니다.
        private void PaintRoar()
        {
            _roarCells.Clear();
            CombatStage1BossCells.RoarCells(_roar.Reservation, _roar.Reach, _roarCells);
            if (_roarCells.Count == 0)
            {
                _field.ClearLayer(FieldHighlightLayer.Stage1RoarWarning);
                _field.ClearPatternArrows(FieldPatternArrowChannel.Stage1Roar);
                return;
            }

            _field.SetLayerCells(FieldHighlightLayer.Stage1RoarWarning, _roarCells);
            // 밀림 방향은 Core 포효 방향의 칸 차이입니다. 지금 Core는 부채꼴 전체를 한 방향으로 밀어 화살표 하나이고, 칸마다 달라지면 묶음 규칙이 나눕니다.
            // 포효 화살표는 범위만큼 큽니다(최대 너비로 막지 않음, 2026-11-27 사용자). 잔해 그림자로 범위가 갈라지면 갈라진 구역마다 하나입니다.
            CellCoord step = CombatStage1BossCells.RoarStep(_roar.Reservation.Direction);
            _pushes.Clear();
            for (int i = 0; i < _roarCells.Count; i++)
                _pushes.Add(new FieldPushCell(_roarCells[i], step));
            _field.ShowPatternArrows(FieldPatternArrowChannel.Stage1Roar, _pushes, FieldPushArrowSplit.Connected,
                FieldPatternArrowSize.Area, Settings.RoarArrowColor);
        }

        private void ForgetRoar()
        {
            _roarCells.Clear();
            if (_roar.Forget())
                _reachVersion++;
        }

        /// <summary>진입 연출 동안 확성기 첫 등장을 붙잡습니다(보스가 올라온 뒤에 나오게, 설계 SW11).</summary>
        internal void HoldSpeakers() => _speakers.Hold();

        /// <summary>붙잡은 확성기를 놓고 마지막 경고 값으로 맞춥니다(유닛 등장 끝).</summary>
        internal void RevealSpeakers() => _speakers.Reveal();

        /// <summary>붙잡음만 풉니다(진입 취소). 확성기를 새로 세우지 않고 다음 그리기가 맞춥니다(묶음 끝 검토 L4).</summary>
        internal void DropSpeakerHold() => _speakers.Unhold();

        public void PairSpeakers(IReadOnlyList<int> columns, List<Stage1BossSpeakerAssignment> into)
        {
            ThrowIfReleased();
            _speakers.Pair(columns, into);
        }

        public Pose SpeakerPoseAt(int column, IReadOnlyList<CellCoord> bossCells, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            return _speakers.PoseAt(column, bossCells, mapper);
        }

        public Pose CellPose(CellCoord cell, FieldGridMapper mapper)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            return CombatCuePoints.CellPose(mapper, cell);
        }

        /// <summary>경고를 모두 끄고 확성기를 지웁니다. 전투가 바뀌면 이 경로로 지난 전투의 표시가 남지 않습니다.</summary>
        internal void Clear()
        {
            ForgetWave();
            ForgetRoar();
            _field.ClearLayer(FieldHighlightLayer.SoundWaveWarning);
            _field.ClearLayer(FieldHighlightLayer.Stage1RoarWarning);
            _field.ClearPatternArrows(FieldPatternArrowChannel.SoundWave);
            _field.ClearPatternArrows(FieldPatternArrowChannel.Stage1Roar);
            _speakers.Clear();
        }

        internal void Release()
        {
            if (_isReleased) return;
            _isReleased = true;
            // 확성기·큰 화살표도 Clear가 지웁니다(화살표 객체는 필드가 거둠).
            Clear();
        }

        private void ThrowIfReleased()
        {
            if (_isReleased) throw new InvalidOperationException("[FieldStage1BossPresenter] 해제된 표시입니다.");
        }
    }
}
