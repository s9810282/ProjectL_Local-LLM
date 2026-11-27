#if UNITY_EDITOR || DEVELOPMENT_BUILD
using CombatPlaybackProfile = global::ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support.CombatPlaybackProfile;
using CombatEventProfiler = global::ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support.CombatEventProfiler;
#endif
using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Text;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using UnityEngine;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback
{
    /// <summary>
    /// 사건 스냅샷을 표시 단위로 나눠 줍니다. 공통 수명(재생 세대·Mapper·취소·해제), 공개 진입점, 사건 하나 안의 순서 틀을 소유합니다.
    /// 재생기(공격·조각 실행·걸음·대기·반응)의 시작 조건·프레임 진행·완료·정리는 실행 목록(<see cref = "CombatPresentationPlayers"/>)이 맡고
    /// (연출 조립 설계 B11·B12), 형식별 표시 지식은 처리기 표(<see cref = "CombatEventHandlerTable"/>), 보인 사실은 <see cref = "CombatShownFacts"/>,
    /// 재생 강조는 <see cref = "CombatPlaybackHighlight"/>, 소리는 <see cref = "CombatEventAudio"/>, 이동 표시는 <see cref = "CombatMovementPresentation"/>이 맡습니다
    /// (Presenter 분리 설계 S1~S6). 공격 연출은 <see cref = "CombatAttackPlayback"/>, 걸음·회전은 유닛별 레인(<see cref = "CombatUnitMotionSet"/>)이 진행합니다
    /// (구조 리팩토링 설계 D10, 동시 처리 설계 C5).
    /// 결과 확인과 풀 반환은 호출자가 담당합니다. 재생 계약(<see cref = "ICombatEventPlayback"/>)과 같은 이름의 멤버를 갖지만 구현하지 않습니다(구조 개선 SV3).
    /// 공격 모드 대상 표시 계약(<see cref = "ICombatAttackModeTargets"/>)의 주인입니다(씬 표시 나누기 설계 DS2·P10).
    /// </summary>
    internal sealed class CombatSceneEventPresenter : ICombatAttackModeTargets
    {
        private static readonly Unity.Profiling.ProfilerMarker PresentEventMarker = new("Combat.Result.PresentEvent");
        // 유닛 표시 창구입니다(연출 조립 설계 B13). 재생 쪽의 자세·크기·걸음 배치·표시 회전·사망 유지는 모두 여기서 빌립니다.
        private readonly CombatUnitPresentationWindow _presentation;
        private readonly CombatEnemyPresentationPacing _pacing;
        // 아래 부품 필드는 처리기·이동 표시 조립에 씁니다(분리 계획 §1).
        // 수명(시작 조건·Tick·완료·정리)은 재생기 실행 목록(_players)만 다룹니다.
        // 밀림 걸음으로 바로 이어지는 피격 목록입니다(넉백 피격 연출, 임시). 결과 시작에 채우고 취소 때 비웁니다.
        private readonly CombatKnockbackLeadIns _knockbackLeadIns = new();
        // 죽음의 손 휩쓸기 대상의 피격을 밀리기 시작할 때 앞당겨 낼 목록입니다(2026-11-18). 결과 시작에 채우고 취소·결과 끝에 비웁니다.
        private readonly CombatSweepHits _sweepHits = new();
        // 1장 보스 음파·포효로 밀리는 대상의 피격 → 밀림 사이 기다림입니다(2026-11-21, 값 표의 밀림 지연). 결과 시작에 채우고 취소 때 비웁니다.
        private readonly CombatStage1PushHolds _stage1PushHolds;
        // 앞 사건(플랫폼 프레임·모래지옥 발동)이 이미 보인 이동의 공용 표지입니다(모래지옥 View 계획 TP-5). 결과 시작에 먼저 비우고 채우며, 취소·결과 끝에 비웁니다.
        private readonly CombatClaimedMoves _claimedMoves = new();
        // 이동 플랫폼 프레임에 속한 탑승자 이동입니다(기둥·플랫폼 View 설계 PP5). 그 이동은 프레임이 함께 옮기므로 걸음을 다시 재생하지 않습니다.
        private readonly CombatPlatformFrames _platformFrames;
        // 용암 분출이 날린 착지 걸음입니다(용암 분출 View 설계 LE4). 그 걸음은 이동 종류 Launched(높은 호)로 보입니다. 결과 시작에 채우고 취소·결과 끝에 비웁니다.
        private readonly CombatLaunchMoves _lavaLaunches = new();
        private readonly CombatLavaChainEventHandler _lavaChain;
        // 피격 시작 한 곳입니다. 휩쓸기 걸음 시작 때 앞당긴 피격도 여기서 냅니다.
        private readonly CombatHitStart _hits;
        // 꼬리 보스의 꼬리를 맞힌 공격의 모습입니다(꼬리 보스 View 계획 Td.1~Td.3). 결과 시작에 부위를 훑고 취소·결과 끝에 비웁니다.
        private readonly CombatTailHits _tailHits;
        // 분쇄 ↔ 낭떠러지(72) 짝과 보인 기록입니다. 분쇄 조립의 타일 사라짐 순간과 72의 사실 시점이 같이 씁니다(꼬리 보스 View 설계 TB24, 계획 TP-59).
        private readonly CombatShatterCliffs _shatterCliffs;
        // 유닛 HUD 일시 피드백입니다. 먼저 보인 체력을 재생 취소·결과 끝에 놓습니다.
        private readonly CombatUnitHudFeedback _hudFeedback;
        private readonly CombatAttackPlayback _attacks;
        private readonly CombatVolleyDamageNumbers _damageNumbers;
        private readonly CombatHitStatusPass _hitStatus = new();
        // 재생 중인 결과가 이동 취소인지입니다. 취소 결과의 체력 사건은 되돌린 회복·성장이라 피격으로 보이지 않습니다(이동 취소 확장 리뷰 발견 2).
        private bool _undoResult;
        private readonly CombatThornHeartHits _thornHeartHits;
        // 유닛별 걸음 레인입니다(동시 처리 설계 C5). 같은 순간에 밀린 여러 유닛이 함께 걸을 수 있습니다.
        private readonly CombatUnitMotionSet _motion;
        // 재생기 실행 목록입니다(연출 조립 설계 B12). 순서가 곧 겹침 규칙이라 Create의 자리로 고정합니다.
        private readonly CombatPresentationPlayers _players;
        // 간격·머묾 대기 칸의 역할 계약입니다(설계 B12 보완 1). 걸음·대기 재생기가 구현합니다.
        private readonly ICombatWaitSlot _waitSlot;
        // 재생 강조 층에 둔 칸입니다(Presenter 분리 설계 S4). 어떤 칸을 둘지는 포효·소환 처리기가 고릅니다.
        private readonly CombatPlaybackHighlight _highlight;
        private readonly CombatChapterSpawnEffects _spawnEffects;
        // 지금 보인 사실의 원본입니다(Presenter 분리 설계 S1). 걸음·공격 재생·소리도 여기서 읽습니다.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private readonly CombatEventProfiler _profiler;

#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal CombatPlaybackProfile ProfileOf(CombatEvent item) => _profiler.Of(item);

#endif
        private readonly CombatShownFacts _facts;
        private CombatStructureDamage _structureDamage;
        internal void BindStructureDamage(CombatStructureDamage damage) =>
            _structureDamage = damage ?? throw new ArgumentNullException(nameof(damage));
        internal ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Selection.ICombatInspectionFactsReader InspectionFacts => _facts;
        internal void BindInspectionRendered(Action rendered) => _facts.BindRendered(rendered);
        // 사건 효과음·배경음 호출입니다(Presenter 분리 설계 S5). 값과 호출 시점은 그대로이고 위치만 옮겼습니다.
        private readonly CombatEventAudio _sound;
        // 표시하는 사건 형식과 그 처리기입니다(Presenter 분리 설계 S3). 사건 하나 안의 순서는 PresentEvent 틀 하나가 정합니다.
        private readonly CombatEventHandlerTable _handlers;
        // 이동 표시입니다(Presenter 분리 설계 S6). 공개 진입점과 시작 조건은 여기 남고, 확인 뒤 넘깁니다.
        private readonly CombatMovementPresentation _movement;
        private readonly CombatPositionSwapPresentation _positionSwap;
        // 연출 이펙트 창구입니다(이펙트 설계 EF6, 필수). 재생 취소 때 회수·해제 때 닫는 일은 이 Presenter가 합니다(결정 Q-E4 A).
        private readonly CombatEffectWindow _effects;
        private readonly ThornBombAttachmentPresenter _thornBombs;
        // 부착물을 미리 붙일 피격 사건들입니다(부착 사건보다 먼저, 그 공격이 대상을 맞히는 순간). 결과 시작에 채우고 취소·결과 끝에 비웁니다.
        private readonly CombatThornBombAttachMoments _thornBombMoments = new();
        // 사실 사건의 순간 큐를 내는 곳입니다(이펙트 창구 확장 설계 EC7). 사건 소리 바로 뒤에 부르고, 큐 값은 연결 동안 보관합니다.
        private readonly CombatMomentCuePlayback _momentCues;
        private readonly CombatTraitFeedbackPlayback _feedback;
        // 이 결과에서 터질 유닛과 그 몸 유지입니다(자폭 깜빡임 설계 SD1·SD5). 결과 시작·취소·끝의 수명은 이 Presenter가 맞춥니다.
        private readonly CombatSelfDestructDeaths _selfDestruct;
        // 사건 52에서 사라지는 기둥 표시 대신 사건 53까지 세워 두는 모델 사본입니다(기둥 붕괴 연출, 2026-11-21 사용자).
        private readonly CombatPillarCollapseModels _pillarModels;
        // 플레이어 액티브 스킬 사건 51의 처리기입니다. 결과마다 그 결과의 스킬·강화 키를 읽어 둡니다(전투 스킬 View 설계 SK3·P7).
        private readonly CombatPlayerSkillEventHandler _playerSkill;
        private readonly CombatPreAttackPresentationStarts _preAttackStarts;
        private readonly CombatPreAttackPlayback _preAttackPlayback;
        // 전투 설치 때 미리 만들 몸 위 글자 프리팹을 고를 때만 씁니다(GC 끊김 설계 GH6). 글자 창구는 없을 수 있습니다.
        private readonly CombatCueSources _cueSources;
        private readonly CombatBodyTextWindow _bodyText;
        // 공격 모드 대상 유지 이펙트의 출처입니다. 공격 조준이 입력 피드백 묶음의 계약(ICombatAttackModeTargets)으로 이 Presenter에 바로 넘깁니다(이펙트 끝 규칙 계획 TP-E16, 씬 표시 나누기 설계 DS2).
        private readonly CombatAttackModeEffectSource _attackModeTargets;
        private FieldGridMapper _mapper;
        // 순차 재생기가 붙을 때 받는 후속 정리 질문입니다(유닛 행동 계획 TP-13). 공격 반응 행동(대신 맞기)의 돌아오기가 읽습니다(TS-f4에서 연결).
        private ICombatSourceSettlement _settlement;
        // 재생 세대입니다. 이 Presenter와 하위 재생 부품(공격·걸음) 범위에서는 이 값 하나만 원본이며 부품은 읽기만 합니다(D10).
        // 사건 재생 조정(CombatSceneEventPlayback)의 실패 정리 버전과는 범위가 다른 별도 카운터입니다.
        // Unity 표시 중 재진입한 취소/해제가 이전 사건의 완료 콜백을 되살리지 않도록 한다.
        private int _presentationVersion;
        /// <summary>
        /// 몸 위 글자 창구(bodyText)·특성 상태 근거(feedbackEvidence)를 뺀 의존은 필수입니다(View 3라운드 W9-3, 결정 Q-V27 A). 그 둘은 없으면 null입니다.
        /// 운영 표시와 특성 확인 표시 모두 사건 재생 Factory(<c>CombatEventPlaybackFactory</c>)가 설정 표·필드 표시로 묶음을 만들어 전부 넘깁니다.
        /// </summary>
        /// <param name = "values">연출 값 묶음입니다. 값 검사는 묶음 생성자가 합니다.</param>
        /// <param name = "audio">효과음·배경음 서비스입니다.</param>
        /// <param name = "sounds">사건 소리의 프리셋 번호를 답합니다(표시 표의 것, View 3라운드 W9-2).</param>
        /// <param name = "cueSources">사실 사건의 순간 큐 값을 답합니다(표시 표의 것, 이펙트 창구 확장 계획 P9).</param>
        /// <param name = "camera">맵 카메라 창구입니다. 표시 Factory가 맵 프랍과 함께 넘깁니다(카메라 연출 조각 설계 K1). 조각 실행이 줌을 빌립니다.</param>
        /// <param name = "effects">연출 이펙트 창구입니다(이펙트 설계 EF6). 클립 공격·투사체 접촉·피격 이펙트가 함께 씁니다.</param>
        /// <param name = "projectileRoot">투사체를 둘 부모입니다(필드 칸 루트).</param>
        /// <param name = "ports">필드 표시 창구 묶음입니다(오브젝트·토네이도·지형 바뀜·재생 강조).</param>
        internal CombatSceneEventPresenter(FieldUnitPresenter units, CombatEventPresentationValues values, IAudioSystemService audio, CombatSoundPresets sounds, CombatCueSources cueSources, CombatCameraWindow camera, CombatEffectWindow effects, Transform projectileRoot, CombatFieldEventPorts ports, ThornBombAttachmentPresenter thornBombs, CombatBodyTextWindow bodyText = null, CombatTraitStateEvidenceRegistry feedbackEvidence = null, Action<CombatTurnEvent> showEnemyTurnStart = null)
        {
            if (units == null)
                throw new ArgumentNullException(nameof(units));
            if (values == null)
                throw new ArgumentNullException(nameof(values));
            if (camera == null)
                throw new ArgumentNullException(nameof(camera));
            if (projectileRoot == null)
                throw new ArgumentNullException(nameof(projectileRoot));
            if (ports == null)
                throw new ArgumentNullException(nameof(ports));
            _presentation = units.Presentation;
            _hudFeedback = units.HudFeedback;
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _cueSources = cueSources ?? throw new ArgumentNullException(nameof(cueSources));
            _bodyText = bodyText;
            _pacing = new CombatEnemyPresentationPacing(values.EnemyActionGapSeconds, values.EnemyTurnGapSeconds);
            _highlight = new CombatPlaybackHighlight(ports.PresentHighlight);
            // 챕터별 소환 이펙트는 소환·증원·진입 적 등장이 함께 씁니다. 이번 전투 줄은 표시 설치 때 고릅니다(BindChapter).
            _spawnEffects = new CombatChapterSpawnEffects(values.AbilityMotion.ChapterSpawnEffects, values.AbilityMotion.SummonRiseSeconds, effects, audio);
            Func<int> generation = () => _presentationVersion;
            Func<FieldGridMapper> mapper = () => _mapper;
            // 오래 보이는 이펙트(상태 유지·특성 상시)는 보인 사실을 그릴 때마다 맞춥니다(이펙트 끝 규칙 설계 EL4). 출처마다 클래스 하나입니다(계획 TP-E23).
            _thornBombs = thornBombs ?? throw new ArgumentNullException(nameof(thornBombs));
            _sound = new CombatEventAudio(audio, sounds, FindCharacter);
            _attackModeTargets = new CombatAttackModeEffectSource(cueSources.Traits, _sound.PlayKillMark);
            var persistent = new CombatPersistentEffects(effects, new ICombatPersistentEffectSource[]
            {
                new CombatStatusEffectSource(cueSources.UnitStatuses),
                new CombatOwnedTraitEffectSource(cueSources.Traits),
                _attackModeTargets,
            });
            _facts = new CombatShownFacts(units, mapper, persistent);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _profiler = new(_facts.FindCharacter);
#endif
            effects.BindBodyCategories(id => _facts.FindCharacter(id)?.Stats.Category.Key);
            // 투사체 접촉 이펙트도 같은 창구로 냅니다. 회수는 이 Presenter의 취소·해제가 합니다(투사체 접촉 이펙트 설계 IE5).
            _attacks = new CombatAttackPlayback(projectileRoot, generation, _facts.TryGetBody, effects, _sound.PathAudioFor,
                (CombatAttackShape shape, EntityId target, out CombatBody body) => _tailHits.TryGetShotBody(shape, target, out body),
                _hitStatus.Passes);
            // 걸음 접촉 원본의 몸은 오브젝트 표시에서 조회합니다(이동 접촉 설계 M2).
            // 이동자 몸은 사실 그리기와 같은 배치 규칙을 쓰므로 유닛 표시가 줍니다(이동 접촉 설계 M2).
            // 걸음 모양 표는 값 묶음에서 한 번 만듭니다. 걸음 시간·높이·접촉 시점은 레인이 이 표에서 고른 모양에 묻습니다(걸음 모양 설계 ST2).
            _motion = new CombatUnitMotionSet(_presentation, units.BodyOf, CombatStepStyles.From(values), values.MovementTurnSeconds, generation, _facts.ShowCharacter, _sound.PlayMovement, ports.ObjectBody, values.LeapMotion);
            // 재생기를 이름으로 아는 곳은 이 조립 하나입니다(설계 B12). 그 밖의 멤버는 실행 목록과 역할 계약만 씁니다.
            var attackPlayer = new CombatAttackPlayer(_attacks);
            var stepPlayer = new CombatStepPlayer(_motion, PresentEvent, generation, mapper);
            // 조각 실행 집합입니다(조각·조립 설계 BP5). 포효·소환·피격·사망 처리기가 조립을 넘깁니다(설계 BP7, 피격·사망 반응은 피격 구조 정리 설계 HC1).
            var piecePlayer = new CombatPieceRunPlayer(_presentation, camera, attackPlayer, _attacks, generation, mapper);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            piecePlayer.Profiler = _profiler;
            _attacks.Profiler = _profiler;
#endif
            // 사실 사건의 순간 큐는 같은 조각 실행 집합에 곁들임 실행으로 넘깁니다(이펙트 창구 확장 설계 EC6).
            _momentCues = new CombatMomentCuePlayback(cueSources, piecePlayer, _facts, effects, camera, mapper, generation, _hudFeedback);
            _players = CombatPresentationPlayers.Create(attack: attackPlayer, pieces: piecePlayer, step: stepPlayer, bodyText: bodyText, appearance: new CombatFieldAppearancePlayer(ports.TickAppearance, ports.AppearancePlaying, ports.AppearanceBlocksStart, ports.CancelAppearance));
            _waitSlot = stepPlayer;
            // 조립은 이 생성자 안에서 합니다(설계 S8, 결정 Q-S3 A). 처리기는 원본(보인 사실·세대·Mapper)을 참조로 쓰고 사본을 갖지 않습니다.
            // 발동한 오브젝트 원본 표시는 사건 시점에 숨기고(이동 접촉 설계 M6), 결과 끝 Refresh가 최종 사실로 다시 맞춥니다.
            // 무너진 약한 지반은 사건 시점에 칸을 낭떠러지로 바꿉니다(약한 지반 설계 WG6). 배치는 이 Presenter의 Mapper를 씁니다.
            Func<CellCoord, Action> bindSurfaceOccupants = _facts.BindSurfaceOccupants;
            Action<StaticTerrainFact, StaticTerrainFact> showTerrainChange =
                (before, after) => ports.ShowTerrainChange(before, after, _mapper, bindSurfaceOccupants);
            // 특성 흔적(땅 다지기·먼지 연막)도 사건 시점에 놓거나 지웁니다(특성 시스템 View 설계 TS7). 배치는 이 Presenter의 Mapper를 씁니다.
            Action<TraitTrailFact> showTrail = trail => ports.ShowTrail(trail, _mapper);
            // 꼬리 보스 분쇄가 일반 칸에 만든 새 낭떠러지도 사건 시점에 보입니다(꼬리 보스 View 계획 Tc.3).
            Action<StaticTerrainFact> showTerrainAdded = after => ports.ShowTerrainAdded(after, _mapper);
            _shatterCliffs = new CombatShatterCliffs(showTerrainAdded, showTerrainChange);
            // 특성 발동 연출 줄 보관 하나를 특성 처리기와 대신 맞기 앞 항목이 같이 씁니다(묶음 끝 검토 M2).
            var activationRows = new CombatActivationRows(cueSources);
            // 터질 유닛은 결과 안의 자폭 발동으로만 정하고, 깜빡임 값은 그 발동 줄에서 읽습니다(자폭 깜빡임 설계 SD1·SD2).
            _selfDestruct = new CombatSelfDestructDeaths(activationRows);
            _pillarModels = new CombatPillarCollapseModels(units.CreateModelCopy);
            _preAttackStarts = new CombatPreAttackPresentationStarts(
                id => _presentation.TryGetAttackClip(id, null, out var clip, out _) ? clip : null, generation); // WithLead 앞당김은 일반 공격만(특수 공격 동작 설계 SA3)
            _feedback = new CombatTraitFeedbackPlayback(activationRows, _momentCues, piecePlayer, bodyText, _facts, mapper, generation, feedbackEvidence, persistent);
            _positionSwap = new CombatPositionSwapPresentation(activationRows, piecePlayer, _facts, _feedback, generation);
            _platformFrames = new CombatPlatformFrames(_claimedMoves);
            _movement = new CombatMovementPresentation(_motion, _pacing, _highlight, _waitSlot, _facts, _presentation, mapper, _positionSwap, _claimedMoves, _lavaLaunches);
            // 대신 맞는 수호자의 행동은 그 줄로 찾고, 뛰기 높이는 걸음 모양 설정, 돌아오기는 순차 재생기의 후속 정리 질문(붙은 뒤 읽음)을 씁니다(유닛 행동 계획 TP-13·TP-21·TP-22).
            var guards = new CombatGuardLead(activationRows, _facts, _presentation, effects, camera, mapper, values.StepLook.HopHeight, () => _settlement, _feedback);
            // 공격 모양 하나의 연출 시작은 공격 처리기와 특성 처리기(추가 공격)가 함께 씁니다(특성 발동 연출 계획 Td.2).
            var structureFeedback = new CombatStructureHitFeedback(_facts.StandingBodyOf, _momentCues.PlayStructureHit, _momentCues.PlayStructureDestroyed,
                (world, amount) => (_structureDamage ?? throw new InvalidOperationException("Structure 숫자 창구가 연결되지 않았습니다.")).Show(world, amount));
            _damageNumbers = new CombatVolleyDamageNumbers(units.HudFeedback, structureFeedback, _attacks.HitSourceOf, generation);
            _thornHeartHits = new CombatThornHeartHits(units.HudFeedback, _sound);
            // 피격 시작은 연발 앞 탄의 접촉 피격도 내므로 공격 시작보다 먼저 만듭니다(2026-11-11 아킴보 피격 연출, 피격 구조 정리 설계 HC2).
            _stage1PushHolds = new CombatStage1PushHolds(ports.Stage1Boss);
            _tailHits = new CombatTailHits(ports.TailBoss, _momentCues, mapper);
            var hits = new CombatHitStart(_presentation, mapper, _facts, _sound, piecePlayer, generation, camera, effects, _knockbackLeadIns, _sweepHits,
                _stage1PushHolds, _tailHits, _hitStatus);
            _hits = hits;
            var characters = new CombatCharacterEventHandler(_damageNumbers, _thornHeartHits, _presentation,
                mapper, _facts, _sound, piecePlayer, generation, camera, effects, values.FallMotion, ports.Tornado, _attacks.IsAttackHit, hits,
                _selfDestruct, values.PillarCrushCues);
            var contactHits = new CombatVolleyContactHits(_damageNumbers, hits.TryBeginContact, structureFeedback.ShowContactHit, generation);
            var attackStart = new CombatAttackStart(_attacks, mapper, _sound, piecePlayer, _presentation, effects, camera, _facts, guards, _damageNumbers, contactHits);
            var traits = new CombatTraitEventHandler(attackStart, _facts, piecePlayer, values.StepLook.HopHeight, _feedback, _selfDestruct, _sound, _positionSwap);
            // 스킬 사건 51도 공격 시작 하나로 시작합니다. 공격 연출 값은 스킬 외형 표(연출 큐 값 묶음이 들고 있음)에서 고릅니다(전투 스킬 View 계획 TP-14).
            _playerSkill = new CombatPlayerSkillEventHandler(attackStart, cueSources, _facts);
            _preAttackPlayback = new CombatPreAttackPlayback(attackStart, piecePlayer, _attacks, generation, id =>
            {
                CharacterCombatFacts character = _facts.FindCharacter(id);
                return character != null && !character.Health.IsDead && character.Area == CharacterRuntimeArea.Field && _presentation.HasTarget(id);
            }, traits.MayUseUnitAction);
            // 앞당김은 예약을 바로 시작시켜 보고 실제로 시작했을 때만 선행 사건을 붙잡습니다(묶음 끝 검토 M2).
            _preAttackStarts.BindReceiver(_preAttackPlayback.Reserve, lead =>
            {
                _preAttackPlayback.Flush();
                return _preAttackPlayback.HasStarted(lead);
            });
            _lavaChain = new CombatLavaChainEventHandler(ports.LavaChain, piecePlayer, mapper, _facts.TryGetBody);
            _handlers = CombatEventHandlerTable.Create(attack: new CombatAttackEventHandler(attackStart, _preAttackPlayback), roar: new CombatRoarEventHandler(piecePlayer, attackStart, _facts, _highlight, camera, values.CameraMotion), summon: new CombatSummonEventHandler(_facts, piecePlayer, values.AbilityMotion, mapper, _highlight, _spawnEffects),
            character: characters,
            soul: new CombatSoulEventHandler(_facts, ports.Souls, mapper, piecePlayer),
            turn: new CombatTurnEventHandler(showEnemyTurnStart), facts: new CombatFactEventHandler(_facts, ports.HideObject, showTerrainChange, showTrail, _shatterCliffs.Show, hits.CutPrevious), pull: new CombatPullEventHandler(_motion, _facts, mapper),
            // 특성 발동 큐는 순간 큐와 같은 곁들임 실행 길로 냅니다(특성 발동 연출 설계 TA3). 큐 값은 순간 큐 내는 곳이 연결 동안 보관합니다.
            // 추가 공격 시작 발동은 줄이 있든 없든 공격 시작으로 다시 칩니다(설계 TA6, 특성 시스템 View 결정 Q-TS1 A).
            // 줄의 유닛 행동은 같은 조각 실행 집합에 유닛 실행으로 엽니다(유닛 행동 설계 AA7, 뛰기 높이는 걸음 모양 설정 — 계획 TP-21).
            // 줄 고르기(방향 포함)·큐·몸 글자는 발동 피드백이 맡습니다(이펙트 끝 규칙 계획 TP-E28, Ee.2).
            trait: traits,
            structure: new CombatStructureEventHandler(structureFeedback, _facts.ApplyStructure, _damageNumbers.IsSplit, _pillarModels.HoldIfFalling),
                tornado: new CombatTornadoEventHandler(ports.Tornado, piecePlayer, mapper, _sound),
                rockfall: new CombatRockfallEventHandler(ports.Rockfall, _momentCues, piecePlayer, effects, camera, _facts, mapper, _sound),
                // 메테오는 경고·불길을 사실 시점에 맞추고, 충돌마다 운석 하나를 떨어뜨립니다(메테오 View 설계 MT3).
                meteor: new CombatMeteorEventHandler(ports.Meteor, _momentCues, piecePlayer, effects, camera, mapper, _sound),
                // 용암 분출은 십자마다 가운데 칸 → 주변 4칸 순서로 터지고, 대상은 서 있던 칸이 터질 때 날아갑니다(용암 분출 View 설계 LE5·LE10). 날아가는 움직임은 착지 걸음이 맡습니다.
                lavaEruption: new CombatLavaEruptionEventHandler(ports.LavaEruption, _momentCues, piecePlayer, effects, camera, _facts, mapper, _sound),
                haboob: new CombatHaboobEventHandler(ports.Haboob, piecePlayer, mapper, _sound),
                reinforcement: new CombatReinforcementEventHandler(_facts, piecePlayer, values.AbilityMotion, mapper, _highlight, _spawnEffects),
                playerSkill: _playerSkill,
                // 폭발 연출은 특성 발동 줄 보관에서 가시 폭탄 폭발 줄을 찾아 순간 큐로 냅니다(가시 폭탄 Phase 4 D3).
                thornBomb: new CombatThornBombEventHandler(_thornBombs, activationRows, _momentCues, mapper),
                // 이동 플랫폼 프레임은 플랫폼 몸과 프레임 탑승자를 함께 옮깁니다(기둥·플랫폼 View 설계 PP5).
                platform: new CombatPlatformEventHandler(ports.Platform, _platformFrames, _facts, piecePlayer, mapper, generation),
                // 기둥 파괴는 세워 둔 모델 사본을 낙하 방향으로 쓰러지게 돌려 붕괴 클립을 재생하고, 땅에 닿는 시각에 깔림 사망·잔해가 이어지고, 지형 바뀜은 사건 시점에 보입니다
                // (기둥·플랫폼 View 설계 PP3, 2026-11-21 사용자). 클립이 없으면 옛 이펙트 대기입니다.
                pillar: new CombatPillarEventHandler(piecePlayer, effects, mapper, values.PillarBreakEffect, values.PillarBreakMaxSeconds,
                    ports.ShowPillarTerrain, _pillarModels, values.PillarCollapseClip, values.PillarCollapseImpactSeconds,
                    _momentCues, values.PillarImpactCues, values.PillarDebrisSwapSeconds, ports.ShowPillarDebris, ports.RevealPillarDebris, _sound),
                // 1장 보스 패턴은 예고·정산에 경고를 켜고 끄고, 충격은 옛 포효처럼 보스 범위 공격으로, 잔해는 사건 시점에 보입니다(1장 보스 패턴 View 설계 SW4).
                stage1Boss: new CombatStage1BossEventHandler(ports.Stage1Boss, ports.Rockfall, _momentCues, piecePlayer, attackStart, _facts, camera,
                    effects, values.CameraMotion, mapper, _sound, _presentation),
                // 백염은 진영 끝에 획득·2칸 이동·쓸기를 보이고, 쓸린 대상의 화상 아이콘은 불꽃이 닿는 순간에 나옵니다(백염 View 설계 WF4).
                whiteFlame: new CombatWhiteFlameEventHandler(ports.WhiteFlame, _momentCues, piecePlayer, effects, camera, _facts, mapper, _sound),
                lavaChain: _lavaChain,
                // 모래지옥은 참가자를 입구에서 가라앉혀 출구에서 올리고, 뒤따르는 Moved는 사실만 맞춥니다(모래지옥 View 설계 QS3·QS5).
                quicksand: new CombatQuicksandEventHandler(values.Quicksand, _facts, _presentation, piecePlayer, mapper, _sound, effects, camera),
                // 분기공은 대상마다 분출 큐를 내고 피격까지 시간만큼 그 대상의 체력 사건을 늦춥니다(분기공 View 설계 FM3).
                fumarole: new CombatFumaroleEventHandler(values.Fumarole, _facts, _presentation, piecePlayer, mapper, _sound, effects, camera),
                // 꼬리 보스는 경고·분쇄·꼬리 솟기·가라앉기를 사건 순간에 맞추고, 휩쓸기는 보스 휩쓸기 동작의 첫 이벤트에 출처를 해제합니다(꼬리 보스 View 설계 TB3·TB10).
                tailBoss: new CombatTailBossEventHandler(ports.TailBoss, _momentCues, piecePlayer, _presentation, _attacks, mapper, _facts.OccupiedCellsOf, _sound,
                    _shatterCliffs));
        }

        public void BeginPresentation(CombatResult result)
        {
            RequireBound();
            if (!_preAttackPlayback.IsComplete)
                throw new InvalidOperationException("이전 결과의 조기 공격 예약이 아직 끝나지 않았습니다.");
            RequireStart(CombatStartQuery.Result());
            _undoResult = result.CommandKind == CombatCommandKind.UndoMove;
            _preAttackPlayback.Begin(result);
            _preAttackStarts.Begin(result);
            _facts.ForgetPullArrivals();
            _facts.ForgetFalls();
            _selfDestruct.Begin(result);
            _momentCues.BeginItemText(result);
            _playerSkill.Begin(result);
            _sound.BeginResult(result);
            _knockbackLeadIns.Begin(result);
            _stage1PushHolds.Begin(result);
            _sweepHits.Begin(result);
            _tailHits.Begin(result);
            _shatterCliffs.Begin(result);
            // 이미 보인 이동 표지는 먼저 비우고 플랫폼 프레임·모래지옥 발동이 채웁니다(모래지옥 View 계획 TP-5).
            _claimedMoves.Clear();
            _platformFrames.Begin(result);
            CombatQuicksandActivations.Claim(result, _claimedMoves);
            _lavaLaunches.Begin(result);
            _lavaChain.Begin(result);
            _thornBombMoments.Begin(result);
            _pillarModels.Begin(result);
            var placements = CombatPlacementBatchPlan.Build(result);
            _positionSwap.Prepare(placements);
            _movement.PreparePlacements(placements);
            _feedback.Begin(result);
            _hitStatus.Begin(result, _feedback);
            _players.BeginResult(result);
            _damageNumbers.Begin(result);
            _thornHeartHits.Begin(result);
            _pacing.BeginResult(result);
        }

        public bool IsPresentationComplete => _players.IsComplete && _preAttackPlayback.IsComplete && !_hudFeedback.IsHoldingVictoryItemText;
        // 최초 외형 생성은 결과보다 먼저 시작될 수 있습니다. 결과 수락과 사건/최종 사실 완료는 같은 재생기의 서로 다른 질의입니다.
        internal bool CanBeginResult => _preAttackPlayback.IsComplete && _players.FindBlock(CombatStartQuery.Result()) == CombatStartBlock.None;

        public bool CanBeginPresentationEvent(CombatEvent item, EntityId? scheduledSubject) =>
            _players.FindBlock(CombatStartQuery.Start(item, scheduledSubject)) == CombatStartBlock.None;

        /// <summary>결과 동안 남는 공격 출처 신호의 읽기입니다(행동 단위 연출 순서 계획 TP-5). 원본은 공격 재생의 Gate입니다.</summary>
        internal ICombatSourceSignals Signals => _attacks.Signals;

        /// <summary>그 사건이 활성 출처 공격자의 상태 표시이고 대상 접촉 뒤인지입니다(재생 계약 <see cref="ICombatEventPlayback.CanShowAttackerStatus"/>, 원본은 Gate).</summary>
        internal bool CanShowAttackerStatus(CombatEvent item) => _attacks.IsAttackerStatusReady(item);

        /// <summary>
        /// 사건의 앞 부분 항목을 지금 냅니다(재생 계약 <see cref="ICombatEventPlayback.ShowEarlyPart"/>, 행동 단위 연출 순서 계획 TP-20). 1단계는 반사의 앞 부분 하나입니다.
        /// 언제 낼지는 순서 원본이 정하고, 여기서는 그릴 부품을 고르기만 합니다.
        /// </summary>
        internal void ShowEarlyPart(CombatEvent item, CombatEventPart part)
        {
            RequireBound();
            if (item == null) throw new ArgumentNullException(nameof(item));
            switch (part)
            {
                case CombatEventPart.ReflectionPreview:
                    _thornHeartHits.ShowPreview(item);
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(part), part, "[CombatSceneEventPresenter] 앞 부분으로 낼 수 없는 부분입니다.");
            }
        }

#if UNITY_EDITOR
        /// <summary>에디터 추적 기록용: <see cref="CanBeginPresentationEvent"/>가 거짓일 때 막는 첫 이유 이름입니다. 막지 않으면 null입니다.</summary>
        internal string DescribeStartBlock(CombatEvent item, EntityId? scheduledSubject)
        {
            CombatStartBlock block = _players.FindBlock(CombatStartQuery.Start(item, scheduledSubject));
            return block == CombatStartBlock.None ? null : block.ToString();
        }
#endif

        // 순차 재생기의 앞지르기 질문입니다(재생 계약 ICombatEventPlayback). 답은 피격 상태 통과 규칙 하나입니다 — 피격 실행의 막기 판정과 같은 인스턴스.
        internal bool IsOvertakable(CombatEvent started) => _hitStatus.IsOvertakable(started);

        internal bool CanOvertake(CombatEvent started, CombatEvent later) => _hitStatus.CanOvertake(started, later);
        /// <summary>
        /// 순차 재생기의 후속 정리 질문을 받아 둡니다(유닛 행동 계획 TP-13). 재생기가 붙을 때 재생 조정을 거쳐 옵니다. 대신 맞은 수호자의 돌아오기가 읽습니다.
        /// </summary>
        internal void BindSettlement(ICombatSourceSettlement settlement) => _settlement = settlement ?? throw new ArgumentNullException(nameof(settlement));
        /// <summary>소환·증원·진입 적 등장이 함께 쓰는 이번 전투 챕터의 소환 이펙트입니다. 진입 등장 조립이 받습니다.</summary>
        internal CombatChapterSpawnEffects SpawnEffects => _spawnEffects;

        /// <summary>이번 전투 챕터(맵 키)의 소환 이펙트 줄을 고릅니다. 표시 설치 때 부릅니다. 줄이 없으면 이펙트 없이 등장합니다.</summary>
        internal void BindChapter(int mapKey, IReadOnlyList<StageGimmickSpec> gimmicks)
        {
            _spawnEffects.BindChapter(mapKey);
            _sound.BindStage(mapKey, gimmicks);
        }

        /// <summary>Field.Build가 성공한 뒤 현재 Mapper만 연결합니다. 생성 시에는 연결하지 않습니다.</summary>
        internal void Bind(FieldGridMapper mapper)
        {
            if (mapper == null)
                throw new ArgumentNullException(nameof(mapper));
            Clear();
            _mapper = mapper;
        }

        /// <summary>
        /// 전투 설치 때 한 번, 처음 쓸 때 만들던 투사체와 몸 위 글자를 미리 만듭니다(GC 끊김 설계 GH6, 계획 TP-6).
        /// 투사체는 이 키들의 공격 연출 값마다 한 발, 글자는 특성 발동 줄이 쓰는 프리팹마다 글자 창구가 정한 수입니다.
        /// 스킬 외형의 공격 표시 투사체는 넣지 않습니다(설계 GH6 "넣지 않는 것" — 특성 추가 공격은 유닛 자신의 공격 표시라 이미 들어감). 실패하면 그대로 던집니다(계획 TP-7).
        /// </summary>
        /// <param name="characterKeys">미리 만들 캐릭터 키입니다. 어떤 캐릭터를 셀지는 부르는 쪽(설치)이 정합니다.</param>
        /// <param name="thornBombAttachments">미리 만들 가시 폭탄 부착물 수입니다(가시 폭탄 View 인계 D6). 몇 개인지는 부르는 쪽이 정합니다.</param>
        internal void Prewarm(IReadOnlyCollection<EntityKey> characterKeys, int thornBombAttachments)
        {
            if (characterKeys == null)
                throw new ArgumentNullException(nameof(characterKeys));
            foreach (EntityKey key in characterKeys)
            {
                var attack = _presentation.AttackSettingsOf(key);
                if (attack != null)
                    _attacks.Prewarm(attack);
            }
            _bodyText?.Prewarm(_cueSources.BodyTextPrefabs(_bodyText.DefaultPrefab));
            _thornBombs.Prewarm(thornBombAttachments);
        }

        internal void Refresh(IReadOnlyList<CharacterData> characters, IReadOnlyList<StructureCombatFacts> structures, ThornBombStateSet thornBombs) =>
            Refresh((characters ?? throw new ArgumentNullException(nameof(characters))).Select(c => c.ToFacts()).ToArray(), structures, thornBombs);
        /// <summary>Buffer를 바꾸지 않고 표시용 사실 목록을 동기화합니다.</summary>
        /// <param name="thornBombs">최종 활성 폭탄이다. 부착물을 이 목록과 맞추므로 비우려면 Empty를 명시한다.</param>
        internal void Refresh(IReadOnlyList<CharacterCombatFacts> characters, IReadOnlyList<StructureCombatFacts> structures,
            ThornBombStateSet thornBombs)
        {
            if (thornBombs == null) throw new ArgumentNullException(nameof(thornBombs));
            RequireBound();
            if (_players.BlocksFinalFacts || !_preAttackPlayback.IsComplete)
                throw new InvalidOperationException("[CombatSceneEventPresenter] 공격 완료 전에 최종 사실을 표시할 수 없습니다.");
            // 재생 강조는 결과 하나 안에서만 보입니다. 최종 사실을 그릴 때 지웁니다.
            _highlight.Clear();
            // 결과가 끝났으므로 터질 유닛 목록을 비우고, 자폭 발동이 오지 않아 남은 몸 유지가 있으면 최종 사실을 그리기 전에 놓습니다(계획 TP-7).
            _selfDestruct.Clear();
            // 결과 끝에는 쓰지 않은 사본을 지우고, 바깥에서 지워진 붕괴는 취소로 마칩니다(숨긴 잔해를 드러냄). 무너지는 중인 사본은 잔해로 바꾸는 시각에 스스로 사라집니다.
            _pillarModels.EndResult();
            _playerSkill.Clear();
            _sound.ClearResult();
            _thornBombMoments.Clear();
            _sweepHits.Clear();
            _tailHits.Clear();
            _shatterCliffs.Clear();
            _platformFrames.Clear();
            _claimedMoves.Clear();
            _lavaLaunches.Clear();
            _lavaChain.Clear();
            // 먼저 보인 체력은 최종 사실을 그리기 전에 놓습니다(결과 끝이라 사실이 모든 피해를 담음).
            _hudFeedback.ReleaseHeldHealth();
            _facts.Replace(characters, structures);
            // 유지 이펙트도 이 그리기에서 최종 사실로 맞춥니다(이펙트 끝 규칙 설계 EL4 — 옛 결과 끝 다시 내기를 대신함).
            _facts.Render();
            _thornBombs.Sync(thornBombs);
            // 행동 끝 큐로 낸 이펙트 중 남은 것(완료가 오지 않은 행동·대신 맞기 길)을 거둡니다(계획 TP-E4).
            _effects.RecallActionBound();
            _preAttackStarts.Clear();
            _preAttackPlayback.Cancel();
        }

        /// <summary>진입 준비/취소의 상시 이펙트 보류만 바꿉니다. 일회성 큐는 억제하지 않습니다.</summary>
        internal void SetEntryEffectsDeferred(bool deferred) => _facts.SetEntryEffectsDeferred(deferred);

        /// <summary>진입 유닛 등장 완료 뒤 상시 이펙트만 표시합니다.</summary>
        internal void RevealEntryEffects()
        {
            RequireBound();
            _facts.RevealEntryEffects();
        }

        internal void Clear()
        {
            try
            {
                CancelMovementCore(redrawUnits: false);
            }
            finally
            {
                _mapper = null;
                _attackModeTargets.Clear();
                _facts.Clear();
            }
        }

        /// <summary>
        /// 공격 모드 대상(즉시 처치 대상)을 바꾸고 유지 이펙트를 맞춥니다(마무리 사격 FS-b, 계획 Ed.3). 무엇을 낼지는 특성 외형 상시 목록이 정합니다.
        /// 연결 전(Mapper 없음)에는 값만 바꾸고, 다음 그리기에서 맞춥니다.
        /// </summary>
        public void ShowAttackModeTargets(EntityId actor, ReadOnlyMemory<EntityId> targets)
        {
            if (_attackModeTargets.Show(actor, targets) && _mapper != null)
                _facts.SyncPersistent();
        }

        /// <summary>공격 모드 대상을 지우고 유지 이펙트를 맞춥니다. 여러 번 불려도 안전합니다.</summary>
        public void ClearAttackModeTargets()
        {
            if (_attackModeTargets.Clear() && _mapper != null)
                _facts.SyncPersistent();
        }

        /// <summary>결과 화면이 열릴 때 남은 특성 문구를 회수하고 전용 Canvas를 끕니다.</summary>
        internal void HideBodyText()
        {
            _hudFeedback.ClearItemActivations();
            _bodyText?.Hide();
        }

        internal void Release()
        {
            _facts.BindRendered(null);
            List<Exception> errors = null;
            CleanupErrors.Try(() => _structureDamage?.Release(), ref errors);
            CleanupErrors.Try(Clear, ref errors);
            _players.ReleaseAll(ref errors);
            CleanupErrors.Try(_thornBombs.Dispose, ref errors);
            CleanupErrors.Try(_effects.Release, ref errors);
            CleanupErrors.ThrowIfAny(errors, CleanupFailureMessage);
        }

        /// <summary>걸음 하나를 그 유닛의 레인에서 시작합니다. <paramref name = "completed"/>는 걸음 사건 완료 통지입니다(동시 처리 설계 C6).</summary>
        public void BeginStep(CombatCharacterEvent step, Action completed)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var actionSample = _profiler.Of(step).Dispatch.Auto();
#endif

            RequireBound();
            if (step == null)
                throw new ArgumentNullException(nameof(step));
            if (completed == null)
                throw new ArgumentNullException(nameof(completed));
            // 넉백 같은 이동 후속은 히트 뒤 남은 공격·포효 연출과 겹쳐 시작할 수 있습니다(설계 §6 Q2 재결정).
            RequireIdleFor(step);
            // 세대는 시작 전에 잡습니다. 시작 콜백이 세대를 바꾸면 지난 세대의 알림은 버려집니다(PD-b~d 검토 L1).
            int version = _presentationVersion;
            // 선행 구간 걸음(휩쓸기 걸음 등)이면 연출 시작을 그 공격의 조기 동작 예약에 알립니다(클립 칸 다시 짜기 설계 CS11, 계획 TP-12).
            bool lead = _preAttackStarts.IsLead(step);
            // 앞당김이면 공격 동작을 지금 시작하고 이 걸음을 그 초만큼 걸음 전 간격으로 붙잡습니다(11-17 사용자 결정 A).
            float leadHold = lead ? TakeLeadHold(step) : 0f;
            // 죽음의 손 휩쓸기 대상의 첫 걸음이면 그 대상의 피격·피해 숫자를 그 걸음이 움직이기 시작하는 순간에 함께 냅니다(2026-11-18 사용자 "DeadHand도 넉백처럼 넉백과 동시에 데미지").
            // 나중에 오는 그 피해 사건은 사실(체력)만 반영합니다. 피격을 내지 못했으면(다른 유닛 실행 중 등) 그 사건이 지금처럼 피격으로 냅니다.
            // 그 휩쓸기의 첫 걸음이면 포착했지만 밀리지 않은 대상들의 피격도 같은 순간에 냅니다(2026-11-23 사용자 "밀림이 종료 된 이후 밀리지 않는 적이 피격").
            bool sweepHit = _sweepHits.TryTake(step, out IReadOnlyList<CombatCharacterEvent> sweepDamages);
            bool finished = false;
            // 걸음을 먼저 시작해 실제로 움직일 때까지의 간격(앞당김 붙잡기 포함)을 받고, 피격을 그만큼 늦춥니다.
            // 걸음보다 먼저 내면 앞당김 공격에서 피격이 밀림보다 붙잡은 초만큼 먼저 났습니다(2026-11-22 사용자 "공격 누르면 바로 피격 모션 뜨고 팔 휘두름", 설계 §9.6).
            float gap = _movement.BeginStep(step, lead ? () => { finished = true; completed(); } : completed, leadHold);
            if (version != _presentationVersion) return;
            // 숫자와 함께 체력 표시도 피해 뒤 값으로 붙잡습니다(피격 순간). 밀림 걸음 사실(피해 전 체력)이 와도 바가 올라가지 않습니다.
            if (sweepHit)
            {
                for (int i = 0; i < sweepDamages.Count; i++)
                {
                    CombatCharacterEvent sweepDamage = sweepDamages[i];
                    if (_hits.BeginWithSweep(sweepDamage, version, gap, () => _damageNumbers.ShowAhead(sweepDamage)))
                        _sweepHits.MarkShown(sweepDamage);
                    if (version != _presentationVersion) return;
                }
            }
            if (lead && !finished)
                _preAttackStarts.EventStarted(step, version);
        }

        // 앞당김 공격의 선행 구간에서 처음 닿은 사건이면 동작을 예약해 바로 시작시키고, 시작했으면 붙잡을 초를 돌려줍니다. 아니면 0입니다.
        // 간격은 모든 걸음 레인을 멈추므로 진행 중인 레인이 있으면 붙잡지 않고, 동작을 시작하지 못해도 붙잡지 않습니다(어댑터가 경고 한 번).
        private float TakeLeadHold(CombatEvent e)
        {
            if (!_preAttackStarts.IsLead(e)) return 0f;
            int version = _presentationVersion;
            float hold = _preAttackStarts.TakeLeadHold(e, version, canHold: !_motion.IsActive);
            return version == _presentationVersion ? hold : 0f;
        }

        public bool CanBeginMovementEnd(CombatCharacterEvent lastStep) =>
            FindMovementEndBlock(lastStep) == CombatStartBlock.None;

        private CombatStartBlock FindMovementEndBlock(CombatCharacterEvent lastStep)
        {
            if (lastStep == null)
                throw new ArgumentNullException(nameof(lastStep));
            // 접촉 조기 완료는 방향 복귀 예약만 하므로 자신의 남은 걸음 보간을 기다리지 않습니다.
            return _motion.IsInterpolating(lastStep)
                ? CombatStartBlock.None
                : _players.FindBlock(CombatStartQuery.Start(lastStep));
        }

        public void BeginMovementEnd(CombatCharacterEvent lastStep, Action completed)
        {
            RequireBound();
            if (lastStep == null)
                throw new ArgumentNullException(nameof(lastStep));
            if (completed == null)
                throw new ArgumentNullException(nameof(completed));
            // 접촉으로 사건 완료가 일찍 온 마지막 걸음은 아직 보간 중이라 남은 연출 대기를 보지 않습니다(이동 접촉 설계 M3).
            RequireStart(FindMovementEndBlock(lastStep));
            bool interpolating = _motion.IsInterpolating(lastStep);
            _movement.EndMovement(lastStep, interpolating, completed);
        }

        public void ShowReturn(CombatCharacterEvent returned)
        {
            RequireBound();
            if (returned == null)
                throw new ArgumentNullException(nameof(returned));
            RequireIdleFor(returned);
            _movement.ShowReturn(returned);
        }

        /// <summary>
        /// 한 프레임 진행합니다. 순서(외형 전환 → 몸 위 글자 → 공격 → 조각 실행 → 걸음·대기 → 반응)와 멈춤 규칙은 실행 목록과 각 재생기가 정합니다(연출 조립 설계 B12·B14).
        /// </summary>
        public void TickPresentation(float deltaTime)
        {
            int version = _presentationVersion;
            _preAttackPlayback.AdvanceTime(deltaTime);
            _players.Tick(new CombatPlaybackFrame(deltaTime, _mapper != null));
            _thornBombs.Tick();
            if (version == _presentationVersion)
                _preAttackPlayback.Flush();
        }
        public void CancelMovement() => CancelMovementCore(redrawUnits: true);

        // 끝에 유닛을 보인 사실로 다시 그릴지입니다. Clear는 곧 사실을 비우고 유닛을 반환하므로 다시 그리지 않습니다(평가 G1-02 검토 L3).
        private void CancelMovementCore(bool redrawUnits)
        {
            _presentationVersion++;
            _damageNumbers.Clear();
            _thornHeartHits.Clear();
            _preAttackStarts.Clear();
            _movement.CancelPlacements();
            _feedback.Clear();
            _hitStatus.Clear();
            _facts.ForgetPullArrivals();
            _facts.ForgetFalls();
            _knockbackLeadIns.Clear();
            _stage1PushHolds.Clear();
            _sweepHits.Clear();
            _tailHits.Clear();
            _shatterCliffs.Clear();
            _platformFrames.Clear();
            _claimedMoves.Clear();
            _lavaLaunches.Clear();
            _thornBombMoments.Clear();
            // 먼저 보인 체력을 놓습니다. 아래에서 유닛을 보인 사실로 다시 그립니다.
            _hudFeedback.ReleaseHeldHealth();
            // 한 묶음으로 정리합니다(결정 Q-R7 A). 한 정리가 실패해도 나머지를 계속하고 끝에 모아 던집니다.
            List<Exception> errors = null;
            CleanupErrors.Try(_preAttackPlayback.Cancel, ref errors);
            CleanupErrors.Try(_hudFeedback.ClearItemActivations, ref errors);
            CleanupErrors.Try(_positionSwap.Clear, ref errors);
            CleanupErrors.Try(() => _structureDamage?.CancelAll(), ref errors);
            _players.CancelAll(ref errors);
            CleanupErrors.Try(_lavaChain.Clear, ref errors);
            // 깜빡임 대여를 되돌린 뒤 터질 유닛 목록을 비우고 남은 몸 유지를 놓습니다. 유닛을 다시 그리기 전이라 붙잡힌 모델이 남지 않습니다(계획 TP-7, 검토 F5).
            CleanupErrors.Try(_selfDestruct.Clear, ref errors);
            // 세워 둔 사본과 무너지는 중인 사본을 모두 지웁니다(무너지는 클립은 조각 실행 밖이라 실행 취소로 멈추지 않음).
            CleanupErrors.Try(_pillarModels.Clear, ref errors);
            CleanupErrors.Try(_playerSkill.Clear, ref errors);
            CleanupErrors.Try(_sound.ClearResult, ref errors);
            CleanupErrors.Try(_pacing.Clear, ref errors);
            CleanupErrors.Try(() => _presentation.ClearAllFacing(_facts.Characters, _mapper), ref errors);
            // 뒤 단계 꼬리는 실행이 끝나도 채널이 혼자 돌리므로 실행 취소만으로는 끊기지 않습니다. 연출 취소에서 함께 끊습니다(클립 칸 다시 짜기 설계 P8).
            CleanupErrors.Try(() => _presentation.CutClipTails(_facts.Characters), ref errors);
            // 대여를 모두 되돌린 뒤 유닛을 보인 사실 자리로 다시 그립니다. 보간 위치·서는 자리가 오류 정지 화면에 남지 않게 합니다(평가 G1-01·G1-02).
            // 첫 Bind 전(격자 없음)에는 건너뜁니다.
            if (redrawUnits && _mapper != null) CleanupErrors.Try(_facts.RenderUnits, ref errors);
            CleanupErrors.Try(_highlight.Clear, ref errors);
            // 남은 연출 이펙트를 회수합니다(결정 Q-E4 A). 정상 완료에는 불리지 않으므로 끝난 공격의 이펙트는 자연히 끝납니다.
            CleanupErrors.Try(_thornBombs.Clear, ref errors);
            CleanupErrors.Try(_effects.StopAll, ref errors);
            CleanupErrors.ThrowIfAny(errors, CleanupFailureMessage);
        }

        public void CancelPresentation() => CancelMovement();
        /// <summary>일반 사건 표시를 우회하는 전용 재생 경로에서 사건 소리만 냅니다.</summary>
        public void BeginEvent(CombatEvent e, Action completed, EntityId? scheduledSubject)
        {
            RequireBound();
            if (e == null)
                throw new ArgumentNullException(nameof(e));
            if (completed == null)
                throw new ArgumentNullException(nameof(completed));
            // 스케줄러의 질의(CanBeginPresentationEvent)와 같은 판단을 한 번만 확인합니다(연출 조립 설계 §9 I-1, 결정 Q-R14 A). 묶음 주체도 질의와 같은 값입니다.
            CombatStartBlock block = _players.FindBlock(CombatStartQuery.Start(e, scheduledSubject));
            if (block != CombatStartBlock.None)
                throw new InvalidOperationException($"[CombatSceneEventPresenter] 접촉 또는 남은 공격 표시를 먼저 기다려야 합니다. 막는 이유: {block}");
            CombatEventHandler handler = _handlers.For(e);
            // 행위자는 사건 형식 표가 원본입니다(View 2라운드 W7-1). 간격 계산은 그 ID와 표시 중인 사실의 Owner를 받습니다(구조 원칙 평가 R3).
            EntityId actor = CombatEventTypeTable.ActorOf(e);
            float gap = _pacing.BeforeEvent(e, actor, FindCharacter(actor)?.Owner);
            // 앞당김(WithLead 음수 지연)이면 공격 동작을 지금 시작하고 이 사건 연출을 그 초만큼 간격으로 붙잡습니다(11-17 사용자 결정 A).
            float leadHold = TakeLeadHold(e);
            gap += leadHold;
            if (gap == 0f)
            {
                PresentEvent(e, completed);
                return;
            }

            _waitSlot.StartGap(gap);
            // 붙잡은 사건은 간격 뒤에 보입니다(먼저 보이면 앞당김이 되지 않음).
            bool shownBeforeGap = leadHold == 0f && handler.ShowsBeforeGap(e);
            _waitSlot.HoldAfterGap(e, completed, shownBeforeGap);
            if (shownBeforeGap)
                PresentEvent(e, null);
        }

        /// <summary>다른 대상의 사망만 겹쳐 재생합니다. 일반 사건의 직렬 대기는 그대로 유지합니다.</summary>
        internal void BeginConcurrentDeath(CombatCharacterEvent death, Action completed)
        {
            RequireBound();
            if (death == null)
                throw new ArgumentNullException(nameof(death));
            if (completed == null)
                throw new ArgumentNullException(nameof(completed));
            if (death.Kind != CombatEventKind.Died || death.Expected.Health.IsDead || !death.Final.Health.IsDead || death.Expected.EntityId != death.Final.EntityId || FindCharacter(death.Final.EntityId)?.Health.IsDead == true)
                throw new InvalidOperationException("동시 사망은 아직 표시하지 않은 생존 → 사망 사건만 받습니다.");
            RequireStart(CombatStartQuery.ConcurrentDeaths());
            PresentEvent(death, completed);
        }

        /// <summary>
        /// 사건 하나 안의 순서를 정하는 틀입니다(Presenter 분리 계획 §5.1, 설계 §1.4 보존). 형식별 지식은 처리기가 단계마다 답합니다.
        /// 강조 → 사실 전 시작(공격·포효·사망·피격) → 소리 → 순간 큐 → 사실 반영 → 다시 그리기 → 사실 뒤 시작(소환 등장) → 머묾 또는 완료.
        /// </summary>
        private void PresentEvent(CombatEvent e, Action completed)
        {
            int version = _presentationVersion;
            _preAttackPlayback.BeforeEvent(e);
            if (version != _presentationVersion) return;
            // 가시 폭탄을 붙인 공격이 대상을 맞히는 사건이면 부착물을 지금 붙입니다(피격 시 부착, 2026-11-18 사용자). 부착 사건은 나중에 와도 이미 붙어 있어 아무것도 하지 않습니다.
            if (_thornBombMoments.TryTake(e, out IReadOnlyList<ThornBombSnapshot> bombs))
                for (int i = 0; i < bombs.Count; i++)
                    _thornBombs.Attach(bombs[i]);
            // 선행 구간 사건이면 완료를 감싸 "그 시작 안에서 바로 끝났는지"를 봅니다. 선행 구간 밖 사건은 감싸지 않습니다(할당 없음).
            bool lead = _preAttackStarts.IsLead(e);
            bool finished = false;
            PresentEventCore(e, lead && completed != null ? () => { finished = true; completed(); } : completed);
            // 연출이 시작된 선행 구간 사건(바로 끝나지 않음)을 그 공격의 조기 동작 예약에 알리는 곳은 여기 하나입니다(클립 칸 다시 짜기 설계 CS11·P19, 계획 TP-12).
            // 연출 없이 바로 끝난 사건(휩쓸기 머리·곁들임만 내는 발동 등)은 세지 않습니다.
            if (lead && !finished && version == _presentationVersion)
                _preAttackStarts.EventStarted(e, version);
            // 같은 특성 사건의 행동을 모두 연 뒤 예약을 처리해 기존 특성 행동에 대여 우선권을 줍니다.
            if (version == _presentationVersion)
                _preAttackPlayback.Flush();
        }

        /// <summary>
        /// 이동 취소 결과의 캐릭터·구조물 체력 사건인지입니다. Core는 취소에서 피해를 내지 않으며, 이 사건은 회복·영혼 성장을 되돌린 값입니다.
        /// 피격 반응·피해 숫자·피격 소리는 처리기가 사실 전에 시작하므로, 그 시작만 건너뛰면 사실 반영과 다시 그리기는 그대로입니다.
        /// </summary>
        private bool IsUndoneRecovery(CombatEvent e) => _undoResult &&
            (e is CombatCharacterEvent { Kind: CombatEventKind.HealthChanged } || e is CombatStructureEvent { Kind: CombatEventKind.HealthChanged });

        private void PresentEventCore(CombatEvent e, Action completed)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var actionSample = _profiler.Of(e).Handle.Auto();
