using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 1장 보스 패턴 사건 79~86의 표시입니다(1장 보스 패턴 View 설계 SW3·SW4, 계획 Tb.5·Tc.4).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 예고(79·84)는 사건 순간에 경고를 켜고 예고 큐를 냅니다. 정산(81·86)은 그 경고를 끕니다(설계 Q-SW3 A). 둘 다 다음 사건을 막지 않습니다.
    /// 경고 칸은 늘 Core 예약이 원본이고, 결과 끝에는 표시가 Buffer 값으로 다시 맞춥니다.
    /// </para>
    /// <para>
    /// 포효 충격(85)은 옛 포효처럼 보스의 범위 공격 조립(<see cref="CombatAttackStart.TryComposeArea"/>)을 탑니다(설계 Q-SW2 A, 보스 공격 칸 클립).
    /// 맞는 순간(첫 해제)이 사건 완료라, 그 뒤 피해 묶음이 함께 맞고 밀림 묶음이 이어집니다(계획 TP-7·TP-9). 카메라는 옛 포효와 같은 도우미(<see cref="CombatBossCameraPieces"/>)로 줌·흔들림입니다.
    /// 보스 표시·클립이 없거나 조립을 시작하지 못하면 false라 틀이 행동 간격만큼 머문 뒤 완료합니다(옛 포효와 같음).
    /// </para>
    /// <para>
    /// 음파 충격(80)은 보스가 움직이지 않습니다(설계 §7 Q-SP2, 2026-11-21 사용자 "음파 공격 시에 보스 본체는 공격 모션 X"). 같은 출처·완료 정책의 틀
    /// (<see cref="CombatAttackStart.BeginStillArea"/>)에 확성기마다 맡은 열로 가는 이동 → 공격 클립을 넣고(x 순 짝, 모두 함께 출발·도착·발사 — SW13·P7),
    /// 쏘는 순간(클립 표식) + 음파 피격 지연에 확성기마다 음파 바람(<see cref="CombatSoundWindPiece"/>)이 나와 맡은 열을 따라 날아가며, 닿는 대상을 그때 풉니다
    /// (계획 §5.19 — 투사체, 사건 완료 = 첫 접촉). 바람이 닿지 못한 대상은 가장 긴 바람이 끝날 때 함께 풉니다. 바람 이펙트가 비어 있으면 옛 길대로
    /// 첫 확성기의 쏘는 순간 + 피격 지연에 출처를 모두 풉니다(SW14). 떠나는 순간 음파 충격 큐(<see cref="Stage1BossVisualData.WaveImpactCues"/>)를
    /// 공격한 확성기마다 그 자리에서 내고(SW15), 카메라 흔들림도 그 순간입니다. 보스 공격 소리 줄은 첫 확성기 공격 클립 기준입니다(P6).
    /// 맡을 확성기가 없으면(없어야 정상) 경고를 한 번 남기고 사건 시작 + 피격 지연에 풉니다. 그때는 기준 클립이 없어 보스 공격 소리 줄·카메라 흔들림·충격 큐도 내지 않습니다.
    /// </para>
    /// <para>
    /// 발구르기(82)는 낙석 발동입니다(2026-11-21 사용자). 보스 클립 묶음에 패턴 동작 줄(<see cref="CombatUnitMotionKey.Stage1Stomp"/>)이 있으면 보스가 그 동작을 재생하고,
    /// 첫 이벤트(+ 지연) = 발이 땅에 닿는 순간에 발구르기 큐·소리를 내고 잔해 낙하를 시작합니다. 줄이 없으면 사건 순간이 그 순간입니다(계획 §5.7).
    /// 잔해마다 낙석 충돌과 같은 돌 하나 조립(<see cref="CombatRockfallDropComposer"/> — 낙하·충돌 큐·충돌 소리, 값은 낙석 표현 설정)을 붙여,
    /// 돌이 칸에 닿는 순간 잔해를 표시 사실에 더합니다. 모두 닿으면 사건이 끝납니다(계획 §5.5). 잔해 제거(83)는 표시 사실에서 빼고 부서짐 큐를 냅니다(설계 Q-SW5 A, 계획 TP-10).
    /// </para>
    /// </remarks>
    internal sealed class CombatStage1BossEventHandler : CombatEventHandler
    {
        private readonly ICombatStage1BossField _field;
        private readonly ICombatRockfallField _rockfall;
        private readonly CombatMomentCuePlayback _cues;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatAttackStart _attacks;
        private readonly CombatShownFacts _facts;
        private readonly CombatCameraWindow _camera;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraMotionSettings _cameraMotion;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;
        private readonly CombatUnitPresentationWindow _presentation;
        // 칸 계산 작업 목록입니다(호출 안에서만 씀).
        private readonly List<CellCoord> _cells = new();
        // 음파 열을 맡은 확성기 작업 목록입니다(호출 안에서만 씀).
        private readonly List<Stage1BossSpeakerAssignment> _speakers = new();
        // 확성기마다의 공격 클립 항목 번호(_speakers와 같은 차례)와 음파 바람 하나의 접촉 작업 목록입니다(호출 안에서만 씀).
        private readonly List<int> _clips = new();
        private readonly List<(float Progress, EntityId Target)> _contacts = new();
        private bool _warnedNoSpeaker;

        /// <param name="rockfall">낙석 표시 입구입니다. 발구르기 잔해가 낙석과 같은 돌·낙하 값으로 떨어집니다.</param>
        /// <param name="presentation">유닛 표시 창구입니다. 보스의 패턴 동작(발구르기) 클립을 읽습니다.</param>
        internal CombatStage1BossEventHandler(ICombatStage1BossField field, ICombatRockfallField rockfall, CombatMomentCuePlayback cues,
            CombatPieceRunPlayer pieces, CombatAttackStart attacks, CombatShownFacts facts, CombatCameraWindow camera, CombatEffectWindow effects,
            CombatCameraMotionSettings cameraMotion, Func<FieldGridMapper> mapper, CombatEventAudio sound, CombatUnitPresentationWindow presentation)
        {
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _attacks = attacks ?? throw new ArgumentNullException(nameof(attacks));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _cameraMotion = cameraMotion ?? throw new ArgumentNullException(nameof(cameraMotion));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
        }

        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version)
        {
            switch (e)
            {
                case CombatSoundWaveImpactEvent wave:
                    return TryBeginWaveImpact(wave, completed, version);
                case CombatStage1RoarImpactEvent roar:
                {
                    // 포효가 닿는 칸만 영향 칸입니다(열 그림자, 음파 예고 끊기 설계 WR5·계획 TP-W8). 막힌 칸의 유닛은 Core도 때리지 않습니다.
                    _cells.Clear();
                    CombatStage1BossCells.RoarCells(roar.Reservation, roar.Reach, _cells);
                    return TryBeginRoarImpact(e, roar.Reservation.BossId, _cells.ToArray(), completed, version);
                }
                default:
                    return false;
            }
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatStage1StompEvent stomp)
                return false;
            if (TryBeginStomp(stomp, completed, version))
                return true;
            // 시작하지 못하면 발구르기 큐·소리를 지금 내고 잔해를 바로 보입니다(결과 끝 다시 맞추기와 같은 모습).
            ShowStompNow(stomp);
            IReadOnlyList<StructureCombatFacts> created = stomp.Created;
            for (int i = 0; i < created.Count; i++)
                _facts.ApplyStructure(created[i]);
            if (created.Count > 0)
                _facts.Render();
            return false;
        }

        internal override void ApplyFacts(CombatEvent e)
        {
            switch (e)
            {
                case CombatSoundWaveWarningEvent warning:
                    ShowWaveWarning(warning);
                    break;
                case CombatSoundWaveSettledEvent _:
                    _field.ClearWave();
                    break;
                case CombatStage1DebrisRemovedEvent removed:
                    RemoveDebris(removed.Removed);
                    break;
                case CombatStage1RoarWarningEvent warning:
                    ShowRoarWarning(warning);
                    break;
                case CombatStage1RoarSettledEvent _:
                    _field.ClearRoar();
                    break;
            }
        }

        // 포효 충격(85): 보스 범위 공격 조립에 카메라 줌·흔들림을 덧붙입니다. 피격 지연은 값 표의 포효 피격 지연입니다(클립의 맞는 순간 뒤 그만큼 늦게 해제).
        private bool TryBeginRoarImpact(CombatEvent source, EntityId bossId, CellCoord[] cells, Action completed, int version)
        {
            // 보스는 돌지 않고 지금 보이는 방향을 지킵니다(포효와 같음, 계획 TP-6).
            Rotation4 rotation = _facts.FindCharacter(bossId)?.Rotation ?? default;
            CombatAttackShape shape = CombatAttackShape.ForStage1Pattern(source, bossId, rotation, cells, null, _field.Settings.RoarHitDelay);
            // 공격 표시는 보스 자신의 것입니다(덮어쓰기 없음).
            if (!_attacks.TryComposeArea(shape, null, version, out CombatComposition composition, out CombatClipPoints points))
                return false;
            CombatBossCameraPieces.Add(composition, points, _camera, _cameraMotion, zoom: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = source;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 음파 충격(80): 보스는 가만히 있고, 확성기가 맡은 열로 가서 쏩니다(설계 §7 SW13·SW14). 쏘는 순간 + 음파 피격 지연에 바람이 떠나고,
        // 대상은 바람이 닿을 때 맞습니다(계획 §5.19). 바람 이펙트가 비면 그 순간 모두 함께 맞습니다(옛 길).
        private bool TryBeginWaveImpact(CombatSoundWaveImpactEvent wave, Action completed, int version)
        {
            SoundWaveReservation reservation = wave.Reservation;
            EntityId bossId = reservation.BossId;
            FieldGridMapper mapper = _mapper();
            Stage1BossVisualData settings = _field.Settings;
            IReadOnlyList<CellCoord> bossCells = BossCellsOf(bossId);
            _cells.Clear();
            // 영향 칸도 충격 사건의 닿는 범위로 자릅니다(음파 예고 끊기 계획 TP-11, 칸 규칙 하나).
            CombatStage1BossCells.WaveCells(reservation, wave.Reach, mapper.RowCount, bossCells, _cells);
            Rotation4 rotation = _facts.FindCharacter(bossId)?.Rotation ?? default;
            CombatAttackShape shape = CombatAttackShape.ForStage1Pattern(wave, bossId, rotation, _cells.ToArray(),
                CombatSpecialAttackKey.Trait(TraitKey.SoundWave), settings.WaveHitDelay);
            CombatComposition composition = _attacks.BeginStillArea(shape, version, out Action release, out Action<EntityId> releaseTarget);

            _speakers.Clear();
            if (bossCells.Count > 0)
                _field.PairSpeakers(reservation.Columns, _speakers);
            CombatPieceSignal fire = CombatClipEventSignals.SignalOf(CombatClipEventIds.Primary);
            // 바람이 있으면 대상은 바람이 닿을 때 맞습니다(계획 §5.19). 없으면 옛 길(첫 확성기가 쏘는 순간 모두 함께)입니다.
            bool winds = settings.WaveWindEffect != EffectType.Empty;
            _clips.Clear();
            int firstClip = -1;
            int firstWind = -1;
            int longestWind = -1;
            float longestSeconds = -1f;
            // 확성기는 예고 때 이미 맡은 열로 갔습니다(설계 §7.8 SW17) — 모두 서 있으면 걷지 않고 바로 쏩니다. 하나라도 열이 다르거나 아직 가는 중이면
            // (예고를 못 본 경우) 옛 길대로 모두 함께 걸어가 함께 쏩니다(SW13·P7).
            float moveSeconds = 0f;
            for (int i = 0; i < _speakers.Count; i++)
            {
                FieldStage1BossSpeaker speaker = _speakers[i].Speaker;
                if (speaker.Column != _speakers[i].Column || speaker.IsMoving)
                    moveSeconds = settings.SpeakerMoveSeconds;
            }
            for (int i = 0; i < _speakers.Count; i++)
            {
                Stage1BossSpeakerAssignment assignment = _speakers[i];
                Pose destination = _field.SpeakerPoseAt(assignment.Column, bossCells, mapper);
                // 출처 완료 조립이라 항목은 기다림 표시를 달지 않습니다(사건 완료 = 첫 해제, Gate 정책). 실행은 모든 항목이 끝날 때까지 돕니다(보스 공격 조립과 같음).
                int move = composition.Add(new CombatSpeakerMovePiece(assignment.Speaker, assignment.Column, destination,
                    moveSeconds, settings.SpeakerMoveSmooth), CombatPieceStart.AtStart());
                int clip = composition.Add(new CombatSpeakerClipPiece(assignment.Speaker, settings.SpeakerAttackClip, settings.SpeakerAttackTimings),
                    CombatPieceStart.After(move, CombatPieceSignal.End));
                _clips.Add(clip);
                if (firstClip < 0)
                    firstClip = clip;
                if (!winds)
                    continue;
                CombatSoundWindPiece windPiece = ComposeWind(destination, assignment.Column, wave, bossId, bossCells, mapper, releaseTarget,
                    out float seconds);
                int wind = composition.Add(windPiece, CombatPieceStart.After(clip, fire, shape.HitDelay));
                if (firstWind < 0)
                    firstWind = wind;
                if (seconds > longestSeconds)
                {
                    longestSeconds = seconds;
                    longestWind = wind;
                }
            }

            if (firstClip < 0 && !_warnedNoSpeaker)
            {
                _warnedNoSpeaker = true;
                Debug.LogWarning($"[CombatStage1BossEventHandler] 음파를 맡을 확성기가 없어 사건 시작에 바로 맞힙니다(확성기는 음파 예고 때 열 수만큼 나와야 합니다): {bossId}");
            }
            CombatPieceStart fireStart = firstClip < 0 ? CombatPieceStart.AtStart() : CombatPieceStart.After(firstClip, fire);
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.Stage1SoundWave), fireStart);
            int hit;
            if (firstWind >= 0)
            {
                // 떠나는 순간 = 첫 바람의 시작(그 조각이 Hit을 냄). 바람이 닿지 못한 대상(맡을 확성기가 없는 열 등)은 가장 긴 바람이 끝날 때 함께 풉니다.
                hit = firstWind;
                composition.Add(new CombatReleasePiece(release), CombatPieceStart.After(longestWind, CombatPieceSignal.End));
            }
            else
            {
                hit = composition.Add(new CombatReleasePiece(release), firstClip < 0
                    ? CombatPieceStart.AtStart(shape.HitDelay)
                    : CombatPieceStart.After(firstClip, fire, shape.HitDelay));
            }

            if (firstClip >= 0)
            {
                CombatBossCameraPieces.Add(composition, new CombatClipPoints(firstClip, hit), _camera, _cameraMotion, zoom: false);
                AddWaveImpactCues(composition, fire, shape.HitDelay, bossCells, mapper);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = wave;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 확성기 하나의 음파 바람입니다(계획 §5.19·§5.22). 출발 = 확성기 자리 + 값 표 보정, 방향 = 확성기 앞(음파가 내려가는 쪽), 높이는 출발 높이 그대로.
        // 끝 = Core가 그 열에서 음파가 멈췄다고 한 칸(벽·잔해, 충격 사건의 닿는 범위 Reach)의 앞쪽(확성기 쪽) 테두리, 멈춘 칸이 없으면 그 열 맨 끝 칸(줄 0)의 바깥 테두리입니다.
        // 막는 규칙은 Core 원본이고 여기서는 칸만 읽습니다(설계 §7.10 SW19). 접촉 = 그 열의 음파 칸(CombatStage1BossCells.IsWaveCell — 충격 사건의 멈춘 칸으로 자름,
        // 음파 예고 끊기 계획 TP-11)에 선 필드 유닛마다 그 칸 가운데까지 간 비율이고, 진행률 순입니다(출발 자리보다 뒤면 0 = 떠나는 순간).
        // 실제로 맞는 대상인지는 Gate가 압니다(아니면 해제가 아무 일도 안 함).
        private CombatSoundWindPiece ComposeWind(Pose speaker, int column, CombatSoundWaveImpactEvent wave, EntityId bossId,
            IReadOnlyList<CellCoord> bossCells, FieldGridMapper mapper, Action<EntityId> releaseTarget, out float seconds)
        {
            Stage1BossVisualData settings = _field.Settings;
            SoundWaveReservation reservation = wave.Reservation;
            Pose start = CombatCuePoints.Apply(speaker, settings.WaveWindOffset, settings.WaveWindRotation);
            Vector3 forward = speaker.rotation * Vector3.forward;
            Vector3 up = speaker.rotation * Vector3.up;
            float halfCell = Vector3.ProjectOnPlane(mapper.CellOffsetToWorld(new CellCoord(0, 1)), up).magnitude * .5f;
            bool blocked = wave.Reach.TryGetStop(column, out CellCoord stop);
            Vector3 edge = blocked
                ? CombatCuePoints.CellPose(mapper, stop).position - forward * halfCell
                : CombatCuePoints.CellPose(mapper, new CellCoord(column, 0)).position + forward * halfCell;
            float length = Mathf.Max(0f, Vector3.Dot(edge - start.position, forward));

            _contacts.Clear();
            IReadOnlyList<CharacterCombatFacts> characters = _facts.Characters;
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterCombatFacts character = characters[i];
                if (character.EntityId == bossId || character.Area != CharacterRuntimeArea.Field || character.Health.IsDead)
                    continue;
                float nearest = float.PositiveInfinity;
                IReadOnlyList<CellCoord> cells = character.OccupiedCells;
                for (int c = 0; c < cells.Count; c++)
                {
                    CellCoord cell = cells[c];
                    // 멈춘 칸과 그 너머(아래)는 음파 칸이 아닙니다(칸 규칙이 충격 사건의 닿는 범위로 자름, Core 훑기와 같은 뜻).
                    if (cell.X != column || !CombatStage1BossCells.IsWaveCell(reservation, wave.Reach, cell, bossCells))
                        continue;
                    nearest = Mathf.Min(nearest, Vector3.Dot(CombatCuePoints.CellPose(mapper, cell).position - start.position, forward));
                }
                if (float.IsPositiveInfinity(nearest))
                    continue;
                _contacts.Add((length > 0f ? Mathf.Clamp01(nearest / length) : 0f, character.EntityId));
            }
            _contacts.Sort(ByProgress);
            seconds = length / settings.WaveWindSpeed;
            return new CombatSoundWindPiece(_effects, settings.WaveWindEffect, start, start.position + forward * length, settings.WaveWindSpeed,
                _contacts.ToArray(), releaseTarget);
        }

        private static int ByProgress((float Progress, EntityId Target) a, (float Progress, EntityId Target) b) => a.Progress.CompareTo(b.Progress);

        // 음파 충격 큐: 음파가 떠나는 순간(그 확성기가 쏘는 순간 + 피격 지연) 공격한 확성기마다 그 확성기 자리에서 냅니다(설계 SW15).
        // 앞(+Z)은 음파가 내려가는 방향(보드 아래쪽)입니다. 확성기 i의 공격 클립 항목은 _clips[i]입니다.
        private void AddWaveImpactCues(CombatComposition composition, CombatPieceSignal fire, float hitDelay, IReadOnlyList<CellCoord> bossCells,
            FieldGridMapper mapper)
        {
            CombatEventCues cues = _field.Settings.WaveImpactCues;
            if (cues.IsEmpty)
                return;
            var sinks = new CombatCueSinks(_effects, _camera, null, null);
            for (int i = 0; i < _speakers.Count; i++)
            {
                Pose pose = _field.SpeakerPoseAt(_speakers[i].Column, bossCells, mapper);
                CombatCueComposer.Add(composition, new CombatCueAnchors().StartAt(CombatPieceStart.After(_clips[i], fire, hitDelay)),
                    cues, CombatCuePoints.ForCell(pose), sinks);
            }
        }

        // 음파 예고: 예고 열을 켜고(예고 순간 닿는 범위 — 시작 줄(확성기 앞)부터 멈춘 칸 바로 위까지, 음파 예고 끊기 설계 WB3·WB8),
        // 열마다 음파가 닿는 가장 위 칸에 예고 큐를 냅니다.
        private void ShowWaveWarning(CombatSoundWaveWarningEvent warning)
        {
            SoundWaveReservation reservation = warning.Reservation;
            FieldGridMapper mapper = _mapper();
            IReadOnlyList<CellCoord> bossCells = BossCellsOf(reservation.BossId);
            // 확성기는 이 순간 예고 열로 걸어갑니다(설계 §7.8 SW17). 예고는 다음 사건을 막지 않습니다.
            _field.ShowWave(reservation, warning.Reach, bossCells, mapper, moveSpeakers: true);
            CombatEventCues cues = _field.Settings.WaveWarningCues;
            if (cues.IsEmpty)
                return;
            IReadOnlyList<int> columns = reservation.Columns;
            for (int i = 0; i < columns.Count; i++)
                if (CombatStage1BossCells.TryGetWaveTopCell(columns[i], warning.Reach, mapper.RowCount, bossCells, out CellCoord top))
                    _cues.PlayAccent(cues, CombatCuePoints.ForCell(_field.CellPose(top, mapper)));
        }

        // 포효 예고: 부채꼴 중 닿는 칸(예고 순간 닿는 범위, 음파 예고 끊기 설계 WR3)·방향 표지를 켜고, 부채꼴 맨 윗줄 가운데 칸에 예고 큐를 냅니다.
        // 방향 표지·큐 자리는 닿는 범위와 상관없이 예약 모양 그대로입니다(계획 TP-W10).
        private void ShowRoarWarning(CombatStage1RoarWarningEvent warning)
        {
            Stage1RoarReservation reservation = warning.Reservation;
            FieldGridMapper mapper = _mapper();
            _field.ShowRoar(reservation, warning.Reach, mapper);
            CombatEventCues cues = _field.Settings.RoarWarningCues;
            if (cues.IsEmpty)
                return;
            _cells.Clear();
            CombatStage1BossCells.RoarTopRow(reservation, _cells);
            if (_cells.Count > 0)
                _cues.PlayAccent(cues, CombatCuePoints.ForCell(_field.CellPose(_cells[_cells.Count / 2], mapper)));
        }

        // 조립을 시작하지 못했을 때만 씁니다: 보스 칸 가운데에 발구르기 큐와 소리를 지금 냅니다.
        private void ShowStompNow(CombatStage1StompEvent stomp)
        {
            FieldGridMapper mapper = _mapper();
            Stage1BossVisualData settings = _field.Settings;
            if (!settings.StompCues.IsEmpty && TryGetBossPose(stomp.BossId, mapper, out Pose boss))
                _cues.PlayAccent(settings.StompCues, CombatCuePoints.ForCell(boss));
            _sound.Play(CombatEventSounds.Stage1Stomp());
        }

        // 발구르기 = 낙석 발동입니다(2026-11-21 사용자). 보스 클립 묶음에 발구르기 동작 줄이 있으면 그 동작을 재생하고 첫 이벤트(+ 지연)를 발이 닿는 순간으로,
        // 없으면 사건 순간을 그 순간으로 씁니다. 그 순간에 발구르기 큐(값 표)·소리를 내고, 잔해마다 낙석 충돌과 같은 돌 하나 조립(CombatRockfallDropComposer —
        // 낙하·충돌 큐·충돌 소리, 값은 낙석 표현 설정 하나)을 낙석 간격으로 붙여, 돌이 칸에 닿는 순간 잔해를 표시 사실에 더해 다시 그립니다. 모두 끝나면 사건이 끝납니다.
        private bool TryBeginStomp(CombatStage1StompEvent stomp, Action completed, int version)
        {
            FieldGridMapper mapper = _mapper();
            Stage1BossVisualData settings = _field.Settings;
            var composition = CombatComposition.ForAction(CombatPieceCompletion.General);
            int clip = -1;
            CombatPieceSignal landSignal = CombatPieceSignal.End;
            float landDelay = 0f;
            if (_presentation.TryGetMotionClip(stomp.BossId, CombatUnitMotionKey.Stage1Stomp, out CombatClipMotion motion))
            {
                composition.Lease(stomp.BossId, CombatPieceChannel.Clip);
                clip = composition.Add(new CombatClipPiece(stomp.BossId, motion), CombatPieceStart.AtStart(), waits: true);
                CombatClipEventEntry moment = motion.Events[0];
                landSignal = CombatClipEventSignals.SignalOf(moment.EventId);
                landDelay = moment.Delay;
            }
            CombatPieceStart Landed(float after) =>
                clip < 0 ? CombatPieceStart.AtStart(after) : CombatPieceStart.After(clip, landSignal, landDelay + after);

            var sinks = new CombatCueSinks(_effects, _camera, null, null);
            if (!settings.StompCues.IsEmpty && TryGetBossPose(stomp.BossId, mapper, out Pose boss))
                CombatCueComposer.Add(composition, new CombatCueAnchors().StartAt(Landed(0f)), settings.StompCues, CombatCuePoints.ForCell(boss), sinks);
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.Stage1Stomp), Landed(0f));

            float interval = _rockfall.Settings.DropIntervalSeconds;
            IReadOnlyList<StructureCombatFacts> created = stomp.Created;
            for (int i = 0; i < created.Count; i++)
            {
                StructureCombatFacts debris = created[i];
                int drop = CombatRockfallDropComposer.Add(composition, _rockfall, sinks, _sound, _field.CellPose(debris.Anchor, mapper), Landed(i * interval));
                composition.Add(new CombatInvokePiece(() => ShowDebris(debris)), CombatPieceStart.After(drop, CombatPieceSignal.End));
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = stomp;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 떨어진 잔해 하나를 표시 사실에 더하고 바로 다시 그립니다.
        private void ShowDebris(StructureCombatFacts debris)
        {
            _facts.ApplyStructure(debris);
            _facts.Render();
        }

        // 잔해 제거: 잔해마다 부서짐 큐를 내고 표시 사실에서 뺍니다(이미 부서져 빠진 것은 그대로). 다시 그리기는 틀이 합니다.
        private void RemoveDebris(IReadOnlyList<StructureCombatFacts> removed)
        {
            if (removed.Count == 0)
                return;
            FieldGridMapper mapper = _mapper();
            CombatEventCues cues = _field.Settings.DebrisBreakCues;
            for (int i = 0; i < removed.Count; i++)
            {
                if (!cues.IsEmpty)
                    _cues.PlayAccent(cues, CombatCuePoints.ForCell(_field.CellPose(removed[i].Anchor, mapper)));
                _facts.RemoveStructure(removed[i].EntityId);
            }
            _sound.Play(CombatEventSounds.Stage1DebrisBreak());
        }

        // 보스가 차지한 칸입니다(지금 보이는 사실). 보스 사실이 없으면 빈 목록입니다.
        private IReadOnlyList<CellCoord> BossCellsOf(EntityId bossId) =>
            _facts.FindCharacter(bossId)?.OccupiedCells ?? Array.Empty<CellCoord>();

        // 보스 칸들의 가운데 자리입니다(칸 표면 평균, 회전은 필드 방향).
        private bool TryGetBossPose(EntityId bossId, FieldGridMapper mapper, out Pose pose)
        {
            IReadOnlyList<CellCoord> cells = BossCellsOf(bossId);
            if (cells.Count == 0)
            {
                pose = default;
                return false;
            }
            Pose first = _field.CellPose(cells[0], mapper);
            Vector3 sum = first.position;
            for (int i = 1; i < cells.Count; i++)
                sum += _field.CellPose(cells[i], mapper).position;
            pose = new Pose(sum / cells.Count, first.rotation);
            return true;
        }
    }
}
