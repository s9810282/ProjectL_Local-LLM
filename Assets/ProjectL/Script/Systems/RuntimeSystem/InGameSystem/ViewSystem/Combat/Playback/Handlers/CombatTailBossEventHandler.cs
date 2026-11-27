using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 챕터 2 꼬리 보스 사건의 표시입니다(꼬리 보스 View 설계 TB3, 계획 Tc.2). 사건 순서는 Core 게시 순서 그대로이고(계약 "Play events in their published order"),
    /// 칸은 사건 값만 읽습니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>경고(73): 사실 시점에 경고를 켜고 경고 큐·소리. 다음 사건을 막지 않습니다. 중심이 없으면 아무것도 그리지 않습니다.</item>
    /// <item>분쇄(70): 행동 시작이고 공격 출처입니다(사건 형식 표). 보스 꼬리 찌르기(패턴 동작 줄 <see cref="CombatUnitMotionKey.TailShatter"/>) → 그 첫 이벤트 + 지연에
    /// 분쇄 큐(중앙 칸)·불길 칸 큐·소리 → 꼬리 모델이 중앙 칸에서 솟아 뚫음 → 맞는 순간 출처 해제·경고 끄기입니다(설계 TB16). 출처 완료라 첫 해제가 사건 완료이고,
    /// 그때 뒤따르는 피해 묶음(근원 = 보스 + 공격 그룹)이 함께 반응합니다. 분쇄 시작에 보스의 "꼬리 넣은 채" 상태 동작을 켜고(설계 TB21),
    /// 이펙트 순간 + 설정 시간에 중앙 칸 타일을 지웁니다(그 분쇄의 낭떠러지 72를 미리 보임, 설계 TB24).</item>
    /// <item>국면 변경(69): 경고 → 노출이고 중심이 있으면 꼬리는 분쇄에서 이미 솟았으므로 사실만입니다(못 솟았으면 Idle로 바로 둠), 중심이 없으면 분쇄 취소라 경고만 끕니다.
    /// 노출 → 경고 대기면 회수입니다: 꼬리가 솟아 뚫기 클립 역재생으로 칸 아래까지 내려가며 들어가고(완료 = 다 들어감 — 계약 "휩쓸기 전에 옛 꼬리를 거둠"),
    /// 그 순간 "꼬리 넣은 채" 상태를 거두며 보스가 회수 동작(<see cref="CombatUnitMotionKey.TailRetract"/>)을 재생합니다(설계 TB20·TB21, 계획 §8.7). 끝(Finished)이면 모두 끕니다.
    /// 휩쓸기 예약 여부는 국면 변경마다 맞춥니다.</item>
    /// <item>휩쓸기(75): 행동 시작이고 공격 출처입니다(설계 TB10·TB11, 계획 TP-17·TP-18). 사실 시점에 사건 범위를 보이고, 보스 클립 묶음에 휩쓸기 동작 줄
    /// (<see cref="CombatUnitMotionKey.TailSweep"/>)이 있으면 보스가 그 동작(꼬리 휘두르기)을 재생합니다. 맞는 순간(동작 첫 이벤트, 줄이 없으면 휩쓸기 시간 뒤)에
    /// 출처를 해제하고 범위 보이기를 끝내며 휩쓸기 큐·소리를 냅니다. 출처 완료라 첫 해제가 사건 완료이고, 그때 대상들의 피격과 밀림이 함께 시작합니다
    /// (Core 순서가 피해 → 밀림이라 지금 넉백 길 — 밀림 앞 피격). 꼬리 끝 지점(<c>TailBossVisual.sweepTipPoint</c>)이 있으면 해제를 대상마다
    /// 꼬리 끝이 그 대상의 각도를 지날 때 하고(<see cref="CombatTailSweepTrackPiece"/>, 설계 TB13), 휘두르기 끝에 남은 대상을 풀며 범위를 끕니다.
    /// 클립은 해제 뒤에도 끝까지 돌고 보스 자신의 사건은 클립 끝까지 기다립니다(Gate 규칙 1).
    /// 밀림 걸음은 뒤의 강제 이동 사건이 재생하고, 밀림 요약(77)은 사실만입니다(계약 "Play each step once").</item>
    /// <item>분쇄 피격(74)·휩쓸기 피격(76)·착지(71)·밀림 요약(77)은 사실만입니다. 피해는 앞의 체력 사건이, 착지 걸음은 뒤의 강제 이동 사건이 이미 보입니다.</item>
    /// </list>
    /// 낭떠러지(72)는 이 처리기가 아니라 사실 처리기(지형 갈래 <c>CombatTerrainChanges</c>)가 받습니다(계획 Tc.3).
    /// </remarks>
    internal sealed class CombatTailBossEventHandler : CombatEventHandler
    {
        private readonly ICombatTailBossField _field;
        private readonly CombatMomentCuePlayback _cues;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatUnitPresentationWindow _presentation;
        private readonly ICombatSourceLifetime _lifetime;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly Func<EntityId, IReadOnlyList<CellCoord>> _occupiedCells;
        private readonly CombatEventAudio _sound;
        private readonly CombatShatterCliffs _shatterCliffs;

        /// <param name="presentation">보스의 패턴 동작 줄을 찾고 상태 동작(꼬리 넣은 채 Idle·피격)을 켜고 끄는 유닛 표시 창구입니다(1장 보스 처리기와 같은 것, 계획 TP-19·TP-57).</param>
        /// <param name="lifetime">휩쓸기 출처를 맞는 순간(또는 대상마다 꼬리 끝이 지날 때) 해제하는 입구입니다(계획 TP-18·TP-19·TP-32).</param>
        /// <param name="occupiedCells">지금 보인 사실에서 유닛이 차지한 칸입니다(못 찾으면 null). 꼬리 끝 추적의 회전 중심을 잽니다(계획 TP-25).</param>
        /// <param name="shatterCliffs">분쇄 ↔ 낭떠러지(72) 짝입니다. 분쇄 조립의 타일 사라짐 순간에 그 낭떠러지를 미리 보입니다(설계 TB24, 계획 TP-60).</param>
        internal CombatTailBossEventHandler(ICombatTailBossField field, CombatMomentCuePlayback cues, CombatPieceRunPlayer pieces,
            CombatUnitPresentationWindow presentation, ICombatSourceLifetime lifetime, Func<FieldGridMapper> mapper,
            Func<EntityId, IReadOnlyList<CellCoord>> occupiedCells, CombatEventAudio sound, CombatShatterCliffs shatterCliffs)
        {
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _occupiedCells = occupiedCells ?? throw new ArgumentNullException(nameof(occupiedCells));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
            _shatterCliffs = shatterCliffs ?? throw new ArgumentNullException(nameof(shatterCliffs));
        }

        internal override void ApplyFacts(CombatEvent e)
        {
            FieldGridMapper mapper = _mapper();
            TailBossVisualData settings = _field.Settings;
            switch (e)
            {
                case CombatTerrainShatterWarningEvent warning:
                    _field.ShowWarning(warning.Center, warning.FireCells, mapper);
                    if (warning.Center is CellCoord center)
                    {
                        PlayAt(settings.WarningCues, center, mapper);
                        _sound.Play(CombatEventSounds.TailShatterWarning());
                    }
                    break;
                case CombatTailBossPatternStateEvent state:
                    ApplyState(state);
                    break;
                case CombatTailSweepEvent sweep:
                    // 범위만 사실 시점에 켭니다. 휩쓸기 큐·소리는 맞는 순간에 조립이 냅니다(설계 Q-TB13 A, 계획 TP-20).
                    _field.BeginSweep(sweep.Area, mapper);
                    break;
            }
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            switch (e)
            {
                case CombatTerrainShatterEvent shatter:
                    // 보스 클립을 빌리지 못하면(보스 표시 없음 등) 동작 없이 한 번 더 시작합니다 — 대여가 없어 실패하지 않습니다(회수와 같은 꼴, 묶음 끝 검토 L6).
                    return TryBeginShatter(shatter, withMotion: true, completed, version) || TryBeginShatter(shatter, withMotion: false, completed, version);
                case CombatTailSweepEvent sweep:
                    if (TryBeginSweep(sweep, completed, version))
                        return true;
                    // 시작하지 못하면(보스 표시 없음 등) 범위를 바로 끄고 큐·소리를 지금 냅니다(발구르기 ShowStompNow와 같은 꼴, 계획 TP-20).
                    ShowSweepImpactNow(sweep);
                    return false;
                case CombatTailBossPatternStateEvent state when IsExposure(state):
                    // 꼬리는 분쇄 사건 안에서 이미 솟았습니다(설계 TB16·TB17). 못 솟았으면(분쇄 연출을 못 함) 다 솟은 Idle로 바로 둡니다(계획 TP-42).
                    if (!_field.TryGetTailCell(out _) && _mapper() is FieldGridMapper exposed)
                        _field.ShowTail(state.Final.LockedCenter.Value, 1f, exposed);
                    return false;
                case CombatTailBossPatternStateEvent state when IsRetraction(state):
                    return TryBeginRetraction(state, completed, version);
                default:
                    return false;
            }
        }

        // 회수 = 솟아 뚫기 클립 역재생 + 칸 아래로 더 내려가기 → 꼬리 숨김 → 그 뒤 보스 꼬리 회수 동작(패턴 동작 줄 TailRetract)입니다
        // (설계 TB20·TB21, 2026-11-23 사용자 "_Exit 클립은 꼬리가 먼저 사라지고 나서 실행" — 계획 §8.7). 꼬리가 들어가는 동안 보스는 "꼬리 넣은 채" Idle 그대로이고,
        // 회수 동작이 시작하는 순간 그 상태를 거둬 동작이 끝나면 보통 Idle로 섞입니다(줄이 없으면 꼬리가 다 들어간 순간 거둠). 완료 = 꼬리가 다 들어간 순간이고
        // (계약 "휩쓸기 전에 옛 꼬리를 거둠"), 보스 클립은 기다리지 않아 그 뒤에도 끝까지 돌며 휩쓸기는 그 행동 실행이 끝날 때까지 기다립니다. 보이는 꼬리가 없으면 상태만 거둡니다.
        // 보스 클립을 빌리지 못하면(보스 표시 없음 등) 동작 없이 꼬리만 들어가고, 그것도 시작하지 못하면 꼬리를 바로 거둡니다.
        private bool TryBeginRetraction(CombatTailBossPatternStateEvent state, Action completed, int version)
        {
            EntityId boss = state.Final.BossId;
            if (!_field.TryGetTailCell(out _))
            {
                _presentation.SetStance(boss, CombatUnitStanceKey.None);
                return false;
            }
            // 둘째 시도는 대여가 없어 실패하지 않습니다(묶음 끝 검토 L7 — 그 뒤 폴백은 닿지 않아 걷음).
            return BeginRetraction(state, boss, withMotion: true, completed, version) || BeginRetraction(state, boss, withMotion: false, completed, version);
        }

        private bool BeginRetraction(CombatTailBossPatternStateEvent state, EntityId boss, bool withMotion, Action completed, int version)
        {
            TailBossVisualData settings = _field.Settings;
            var composition = CombatComposition.ForAction(CombatPieceCompletion.General);
            int sink = composition.Add(CombatTailMotionPiece.Sink(_field, settings.TailEmergeSeconds, settings.TailRetractDepth), CombatPieceStart.AtStart(),
                waits: true);
            // 꼬리가 다 들어간 순간(가라앉기 끝)에 상태를 거두고 보스 회수 동작을 시작합니다. 같은 순간이라 목록 차례대로 시작합니다.
            CombatPieceStart afterTail = CombatPieceStart.After(sink, CombatPieceSignal.End);
            composition.Add(new CombatInvokePiece(() => _presentation.SetStance(boss, CombatUnitStanceKey.None)), afterTail);
            if (withMotion)
            {
                int clip = PatternClip(composition, boss, CombatUnitMotionKey.TailRetract, out _, afterTail);
                if (clip >= 0)
                    composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.TailRetract),
                        CombatPieceStart.After(clip, CombatPieceSignal.ClipStart));
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = state;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 경고 → 노출이고 고정 중심이 남아 있으면 분쇄가 성공해 꼬리가 드러난 것입니다. 중심이 비면 분쇄 취소입니다(계약 표 3행).
        private static bool IsExposure(CombatTailBossPatternStateEvent state) =>
            state.Expected.Phase == TailBossPatternPhase.Warning && state.Final.Phase == TailBossPatternPhase.Exposed &&
            state.Final.LockedCenter.HasValue;

        // 노출 → 경고 대기는 회수입니다(취소된 노출에서 와도 같은 전이이고, 그때는 보이는 꼬리가 없어 가라앉을 것이 없습니다).
        private static bool IsRetraction(CombatTailBossPatternStateEvent state) =>
            state.Expected.Phase == TailBossPatternPhase.Exposed && state.Final.Phase == TailBossPatternPhase.AwaitWarning;

        private void ApplyState(CombatTailBossPatternStateEvent state)
        {
            TailBossPatternState final = state.Final;
            if (final.Phase == TailBossPatternPhase.Finished)
            {
                // 보스 사망·전투 끝·포기로 패턴이 끝났습니다. 경고·꼬리·범위와 "꼬리 넣은 채" 상태를 모두 거둡니다(계약 표 마지막 행).
                _field.ClearAll();
                _presentation.SetStance(final.BossId, CombatUnitStanceKey.None);
                return;
            }
            _field.SetPendingSweep(final.PendingSweep);
            if (state.Expected.Phase == TailBossPatternPhase.Warning && final.Phase == TailBossPatternPhase.Exposed &&
                !final.LockedCenter.HasValue)
                _field.ClearWarning();
        }

        // 지형 분쇄 = 보스 꼬리 찌르기 → 중앙 칸 이펙트 → 꼬리 모델 솟아 뚫기 → 대상 피격입니다(설계 TB16, 계획 TP-39~TP-41). 행동 실행 + 출처 완료(첫 해제)라
        // 맞는 순간의 해제가 사건 완료이고, 보스 클립·솟아 뚫기 클립은 그 뒤에도 끝까지 돕니다(휩쓸기와 같은 이유 — 행동 실행이 남아 있으면 뒤 사건이 막힘).
        // 시점 셋(이펙트·꼬리 나옴·맞는 순간)의 원본은 이 함수 하나입니다.
        // withMotion이 거짓이면 보스 꼬리 찌르기 없이(대여 없음) 같은 시점 규칙으로 이펙트가 분쇄 시작에 납니다(대여 실패 때의 둘째 시도, 묶음 끝 검토 L6).
        private bool TryBeginShatter(CombatTerrainShatterEvent shatter, bool withMotion, Action completed, int version)
        {
            TailBossVisualData settings = _field.Settings;
            var composition = CombatComposition.ForAction(
                CombatPieceCompletion.FromSource(shatter, shatter.BossId, CombatHitCompletion.FirstRelease));
            // 시작에 "꼬리 넣은 채" 상태를 켭니다(설계 TB21·Q-TB30 A). 꼬리 찌르기 동작이 위에 있어 보이지 않고, 동작이 끝나면 곧바로 그 Idle로 섞입니다.
            composition.Add(new CombatInvokePiece(() => _presentation.SetStance(shatter.BossId, CombatUnitStanceKey.TailExposed)), CombatPieceStart.AtStart());
            // 이펙트 = 보스 꼬리 찌르기의 첫 이벤트 + 그 줄 지연(애니메이션 → 이펙트 지연 창구, 설계 Q-TB27 A). 줄이 없으면 분쇄 시작입니다.
            CombatClipMotion motion = null;
            int clip = withMotion ? PatternClip(composition, shatter.BossId, CombatUnitMotionKey.TailShatter, out motion) : -1;
            CombatPieceStart effect = PatternMoment(clip, motion, 0f);
            CombatPieceStart attackSound = clip >= 0 ? CombatPieceStart.After(clip, CombatPieceSignal.ClipStart) : effect;
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.TailShatter), attackSound);
            composition.Add(new CombatInvokePiece(() => PlayShatterCues(shatter)), effect);
            FieldGridMapper mapper = _mapper();
            if (mapper == null)
            {
                // 꼬리를 놓을 수 없으면 이펙트 순간에 모두 맞고 경고를 끕니다(계획 TP-41). 타일은 지금처럼 낭떠러지 사건(72)에서 사라집니다.
                composition.Add(new CombatReleasePiece(() => _lifetime.ReleaseAll(shatter, version)), effect);
                composition.Add(CombatTailBossMarkPiece.ClearWarning(_field), effect);
            }
            else
            {
                // 중앙 칸 타일이 사라지는 순간 = 이펙트 + 설정 시간(분쇄 큐와 같은 기준, 설계 TB24·Q-TB35 A). 그 분쇄의 낭떠러지(72)를 지금 보이고, 72는 다시 바꾸지 않습니다.
                composition.Add(new CombatInvokePiece(() => _shatterCliffs.ShowFor(shatter)), Later(effect, settings.ShatterTileVanishSeconds));
                // 꼬리 나옴 = 이펙트 + 나옴 지연("이펙트가 끝날 때쯤"). 미리 만든 꼬리를 중앙 칸 첫 프레임에 두고 솟아 뚫기를 재생합니다(같은 순간, 목록 차례대로 시작).
                CombatPieceStart emerge = Later(effect, settings.TailEmergeDelaySeconds);
                composition.Add(new CombatInvokePiece(() =>
                {
                    _field.ShowTail(shatter.Center, 0f, mapper);
                    _sound.Play(CombatEventSounds.TailRise());
                }), emerge);
                composition.Add(CombatTailMotionPiece.Rise(_field, settings.TailEmergeSeconds), emerge);
                // 맞는 순간 = 꼬리 나옴 + 뚫는 시간. 중앙·불길 칸 대상이 함께 맞고(중앙 대상은 그 순간 날아감) 경고가 꺼집니다.
                CombatPieceStart hit = Later(emerge, settings.TailPierceHitSeconds);
                composition.Add(new CombatReleasePiece(() => _lifetime.ReleaseAll(shatter, version)), hit);
                composition.Add(CombatTailBossMarkPiece.ClearWarning(_field), hit);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = shatter;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 분쇄 조립의 이펙트 순간에 중앙 칸과 불길 칸 이펙트를 냅니다.
        private void PlayShatterCues(CombatTerrainShatterEvent shatter)
        {
            FieldGridMapper mapper = _mapper();
            TailBossVisualData settings = _field.Settings;
            if (mapper != null)
            {
                PlayAt(settings.ShatterCues, shatter.Center, mapper);
                PlayAtEach(settings.FireCues, shatter.FireCells, mapper);
            }
        }

        // 휩쓸기 = 꼬리 휘두르기입니다(설계 TB10, 계획 TP-18). 행동 실행 + 출처 완료(첫 해제)라 맞는 순간의 해제가 사건 완료이고, 그때 뒤따르는 피해·밀림 묶음이
        // 함께 시작합니다(행동 실행은 진행 중 사건을 막아서, 해제 뒤에도 도는 클립과 피해·밀림이 겹치려면 출처 완료여야 함 — 클립 공격과 같은 꼴).
        // 같은 순간에 범위 보이기를 끝내고 큐·소리를 냅니다. 보스 방향은 돌리지 않고 자세 채널도 빌리지 않습니다(계획 TP-21).
        // 꼬리 끝 지점이 있으면(설계 TB13·TB14, 계획 TP-30·TP-31) 해제 조각 대신 꼬리 끝 추적 조각이 휘두르기 시작부터 대상을 하나씩 풀고,
        // 휘두르기 끝에 남은 대상을 풀며 범위 보이기를 끝냅니다. 큐·소리는 두 길 모두 휘두르기 시작입니다(설계 Q-TB13 A).
        private bool TryBeginSweep(CombatTailSweepEvent sweep, Action completed, int version)
        {
            TailBossVisualData settings = _field.Settings;
            var composition = CombatComposition.ForAction(
                CombatPieceCompletion.FromSource(sweep, sweep.BossId, CombatHitCompletion.FirstRelease));
            int clip = PatternClip(composition, sweep.BossId, CombatUnitMotionKey.TailSweep, out CombatClipMotion motion);
            CombatPieceStart impact = PatternMoment(clip, motion, settings.SweepImpactSeconds);
            CombatTailSweepTrackPiece track = clip >= 0 ? TryCreateTrack(sweep, settings, version) : null;
            // 출처 완료 조립이라 항목은 기다리지 않습니다(완료는 Gate 정책 = 첫 해제, CombatComposition.Add 규칙).
            if (track != null)
            {
                composition.Add(track, impact);
                CombatPieceStart end = SweepEnd(clip, motion);
                composition.Add(new CombatInvokePiece(track.Finish), end);
                composition.Add(CombatTailBossMarkPiece.EndSweep(_field), end);
            }
            else
            {
                composition.Add(new CombatReleasePiece(() => _lifetime.ReleaseAll(sweep, version)), impact);
                composition.Add(CombatTailBossMarkPiece.EndSweep(_field), impact);
            }
            if (!settings.SweepCues.IsEmpty)
                composition.Add(new CombatInvokePiece(() => PlayAt(settings.SweepCues, sweep.Center, _mapper())), impact);
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.TailSweep), impact);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = sweep;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 보스 클립 묶음에 그 패턴 동작 줄이 있으면 보스 클립 채널을 빌려 그 동작을 재생하는 항목을 두고 그 번호를, 없으면 -1을 줍니다(분쇄·휩쓸기·회수 공통, 계획 TP-40).
        // 클립은 기다리지 않습니다 — 출처 완료라 해제가 사건 완료이고(회수는 꼬리가 다 들어간 순간이 완료), 클립은 실행 전체 종료만 늘립니다.
        // 시작 시점을 주지 않으면 실행 시작입니다(회수는 꼬리가 다 들어간 뒤).
        private int PatternClip(CombatComposition composition, EntityId boss, CombatUnitMotionKey key, out CombatClipMotion motion,
            CombatPieceStart? start = null)
        {
            if (!_presentation.TryGetMotionClip(boss, key, out motion))
                return -1;
            composition.Lease(boss, CombatPieceChannel.Clip);
            return composition.Add(new CombatClipPiece(boss, motion), start ?? CombatPieceStart.AtStart());
        }

        // 패턴 동작의 순간(분쇄 = 이펙트, 휩쓸기 = 휘두르기 시작)의 원본 한 곳입니다(설계 TB10·TB16, 계획 TP-17·TP-40). 동작 줄이 있으면 첫 이벤트(+ 그 줄 지연)가,
        // 없으면 실행 시작 + 정한 시간이 그 순간입니다.
        private static CombatPieceStart PatternMoment(int clip, CombatClipMotion motion, float fallbackSeconds)
        {
            if (clip < 0)
                return CombatPieceStart.AtStart(fallbackSeconds);
            CombatClipEventEntry moment = motion.Events[0];
            return CombatPieceStart.After(clip, CombatClipEventSignals.SignalOf(moment.EventId), moment.Delay);
        }

        // 앞 시점에서 초를 더한 시점입니다(같은 기준 항목·신호, 지연만 더함 — 계획 TP-39).
        private static CombatPieceStart Later(CombatPieceStart start, float seconds) =>
            start.Kind == CombatPieceStartKind.AtStart
                ? CombatPieceStart.AtStart(start.Delay + seconds)
                : CombatPieceStart.After(start.Item, start.Signal, start.Delay + seconds);

        // 휘두르기 끝의 원본 한 곳입니다(설계 TB13, 계획 TP-30). 동작 줄 이벤트 목록의 Event2 줄(+ 그 줄 지연)이고, 없으면 클립 끝입니다.
        private static CombatPieceStart SweepEnd(int clip, CombatClipMotion motion)
        {
            for (int i = 0; i < motion.Events.Count; i++)
            {
                CombatClipEventEntry entry = motion.Events[i];
                if (entry.EventId == CombatClipEventId.Event2)
                    return CombatPieceStart.After(clip, CombatClipEventSignals.SignalOf(entry.EventId), entry.Delay);
            }
            return CombatPieceStart.After(clip, CombatPieceSignal.End);
        }

        // 꼬리 끝 추적 조각입니다(설계 TB13·TB14, 계획 TP-25·TP-26·TP-29·TP-32). 꼬리 끝 지점 번호가 없거나(-1) 매퍼·대상이 없으면 null이라
        // 지금처럼 맞는 순간 모두 해제합니다. 추적 조각에는 Core가 확정한 접촉 칸의 중심을 넘겨 그 칸의 각도 범위를 구합니다.
        private CombatTailSweepTrackPiece TryCreateTrack(CombatTailSweepEvent sweep, TailBossVisualData settings, int version)
        {
            FieldGridMapper mapper = _mapper();
            if (settings.SweepTipPoint < 0 || mapper == null || sweep.Targets.Count == 0)
                return null;
            var targets = new (Vector2 Grid, EntityId Target)[sweep.Targets.Count];
            for (int i = 0; i < targets.Length; i++)
            {
                TailSweepTarget target = sweep.Targets[i];
                targets[i] = (CellMiddle(target.ContactCell), target.RecipientId);
            }
            return new CombatTailSweepTrackPiece(sweep.BossId, settings.SweepTipPoint, mapper, PivotOf(sweep), targets,
                target => _lifetime.Release(sweep, target, version));
        }

        // 회전 중심 = 보스 점유 칸 상자의 가운데(칸 단위, 설계 Q-TB15 A)입니다. 점유 칸은 지금 보인 사실에서 읽고(계획 TP-25),
        // 못 찾으면 Core 휩쓸기 중심 칸의 가운데입니다.
        private Vector2 PivotOf(CombatTailSweepEvent sweep)
        {
            IReadOnlyList<CellCoord> cells = _occupiedCells(sweep.BossId);
            if (cells == null || cells.Count == 0)
                return CellMiddle(sweep.Center);
            int minX = cells[0].X, maxX = cells[0].X, minY = cells[0].Y, maxY = cells[0].Y;
            for (int i = 1; i < cells.Count; i++)
            {
                if (cells[i].X < minX) minX = cells[i].X;
                if (cells[i].X > maxX) maxX = cells[i].X;
                if (cells[i].Y < minY) minY = cells[i].Y;
                if (cells[i].Y > maxY) maxY = cells[i].Y;
            }
            return new Vector2((minX + maxX + 1) * .5f, (minY + maxY + 1) * .5f);
        }

        // 칸 단위 좌표에서 칸 (x, y)의 가운데입니다(FieldGridMapper.WorldToGrid와 같은 공간).
        private static Vector2 CellMiddle(CellCoord cell) => new(cell.X + .5f, cell.Y + .5f);

        // 조립을 시작하지 못했을 때만 씁니다: 사건 범위를 끄고 휩쓸기 큐·소리를 지금 냅니다(계획 TP-20). 피해·밀림은 사건 차례대로 바로 이어집니다.
        private void ShowSweepImpactNow(CombatTailSweepEvent sweep)
        {
            _field.EndSweep();
            PlayAt(_field.Settings.SweepCues, sweep.Center, _mapper());
            _sound.Play(CombatEventSounds.TailSweep());
        }

        private void PlayAt(CombatEventCues cues, CellCoord cell, FieldGridMapper mapper)
        {
            if (cues.IsEmpty)
                return;
            _cues.PlayAccent(cues, CombatCuePoints.ForCell(_field.CellPose(cell, mapper)));
        }

        private void PlayAtEach(CombatEventCues cues, IReadOnlyList<CellCoord> cells, FieldGridMapper mapper)
        {
            if (cues.IsEmpty)
                return;
            for (int i = 0; i < cells.Count; i++)
                _cues.PlayAccent(cues, CombatCuePoints.ForCell(_field.CellPose(cells[i], mapper)));
        }
    }
}
