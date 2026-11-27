using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Entry
{
    /// <summary>
    /// 기믹은 보드 완성까지, 상시 효과는 유닛 등장 완료까지 첫 표시를 보류합니다. 시간은 보드 공개 뒤 토네이도 생성 전환만 진행합니다(<see cref="TickRevealed"/>).
    /// </summary>
    internal sealed class CombatEntryDeferredDisplay
    {
        private readonly FieldRailwayPresenter _railway;
        private readonly FieldTornadoPresenter _tornado;
        private readonly FieldRockfallPresenter _rockfall;
        private readonly FieldMeteorPresenter _meteor;
        private readonly FieldLavaEruptionPresenter _lavaEruption;
        private readonly FieldLavaChainPresenter _lavaChain;
        private readonly FieldHaboobPresenter _haboob;
        private readonly FieldStage1BossPresenter _stage1Boss;
        private readonly FieldWhiteFlamePresenter _whiteFlame;
        private readonly CombatSceneEventPresenter _events;
        private bool _boardDeferred;
        private StageGimmickStateSet _pendingGimmicks;
        private IReadOnlyList<TornadoAreaFact> _pendingTornadoes;
        private FieldGridMapper _pendingMapper;
        // 1장 보스 경고도 보드 공개 뒤에 나타납니다(1장 보스 패턴 View 계획 TP-11). 값은 불변 예약 둘 + 보스 칸 복사본입니다.
        private Stage1BossWarnings _pendingStage1Boss = Stage1BossWarnings.None;
        // 보스 등장 시네마틱이 있으면 1장 확성기는 유닛 등장 끝이 아니라 시네마틱 뒤에 나옵니다(보스 예외 설계 BE3).
        // 켜져 있는 동안은 유닛 등장 끝·보드 진입 정리가 확성기 붙잡음을 건드리지 않고, 진입 연출이 시네마틱 끝에 놓거나 취소 때 풉니다.
        private bool _speakersAfterIntro;

        internal CombatEntryDeferredDisplay(FieldRailwayPresenter railway, FieldTornadoPresenter tornado,
            FieldRockfallPresenter rockfall, FieldMeteorPresenter meteor, FieldLavaEruptionPresenter lavaEruption, FieldLavaChainPresenter lavaChain, FieldHaboobPresenter haboob,
            FieldStage1BossPresenter stage1Boss, FieldWhiteFlamePresenter whiteFlame, CombatSceneEventPresenter events)
        {
            _stage1Boss = stage1Boss ?? throw new ArgumentNullException(nameof(stage1Boss));
            _whiteFlame = whiteFlame ?? throw new ArgumentNullException(nameof(whiteFlame));
            _railway = railway ?? throw new ArgumentNullException(nameof(railway));
            _tornado = tornado ?? throw new ArgumentNullException(nameof(tornado));
            _rockfall = rockfall ?? throw new ArgumentNullException(nameof(rockfall));
            _meteor = meteor ?? throw new ArgumentNullException(nameof(meteor));
            _lavaEruption = lavaEruption ?? throw new ArgumentNullException(nameof(lavaEruption));
            _lavaChain = lavaChain ?? throw new ArgumentNullException(nameof(lavaChain));
            _haboob = haboob ?? throw new ArgumentNullException(nameof(haboob));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        /// <summary>선로 설치·사건 Bind 뒤, 최초 사실 그리기 전에만 호출합니다.</summary>
        internal void Begin()
        {
            Cancel();
            // 지난 진입의 시네마틱 뒤 확성기 예약은 이번 진입과 무관합니다. 아래에서 다시 붙잡고, 이번에 시네마틱이 있으면 진입 연출이 다시 켭니다.
            _speakersAfterIntro = false;
            _boardDeferred = true;
            _events.SetEntryEffectsDeferred(true);
            _railway.SetEntryVisible(false);
            // 재설치에서 남은 표시도 보드보다 먼저 나타나지 않게 비웁니다.
            _tornado.Clear();
            _rockfall.Clear();
            _meteor.Clear();
            _lavaEruption.Clear();
            _lavaChain.Clear();
            _haboob.Clear();
            _stage1Boss.Clear();
            // 1장 보스 확성기는 경고와 달리 보스가 올라온 뒤(유닛 등장 끝)에 나옵니다(1장 보스 설계 §7 SW11).
            _stage1Boss.HoldSpeakers();
            _whiteFlame.Clear();
        }

        /// <summary>보류 중에는 그릴 사실만 고정하고, 공개 이후에는 기존 기믹 그리기를 바로 수행합니다.</summary>
        /// <param name="stage1Boss">1장 보스 음파·포효 예약입니다(1장 보스 패턴 View 계획 TP-11). 없으면 <see cref="Stage1BossWarnings.None"/>입니다.</param>
        internal void Render(StageGimmickStateSet gimmicks, IReadOnlyList<TornadoAreaFact> tornadoes, in Stage1BossWarnings stage1Boss,
            FieldGridMapper mapper)
        {
            if (gimmicks == null) throw new ArgumentNullException(nameof(gimmicks));
            if (tornadoes == null) throw new ArgumentNullException(nameof(tornadoes));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (!_boardDeferred)
            {
                RenderNow(gimmicks, tornadoes, stage1Boss, mapper);
                return;
            }
            // 기믹 집합/영역 항목은 불변이고, 목록만 고정합니다. 가변 Buffer는 보관하지 않습니다.
            _pendingGimmicks = gimmicks;
            _pendingTornadoes = new List<TornadoAreaFact>(tornadoes).AsReadOnly();
            _pendingStage1Boss = stage1Boss;
            _pendingMapper = mapper;
        }

        internal void RevealBoard()
        {
            if (!_boardDeferred) return;
            if (_pendingMapper == null)
                throw new InvalidOperationException("[CombatEntryDeferredDisplay] 보드 공개 전에 기믹 사실 그리기가 필요합니다.");
            StageGimmickStateSet gimmicks = _pendingGimmicks;
            IReadOnlyList<TornadoAreaFact> tornadoes = _pendingTornadoes;
            Stage1BossWarnings stage1Boss = _pendingStage1Boss;
            FieldGridMapper mapper = _pendingMapper;
            _boardDeferred = false;
            ClearPending();
            _railway.SetEntryVisible(true);
            RenderNow(gimmicks, tornadoes, stage1Boss, mapper);
        }

        /// <summary>
        /// 보드 공개 뒤 진입이 끝날 때까지 토네이도 생성 전환을 진행합니다(평가 C10-18). 진입 중에는 재생 Tick이 돌지 않아,
        /// 이것이 없으면 토네이도가 진입이 끝날 때까지 크기 0으로 남습니다. 진입이 끝나면 재생 Tick이 맡으므로 두 번 진행되지 않습니다.
        /// </summary>
        internal void TickRevealed(float deltaTime)
        {
            if (!_boardDeferred) _tornado.TickAppearance(deltaTime);
        }

        /// <summary>유닛의 최종 등장 자세가 복원된 뒤 상시 효과만 맞춥니다. 유닛을 다시 그리지 않습니다.
        /// 확성기도 이때 나오지만, 시네마틱 뒤로 미뤘으면(<see cref="HoldSpeakersUntilIntro"/>) 남겨 둡니다.</summary>
        internal void RevealUnits()
        {
            _events.RevealEntryEffects();
            if (!_speakersAfterIntro) _stage1Boss.RevealSpeakers();
        }

        /// <summary>
        /// 1장 확성기 첫 등장을 보스 등장 시네마틱 뒤로 미룹니다(보스 예외 설계 BE3). 최초 사실 그리기 전에만 부릅니다.
        /// 보드 진입이 붙잡았으면 그 붙잡음을 이어 쓰고, 보드 진입이 없으면(꺼짐·타일 없음) 여기서 붙잡습니다.
        /// </summary>
        internal void HoldSpeakersUntilIntro()
        {
            _speakersAfterIntro = true;
            if (!_boardDeferred) _stage1Boss.HoldSpeakers();
        }

        /// <summary>시네마틱이 끝난 뒤 미뤄 둔 확성기를 마지막 경고 값으로 세웁니다. 미루지 않았으면 아무것도 하지 않습니다.</summary>
        internal void RevealSpeakersAfterIntro()
        {
            if (!_speakersAfterIntro) return;
            _speakersAfterIntro = false;
            _stage1Boss.RevealSpeakers();
        }

        /// <summary>진입 취소 때 미뤄 둔 확성기 붙잡음만 풉니다. 새로 세우지 않고 다음 그리기가 맞춥니다(묶음 끝 검토 L4와 같은 정책).</summary>
        internal void DropSpeakersAfterIntro()
        {
            if (!_speakersAfterIntro) return;
            _speakersAfterIntro = false;
            _stage1Boss.DropSpeakerHold();
        }

        /// <summary>미공개 작업을 버립니다. 취소하면서 기믹이나 상시 효과를 새로 재생하지 않습니다.
        /// 확성기를 시네마틱 뒤로 미뤘으면 그 붙잡음은 남깁니다(보드 진입 끝도 이 함수를 지남). 그것은 진입 연출이 놓거나 풉니다.</summary>
        internal void Cancel()
        {
            bool restoreRailway = _boardDeferred;
            _boardDeferred = false;
            ClearPending();
            List<Exception> errors = null;
            CleanupErrors.Try(() => _events.SetEntryEffectsDeferred(false), ref errors);
            // 확성기는 붙잡음만 풉니다. 취소하면서 새로 세우지 않고 다음 그리기가 맞춥니다(묶음 끝 검토 L4).
            if (!_speakersAfterIntro) CleanupErrors.Try(_stage1Boss.DropSpeakerHold, ref errors);
            if (restoreRailway) CleanupErrors.Try(() => _railway.SetEntryVisible(true), ref errors);
            CleanupErrors.ThrowIfAny(errors, "[CombatEntryDeferredDisplay] 진입 표시 보류 해제에 실패했습니다.");
        }

        private void RenderNow(StageGimmickStateSet gimmicks, IReadOnlyList<TornadoAreaFact> tornadoes, in Stage1BossWarnings stage1Boss,
            FieldGridMapper mapper)
        {
            _tornado.Render(tornadoes, mapper);
            _rockfall.Render(gimmicks, mapper);
            _meteor.Render(gimmicks, mapper);
            _lavaEruption.Render(gimmicks, mapper);
            _lavaChain.Render(gimmicks, mapper);
            _haboob.Render(gimmicks, mapper);
            _stage1Boss.Render(stage1Boss, mapper);
            // 백염도 보드 공개 뒤에 나타납니다(백염 View 계획 TP-19).
            _whiteFlame.Render(gimmicks, mapper);
        }

        private void ClearPending()
        {
            _pendingGimmicks = null;
            _pendingTornadoes = null;
            _pendingStage1Boss = Stage1BossWarnings.None;
            _pendingMapper = null;
        }
    }
}