#endif

            using var sample = PresentEventMarker.Auto();
            _motion.BeforeEvent(e);
            CombatEvent original = e;
            e = _facts.ForPresentation(e);
            int version = _presentationVersion;
            CombatEventHandler handler = _handlers.For(e);
            // 새 행동이 시작되면 앞 행동의 재생 강조를 지우고, 포효·소환이면 그 칸을 새로 보인다(보스 활성화 설계 D6·D7).
            if (CombatEventTypeTable.IsActionStart(e))
                _highlight.Clear();
            _highlight.Show(e, handler);
            _momentCues.ShowItemTextBeforeDeath(original);
            // 사실 반영 전에 연출을 시작했으면 사건 완료는 그 연출이 알린다. 포효 피해·넉백은 보스 공격 클립의 맞는 순간부터 이어진다(포효 설계 RA1).
            // 이동 취소의 체력 사건은 피해가 아니므로 피격·피해 숫자를 시작하지 않고 아래에서 사실만 반영합니다(이동 취소 확장 리뷰 발견 2).
            bool begunBeforeFacts = !IsUndoneRecovery(original) && handler.TryBeginBeforeFacts(e, original, completed, version);
            // 위치 교환 승객의 미뤄 둔 배치를 위치 이동 행동이 가져가지 않았으면 여기서 바로 반영합니다(안전장치, 이펙트 끝 규칙 계획 TP-E7 ③).
            // 부르는 곳은 이곳 하나입니다. 교환 쌍 뒤 처음 표시하는 사건이 그 발동이라, 줄·행동이 없을 때 승객이 발동 순간 새 자리에 섭니다.
            _facts.ReleaseUnclaimedPlacements();
            if (begunBeforeFacts)
            {
                if (version == _presentationVersion) _motion.ResumeLeaps(_mapper);
                return;
            }
            _sound.Play(e);
            if (version != _presentationVersion)
                return;
            // 사실 사건의 순간 큐(이펙트·흔들림, 화약통·지뢰 폭발 포함)는 사건 소리와 같은 순간에 시작하고 사건을 막지 않습니다
            // (이펙트 창구 확장 설계 EC6·EC7·EC9). 주체 몸 자리는 사실 반영 전 보인 사실로 구합니다.
            _momentCues.Play(e);
            if (version != _presentationVersion)
                return;
            // 행동 대기가 끝난 뒤 사건을 반영하며 중간 체력·사망 시점은 최신 Buffer가 아닌 사건 스냅샷을 따른다.
            handler.ApplyFacts(e);
            if (version != _presentationVersion) return;
            _motion.ResumeLeaps(_mapper);
            _facts.Render();
            if (version == _presentationVersion)
                _feedback.AfterFacts(e);
            if (version != _presentationVersion)
                return;
            // 사실 반영 뒤에 시작하는 연출(소환 등장)은 끝날 때 완료를 알린다.
            if (handler.TryBeginAfterFacts(e, completed, version))
                return;
            // 동작을 시작하지 못한 포효·소환(유닛 표시 없음 등)은 강조를 보인 채 행동 간격만큼 머문 뒤 완료한다.
            float hold = completed != null ? _pacing.HoldAfter(e) : 0f;
            if (hold > 0f)
            {
                _waitSlot.HoldShown(e, completed, hold);
                return;
            }

            completed?.Invoke();
        }

        /// <summary>표시 정리 실패 문구입니다. 사건 Presenter와 그 처리기가 함께 씁니다.</summary>
        internal const string CleanupFailureMessage = "[CombatSceneEventPresenter] 표시 정리에 실패했습니다.";
        private const string BusyMessage = "[CombatSceneEventPresenter] 이전 사건 연출이 아직 끝나지 않았습니다.";
        /// <summary>
        /// 시작 단정입니다(연출 조립 설계 B11). 막는 이유가 있으면 지금 문구에 그 이유를 붙여 던집니다(결정 Q-R8 A). 사건 시작은 자기 문구로 같은 판단을 씁니다.
        /// </summary>
        private void RequireStart(in CombatStartQuery query)
        {
            RequireStart(_players.FindBlock(query));
        }

        private void RequireStart(CombatStartBlock block)
        {
            if (block != CombatStartBlock.None)
                throw new InvalidOperationException($"{BusyMessage} 막는 이유: {block}");
        }

        /// <summary>
        /// 이동·복귀 표시를 시작하기 전 조건입니다. 스케줄러의 질의(<see cref = "CanBeginPresentationEvent"/>)와 같은 시작 판단 하나를 단정합니다(연출 조립 설계 §9 I-1).
        /// 남은 공격·포효 연출과의 겹침은 공격 Gate가 허락한 사건만입니다(넉백 등 이동 후속, 설계 §6 Q2).
        /// 같은 유닛의 남은 걸음 연출 중 이동은 그 레인의 걸음 Gate 규칙 1이 막고, 다른 유닛의 걸음과는 겹칠 수 있습니다(이동 접촉 설계 M4, 동시 처리 설계 C5).
        /// </summary>
        private void RequireIdleFor(CombatCharacterEvent movement)
        {
            RequireStart(CombatStartQuery.Start(movement));
        }

        private CharacterCombatFacts FindCharacter(EntityId id) => _facts.FindCharacter(id);
        private void RequireBound()
        {
            if (_mapper == null)
                throw new InvalidOperationException("[CombatSceneEventPresenter] 필드 구성 성공 후 Mapper 연결이 필요합니다.");
        }
    }
}
