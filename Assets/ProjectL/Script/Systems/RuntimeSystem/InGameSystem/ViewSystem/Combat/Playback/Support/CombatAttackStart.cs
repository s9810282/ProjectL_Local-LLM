using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 공격 모양 하나의 연출을 시작하는 한 곳입니다(특성 발동 연출 계획 Td.2). 공격 사건 처리기와 특성 처리기(추가 공격)·스킬 처리기가 함께 쓰고,
    /// 포효 처리기는 범위 공격 조립(<see cref="TryComposeArea"/>)을 받아 카메라·강조 항목을 덧붙입니다(포효 설계 RA1).
    /// 히트·완료는 조립의 출처 완료(모양의 완료 정책)와 공격 재생의 Gate가 알립니다(히트 타이밍 설계 H3).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 공격 동작은 공격자 외형의 공격 클립 하나입니다(근접 <see cref="CombatClipAttack.ComposeMelee"/>·원거리 <see cref="CombatClipAttack.ComposeRanged"/> 조립을
    /// 조각 실행 재생기로, 클립 설계 AC7). 코드 모션 공격은 걷었고, 공격 표시가 있는 외형은 공격 클립이 필수입니다(부트 규칙 <see cref="CombatUnitAnimationRules.ValidateUnit"/>, 포효 설계 RA8).
    /// 규칙: 출처는 모양의 출처 사건, 사건 완료는 모양의 완료 정책(공격 사건은 첫 해제), 해제가 대상의 피격 사건을 엶,
    /// 방향은 <see cref="CombatAttackFacing"/>, 공격 소리는 공격자 외형의 공격 소리 줄마다 그 시점에 냅니다(유닛 소리 설계 US1). 해제·기준 시점은
    /// 근접 = 이벤트 줄 + 선딜레이, 원거리 = 이벤트 줄마다 발사·대상마다 마지막 접촉에서 해제이고, 전체 종료는 클립 끝과 모든 탄 도착입니다.
    /// </para>
    /// <para>
    /// 스킬 외형의 공격 표시(플레이어 스킬 설계 SK3)를 받을 수 있습니다. 공격 동작은 모양의 특수 줄 열쇠(<see cref="CombatAttackShape.SpecialKey"/>)로 공격자 클립 묶음에서 고릅니다
    /// — 스킬 줄·특성 줄이 있으면 그 줄의 클립, 없으면 공격 칸(특수 공격 동작 설계 SA2). 특성 추가 공격은 특성 줄이 고른 공격 표시, 없으면 발동 유닛 자신의 것입니다(계획 TP-19).
    /// 특수 줄 없이 받은 공격 표시는 공격 칸 클립과 맞아야 하고(<see cref="ResolveSettings"/>), 맞지 않으면 경고를 한 번 남기고 공격자 자신의 공격 표시로 칩니다
    /// (묶음 끝 검토 M2 — 데이터 조합 잘못으로 전투를 멈추지 않음). 클립을 찾은 뒤 공격자 표시가 꺼졌거나 클립을 쓸 수 없어 조립을 시작하지 못하면 예외입니다(계획 P4).
    /// </para>
    /// <para>
    /// 공격 모양에 가로채기(대신 맞기)가 있으면 대신 맞기 앞 항목(<see cref="CombatGuardLead"/>)이 만든 공격 조립의 앞 항목(<see cref="CombatAttackLead"/>)을
    /// 두 조립에 넘깁니다(유닛 행동 설계 AA6). 수호자는 공격 동작 전에 지켜진 유닛 앞으로 나가고, 맞는 순간 뒤 그 수호자의 후속(피격·사망)이 끝나면 돌아옵니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatAttackStart
    {
        private readonly CombatAttackPlayback _attacks;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatUnitPresentationWindow _presentation;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraWindow _camera;
        private readonly CombatShownFacts _facts;
        private readonly CombatGuardLead _guards;
        private readonly CombatVolleyDamageNumbers _damageNumbers;
        private readonly CombatVolleyContactHits _contactHits;
        // 계열이 다른 받은 공격 표시(스킬 외형)를 경고한 (공격자, 공격 표시)입니다. 연결 동안 한 번씩만 남깁니다.
        private readonly HashSet<(EntityId Attacker, CombatAttackPresentationData Settings)> _mismatchWarned = new();

        /// <param name="pieces">조각 실행 재생기입니다. 공격 조립을 넘깁니다(클립 설계 AC7, 범용 연출 구조 설계 G5).</param>
        /// <param name="presentation">유닛 표시 창구입니다. 공격 클립과 공격 연출 종류를 여기서 읽습니다.</param>
        /// <param name="effects">이펙트 창구입니다. 공격 칸의 이펙트 큐가 씁니다(이펙트 계획 P7·P9).</param>
        /// <param name="camera">맵 카메라 창구입니다. 공격 칸의 흔들림 큐가 씁니다(범용 연출 구조 설계 G2). 흔들림을 낼 수 없으면 그 큐를 넣지 않습니다.</param>
        /// <param name="facts">보인 사실입니다. 공격 칸 큐의 행위자 몸 자리(ActorBody)를 여기서 구합니다.</param>
        /// <param name="guards">대신 맞기 앞 항목을 만드는 곳입니다(묶음 끝 검토 M2).</param>
        /// <param name="damageNumbers">연발 탄별 피해 숫자입니다.</param>
        /// <param name="contactHits">연발 앞 탄의 접촉 피격입니다(2026-11-11). 숫자와 같은 접촉 입구로 묶습니다(<see cref="ContactFeedback"/>).</param>
        internal CombatAttackStart(CombatAttackPlayback attacks, Func<FieldGridMapper> mapper, CombatEventAudio sound,
            CombatPieceRunPlayer pieces, CombatUnitPresentationWindow presentation, CombatEffectWindow effects, CombatCameraWindow camera,
            CombatShownFacts facts, CombatGuardLead guards, CombatVolleyDamageNumbers damageNumbers, CombatVolleyContactHits contactHits)
        {
            _attacks = attacks ?? throw new ArgumentNullException(nameof(attacks));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _guards = guards ?? throw new ArgumentNullException(nameof(guards));
            _damageNumbers = damageNumbers ?? throw new ArgumentNullException(nameof(damageNumbers));
            _contactHits = contactHits ?? throw new ArgumentNullException(nameof(contactHits));
            // 클립 이벤트 신호 표를 한 번 건드려, 줄이 빠졌으면 첫 클립 공격이 아니라 전투 연결 때 드러나게 합니다(작은 묶음 설계 P10).
            CombatClipEventSignals.Validate();
        }

        /// <summary>
        /// 공격 모양 하나의 연출을 시작합니다. 시작했으면 true이고, 사건 완료는 그 연출이 알립니다.
        /// 공격자의 공격 클립을 찾지 못하면(표시 없음 — 클립 없는 공격 외형은 부트가 막음) false라 호출자가 틀의 일반 경로로 이어 갑니다(포효 계획 TP-13).
        /// </summary>
        /// <param name="settings">스킬 외형의 공격 표시입니다(경로 스킬). 없으면(null) 공격자 외형의 공격 표시를 씁니다(일반 공격·특성 추가 공격).</param>
        internal bool TryBegin(CombatAttackShape shape, CombatAttackPresentationData settings, Action completed, int version)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            return _presentation.TryGetAttackClip(shape.AttackerId, shape.SpecialKey, out CombatClipAttackData clip, out CombatSpecialAttackData special)
                && BeginClip(shape, clip, special, settings, completed, version);
        }

        /// <summary>
        /// 투사체 경로가 없는 스킬 사건 51(범위 폭발)의 연출을 시작합니다(전투 스킬 View 설계 SK3·P5). 조립은 범위 공격 입구 <see cref="TryComposeArea"/> 하나가 만듭니다.
        /// 시전자의 클립을 찾지 못하면(표시 없음) false라 틀의 일반 경로로 이어 갑니다(포효 계획 TP-13).
        /// </summary>
        /// <param name="settings">스킬 외형의 공격 연출입니다. 투사체를 쏘는 묶음이면 맞은 대상마다 탄이 날아갑니다(특수 공격 동작 설계 SA4).</param>
        internal bool TryBeginArea(CombatAttackShape shape, CombatAttackPresentationData settings, Action completed, int version)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (!TryComposeArea(shape, settings, version, out CombatComposition composition, out _))
                return false;
            if (!_pieces.TryBegin(composition, completed, version))
                throw new InvalidOperationException(
                    $"[CombatAttackStart] 범위 스킬 클립 조립을 시작하지 못했습니다(시전자 표시가 꺼졌거나 클립을 쓸 수 없음): {shape.AttackerId}");
            return true;
        }

        /// <summary>
        /// 범위 공격(투사체 경로 없는 스킬 사건 51·포효)의 클립 조립을 만듭니다(포효 설계 RA1, 계획 TP-2).
        /// 공격 표시가 근접이면 근접 조립(맞는 순간 모든 대상을 한 번에 풂)이고, 투사체를 쏘면 원거리 조립입니다: 이벤트 줄마다 맞은 대상마다 한 발,
        /// 마지막 줄의 탄이 닿는 대상마다 해제, 맞은 대상이 없으면 탄 없이 해제·신호(특수 공격 동작 설계 SA4, 계획 TP-10·TP-13·TP-14).
        /// 공격 표시를 고르는 규칙은 일반 공격과 같은 <see cref="ResolveSettings"/>입니다(특수 줄이 있으면 그 줄과 검사를 지난 표시, 없으면 계열이 다른 받은 표시는 유닛 자신의 표시로).
        /// 곡사 무기 겨눔은 넘기지 않습니다(목표 하나가 없음). 공격자의 클립·공격 표시를 찾지 못하면(표시 없음) 조립을 만들지 않고 false입니다. 시작은 부르는 쪽이 합니다.
        /// </summary>
        /// <param name="settings">이 범위 공격의 공격 연출입니다. 없으면(null) 공격자 외형의 공격 표시입니다(포효).</param>
        /// <param name="points">조립에 항목을 덧붙일 자리입니다(클립 항목·맞는 순간 항목). 두 조립 길에서 같은 꼴입니다(계획 TP-11).</param>
        internal bool TryComposeArea(CombatAttackShape shape, CombatAttackPresentationData settings, int version,
            out CombatComposition composition, out CombatClipPoints points)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            composition = null;
            points = default;
            if (!_presentation.TryGetAttackClip(shape.AttackerId, shape.SpecialKey, out CombatClipAttackData clip, out CombatSpecialAttackData special)
                || !_presentation.TryGetAttackPresentation(shape.AttackerId, out CombatAttackPresentationData own))
                return false;
            settings = ResolveSettings(shape.AttackerId, special, settings, own, area: true);

            FieldGridMapper mapper = _mapper();
            CombatAttackPresentationKind kind = settings.Kind;
            Func<ICombatUnitPose, Quaternion> facing = pose => CombatAttackFacing.For(kind, shape, mapper, pose.Position, pose.Rotation);
            Action release = () => _attacks.ReleaseAll(shape.Source, version);
            if (CombatUnitAnimationRules.FiresProjectile(kind))
            {
                // 맞은 대상을 싣는 모양(투사체 경로 없는 스킬 사건 51)만 부채꼴을 쏩니다. 포효 등은 예전처럼 투사체 없는 묶음이어야 합니다(검토 L2).
                if (shape.AreaTargets == null)
                    throw new InvalidOperationException(
                        $"[CombatAttackStart] 이 범위 공격의 공격 연출은 투사체 없는 묶음이어야 합니다({settings.Kind}). 외형 표를 확인하세요: {shape.AttackerId}");
                composition = CombatClipAttack.ComposeRanged(shape, clip, settings.Cues, facing,
                    (from, hit, arrived) => _attacks.FireAreaShot(shape, settings, from, mapper, LocateAreaTarget, hit, arrived, version),
                    target => _attacks.Release(shape.Source, target, version), release,
                    SinksFor(shape, settings, clip.Motion, CombatProjectileSounds.From(settings)), ActorBodyOf(shape.AttackerId, settings.Cues),
                    _guards.LeadOf(shape), out points,
                    targetFeedback: AreaContactFeedback(shape, clip.Events.Count, version) + TargetContactSignal(shape.Source, version));
                return true;
            }
            composition = CombatClipAttack.ComposeMelee(shape, clip, settings.Cues, facing, release,
                SinksFor(shape, settings, clip.Motion, null), ActorBodyOf(shape.AttackerId, settings.Cues),
                _guards.LeadOf(shape), out points, contactImpact: MeleeContactOf(shape, settings.Cues),
                contactFeedback: ContactFeedback(shape.Source, clip.Events.Count, version) + SourceContactSignal(shape.Source, version));
            return true;
        }

        /// <summary>
        /// 공격자가 움직이지 않는 범위 공격의 조립 틀입니다(1장 보스 음파 — 확성기가 쏨, 1장 보스 설계 §7 SW14). 행동 실행 + 모양의 출처 사건이 출처이고
        /// 완료는 모양의 완료 정책(첫 해제)이라 Gate 정책·겹침 규칙은 다른 공격과 같습니다. 공격자의 자세·클립 채널은 빌리지 않습니다(보스는 Idle 그대로).
        /// 언제 풀지는 부르는 쪽이 정합니다: <paramref name="release"/>(출처의 대상을 모두 해제)를 해제 조각에, <paramref name="releaseTarget"/>(대상 하나 해제 —
        /// 음파 바람이 닿을 때, 1장 보스 계획 §5.19)를 접촉 조각에 넣습니다. 시작도 부르는 쪽이 합니다.
        /// </summary>
        internal CombatComposition BeginStillArea(CombatAttackShape shape, int version, out Action release, out Action<EntityId> releaseTarget)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            release = () => _attacks.ReleaseAll(shape.Source, version);
            releaseTarget = target => _attacks.Release(shape.Source, target, version);
            return CombatComposition.ForAction(CombatPieceCompletion.FromSource(shape.Source, shape.AttackerId, shape.Completion));
        }

        /// <summary>
        /// 이 공격에 쓸 공격 표시를 고르는 규칙 한 곳입니다(일반·범위 공격 공용, 특수 공격 동작 계획 TP-19).
        /// 특수 줄이 있으면 그 줄과 함께 검사를 지난 표시(특성 줄이 고른 것 → 받은 것(스킬 외형) → 유닛 자신의 것)이고(특성 줄 = 부트, 스킬 줄 = 전투 조립 검사),
        /// 없으면 받은 것(없으면 유닛 자신의 것)이되, 공격 칸 클립과 맞지 않으면 경고를 한 번 남기고 유닛 자신의 표시로 칩니다(검토 M2).
        /// 맞는지: 일반 공격 = 계열(근접/원거리)이 유닛과 같음, 범위 공격 = 근접 표시는 늘 맞음(클립 이벤트 시각만 씀 — 지금까지의 범위 공격과 같음),
        /// 투사체 표시는 유닛이 원거리일 때만(공격 칸 클립 이벤트 줄의 발사 지점이 필요).
        /// </summary>
        /// <param name="area">범위 공격(<see cref="TryComposeArea"/>)인지입니다.</param>
        private CombatAttackPresentationData ResolveSettings(EntityId attacker, CombatSpecialAttackData special,
            CombatAttackPresentationData settings, CombatAttackPresentationData own, bool area)
        {
            if (special != null)
                return special.PresentationFor(settings, own);
            if (settings == null)
                return own;
            bool fires = CombatUnitAnimationRules.FiresProjectile(settings.Kind);
            bool ownFires = CombatUnitAnimationRules.FiresProjectile(own.Kind);
            if (area ? !fires || ownFires : fires == ownFires)
                return settings;
            // 특수 줄 없이 받은 스킬 외형의 공격 표시는 공격 칸 클립과 짝이라 부트에서 거를 수 없습니다. 데이터 조합 잘못으로 전투를 멈추지 않습니다.
            if (_mismatchWarned.Add((attacker, settings)))
                Debug.LogWarning($"[CombatAttackStart] 받은 공격 표시({settings.Kind})가 공격 클립 유닛의 계열({own.Kind})과 다릅니다(근접/원거리). "
                    + $"그 유닛의 공격 표시로 칩니다: {attacker}");
            return own;
        }

        // 범위 부채꼴 탄의 목표점입니다: 맞은 대상의 기준 칸 중심(바닥 높이). 보인 사실에서 못 찾으면 그 대상은 탄 없이 접촉합니다(계획 TP-13).
        private bool LocateAreaTarget(EntityId target, out Vector3 floor, out CellCoord cell)
        {
            floor = default;
            FieldGridMapper mapper = _mapper();
            if (mapper == null || !_facts.TryGetAnchorCell(target, out cell))
            {
                cell = default;
                return false;
            }
            floor = mapper.CellCenterToWorld(cell);
            return true;
        }

        // 출처의 탄이 처음 닿았음(맞는 대상 모두)을 신호 기록에 남기는 접촉 입구입니다. 단타 근접은 이 입구를 부르지 않아 해제가 곧 접촉입니다(계기 규칙 CombatBeatTriggerRules).
        private Action<int> SourceContactSignal(CombatEvent source, int version) => _ => _attacks.MarkContactedAll(source, version);

        // 출처가 그 대상에 처음 닿았음을 신호 기록에 남기는 대상 접촉 입구입니다(관통·범위 부채꼴 — 대상마다 닿는 시각이 다름).
        private Action<EntityId, bool> TargetContactSignal(CombatEvent source, int version) => (target, _) => _attacks.MarkContacted(source, target, version);

        /// <summary>
        /// 범위 부채꼴에서 탄이 그 대상에 닿을 때 낼 표시입니다(계획 TP-12): 그 대상의 탄별 숫자, 그다음 앞 탄 접촉 피격.
        /// 그 대상을 푸는 접촉(인자 releases — 기준은 접촉 집계의 해제 규칙, 검토 L1)은 Core 피해 사건이 피격을 내므로 앞 탄 피격을 내지 않습니다. 둘 다 없으면 null입니다.
        /// </summary>
        private Action<EntityId, bool> AreaContactFeedback(CombatAttackShape shape, int count, int version)
        {
            Action<EntityId> numbers = _damageNumbers.ContactNumbersFor(shape.Source, shape.AreaTargets, count, version);
            Action<EntityId> hits = _contactHits.ContactHitsFor(shape.Source, count, version);
            if (numbers == null && hits == null) return null;
            return (target, releases) =>
            {
                numbers?.Invoke(target);
                if (!releases)
                    hits?.Invoke(target);
            };
        }

        private bool BeginClip(CombatAttackShape shape, CombatClipAttackData clip, CombatSpecialAttackData special,
            CombatAttackPresentationData settings, Action completed, int version)
        {
            CombatComposition composition = ComposeClip(shape, clip, special, settings, version, _attacks, null);
            if (!_pieces.TryBegin(composition, completed, version))
                throw new InvalidOperationException(
                    $"[CombatAttackStart] 클립 공격 조립을 시작하지 못했습니다(공격자 표시가 꺼졌거나 클립을 쓸 수 없음): {shape.AttackerId}");
            return true;
        }

        /// <summary>조기 공격도 같은 조립을 한 번 사용합니다. 선행 사건 중에는 출처와 Hit 신호를 보류합니다.</summary>
        internal bool TryBeginDeferred(CombatAttackShape shape, CombatDeferredAttackSource source, int version,
            Action<CombatPieceRun> unavailable, out CombatPieceRun run)
        {
            run = null;
            if (!_presentation.CanBeginAttackClip(shape.AttackerId) || _pieces.HasActionRun || _pieces.HasUnitRun(shape.AttackerId))
                return false;
            // 조기 공격은 공격 사건뿐이라 모양의 특수 줄 열쇠는 죽음의 손 쓸기 줄만 있을 수 있습니다(쓸기 방향 공격 설계 SS1). 줄이 없으면 공격 칸 클립이고,
            // 어느 쪽이든 시작 기준은 선행 구간 지도가 읽은 공격 칸 것입니다(특수 공격 동작 설계 SA3 — 특수 줄은 시작 기준이 없음).
            if (!_presentation.TryGetAttackClip(shape.AttackerId, shape.SpecialKey, out var clip, out CombatSpecialAttackData special))
                throw new InvalidOperationException($"조기 공격의 클립 설정이 없습니다: {shape.AttackerId}");
            CombatComposition composition = ComposeClip(shape, clip, special, null, version, source, () => source.CanRelease);
            return _pieces.TryBeginDeferredAttack(composition, source, version, unavailable, out run);
        }

        private CombatComposition ComposeClip(CombatAttackShape shape, CombatClipAttackData clip, CombatSpecialAttackData special,
            CombatAttackPresentationData settings, int version, ICombatSourceLifetime lifetime, Func<bool> canRelease)
        {
            EntityId attacker = shape.AttackerId;
            // 목표점 해석은 외형 종류마다 다릅니다(원본 CombatAttackStyle.TryTarget). 공격 클립 묶음은 공격 연출 설정을 요구합니다(CombatUnitAnimationRules).
            if (!_presentation.TryGetAttackPresentation(attacker, out CombatAttackPresentationData own))
                throw new InvalidOperationException($"[CombatAttackStart] 공격 클립이 있는데 공격 연출 설정이 없습니다: {attacker}");
            settings = ResolveSettings(attacker, special, settings, own, area: false);
            CombatAttackPresentationKind kind = settings.Kind;
            FieldGridMapper mapper = _mapper();
            // 넓은 주 대상(보스·본부 등)은 공격자 방향과 실제 탄이 주 칸 대신 그 대상 가운데를 겨눕니다(2026-11-23, 궤적 미리보기와 같은 규칙).
            // 칸은 지금 보인 사실에서 한 번 읽고, 방향·발사가 같은 모양을 씁니다.
            shape = shape.WithAimCells(_facts.OccupiedCellsOf(shape.PrimaryTargetId));
            Func<ICombatUnitPose, Quaternion> facing = pose => CombatAttackFacing.For(kind, shape, mapper, pose.Position, pose.Rotation);
            Vector3? launchAimPoint = CombatAttackStyles.Of(kind) is CombatMortarStyle mortar
                ? mortar.LaunchAimPoint(shape, settings, mapper)
                : null;
            // 해제는 출처 수명 계약으로만 합니다(세대가 같을 때만). 원거리는 마지막 탄의 접촉마다 그 대상, 마지막 접촉에서 남은 대상 모두입니다
            // (관통·죽음의 손 View 설계 D6). 근접은 해제 조각이 한 번에 모두 해제합니다.
            Action release = () => lifetime.ReleaseAll(shape.Source, version);
            Action<EntityId> releaseTarget = target => lifetime.Release(shape.Source, target, version);
            // 접촉 신호(대상 첫 접촉)는 늘 남깁니다(행동 단위 연출 순서 묶음 끝 검토 M3 — 신호의 뜻이 소비자(반사 숫자 ②′)에 묶이지 않게).
            // 관통은 대상마다 닿는 시각이 달라 대상별, 그 밖은 출처의 첫 접촉 하나입니다(연발 첫 탄 — 천명님 11-25 동작 그대로).
            Action<int> contactFeedback = ContactFeedback(shape.Source, clip.Events.Count, version);
            Action<EntityId, bool> targetFeedback = null;
            if (shape.PiercingShot == null)
                contactFeedback += SourceContactSignal(shape.Source, version);
            else
                targetFeedback = TargetContactSignal(shape.Source, version);
            CombatAttackLead lead = _guards.LeadOf(shape);
            // 원거리 판정은 DB 검사와 같은 함수 하나입니다(설계 5차 AC11, 계획 P10).
            // 근접 클립에는 투사체 소리를 넣지 않습니다(옛 입구의 projectileSounds: null).
            CombatClipPoints points;
            CombatComposition composition = CombatUnitAnimationRules.FiresProjectile(kind)
                ? CombatClipAttack.ComposeRanged(shape, clip, settings.Cues, facing,
                    (from, hit, arrived) => _attacks.FireShot(shape, settings, from, mapper, hit, arrived, version), releaseTarget, release,
                    SinksFor(shape, settings, clip.Motion, CombatProjectileSounds.From(settings)), ActorBodyOf(attacker, settings.Cues), lead, out points, launchAimPoint,
                    canRelease, contactFeedback, targetFeedback)
                : CombatClipAttack.ComposeMelee(shape, clip, settings.Cues, facing, release, SinksFor(shape, settings, clip.Motion, null),
                    ActorBodyOf(attacker, settings.Cues), lead, out points, canRelease, MeleeContactOf(shape, settings.Cues),
                    contactFeedback);
            if (special != null && special.Key.Equals(CombatSpecialAttackKey.Trait(TraitKey.KillChainAttack)))
            {
                const CombatClipEventId soundEvent = CombatClipEventId.Event2;
                if (!clip.Motion.HasEvent(soundEvent))
                    throw new InvalidOperationException(
                        $"[CombatAttackStart] KillChainAttack 발동음을 재생할 ClipEvent2가 공격 클립에 없습니다: {attacker}");
                composition.Add(new CombatInvokePiece(_sound.PlayAkimboKillChain),
                    CombatPieceStart.After(points.Played, CombatClipEventSignals.SignalOf(soundEvent)));
            }
            return composition;
        }

        /// <summary>
        /// 근접 맞는 순간마다 낼 접촉 이펙트입니다(공격 큐의 Contact·Every, 클립 칸 다시 짜기 설계 CS10, 설계 P17). 자리 = 그 출처가 맞히는 캐릭터마다 몸 중심,
        /// 회전 = 공격자 → 대상의 수평 방향(맞은 방향)입니다. 그런 이펙트가 없으면 null입니다. 건물 대상은 자리를 내지 않습니다(구조물 피격 큐가 따로 있음).
        /// </summary>
        private Action MeleeContactOf(CombatAttackShape shape, CombatEventCues cues)
        {
            if (!HasEveryContact(cues))
                return null;
            return () =>
            {
                IReadOnlyList<CombatEvent> targets = _damageNumbers.ContactEventsOf(shape.Source);
                _facts.TryGetBodyCenter(shape.AttackerId, out Vector3 from);
                for (int t = 0; t < targets.Count; t++)
                {
                    if (targets[t] is not CombatCharacterEvent character)
                        continue;
                    CharacterCombatFacts target = character.Final ?? character.Expected;
                    if (target == null || !_facts.TryGetBodyCenter(target.EntityId, out Vector3 center))
                        continue;
                    Vector3 flat = center - from;
                    flat.y = 0f;
                    Quaternion facing = flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat) : Quaternion.identity;
                    for (int i = 0; i < cues.Effects.Count; i++)
                    {
                        CombatEffectCue effect = cues.Effects[i];
                        if (!CombatPresentationCueRules.IsEveryContact(effect.Anchor, effect.ContactFilter)) continue;
                        Pose at = CombatCuePoints.Apply(new Pose(center, facing), effect);
                        _effects.Play(effect.Effect, at, CombatEffectPlacement.ForCue(effect, EntityId.Empty));
                    }
                }
            };
        }

        private static bool HasEveryContact(CombatEventCues cues)
        {
            for (int i = 0; i < cues.Effects.Count; i++)
                if (CombatPresentationCueRules.IsEveryContact(cues.Effects[i].Anchor, cues.Effects[i].ContactFilter)) return true;
            return false;
        }

        /// <summary>
        /// 연발 접촉 순번마다 낼 표시입니다: 탄별 숫자, 그다음 앞 탄의 접촉 피격(마지막 탄은 Core 피해 사건이 피격을 냄). 둘 다 없으면 null입니다.
        /// </summary>
        private Action<int> ContactFeedback(CombatEvent source, int count, int version)
        {
            Action<int> numbers = _damageNumbers.ContactNumbers(source, count, version);
            Action<int> hits = _contactHits.ContactHits(source, count, version);
            if (numbers == null) return hits;
            if (hits == null) return numbers;
            return index =>
            {
                numbers(index);
                hits(index);
            };
        }

        /// <summary>
        /// 공격 하나의 창구 묶음입니다(평가 C4-08 2단계, 작은 묶음 설계 SB1). 세 조립 길이 이 한 곳에서 같은 창구·같은 공격 소리 줄을 받습니다.
        /// 공격 소리 줄은 모양의 출처 사건으로 고르고(특성 발동 출처면 없음, 유닛 소리 계획 TP-7), 그 공격의 표시 종류·클립에 늘 맞춥니다(TP-4 — 스킬 외형의 공격 표시를 받은 공격인지 모르므로).
        /// 공격용 창구를 더하면 <see cref="CombatCueSinks.ForAttack"/>의 인자와 이 함수만 고칩니다.
        /// </summary>
        /// <param name="settings">이 공격에 쓰는 공격 표시입니다(받은 스킬 외형의 공격 표시 포함).</param>
        /// <param name="motion">이 공격의 클립 동작입니다.</param>
        private CombatCueSinks SinksFor(CombatAttackShape shape, CombatAttackPresentationData settings, CombatClipMotion motion,
            CombatProjectileSounds projectileSounds)
        {
            CombatUnitSoundSet sounds = _sound.UnitSoundsOf(shape.Source)
                ?.ForAttack(CombatPresentationCueRules.AttackEventOf(settings.Kind), motion);
            return CombatCueSinks.ForAttack(_effects, _camera, _sound, sounds, projectileSounds);
        }

        /// <summary>
        /// 공격 칸 큐의 행위자 몸 자리입니다(큐 자리 <c>ActorBody</c>, 범용 연출 구조 설계 G3). 그 자리를 쓰는 큐가 없거나 보인 사실에서 몸을 찾지 못하면 null이고,
        /// 그 자리의 이펙트 큐는 항목을 넣지 않습니다. 위치 = 몸 상자 중심, 회전 = 행위자 모델 방향(그 사실대로 서 있을 때).
        /// </summary>
        private Pose? ActorBodyOf(EntityId attacker, CombatEventCues cues)
        {
            if (!UsesActorBody(cues) || !_facts.TryGetBodyCenter(attacker, out Vector3 center))
                return null;
            return new Pose(center, _facts.StandingPoseOf(_facts.FindCharacter(attacker)).rotation);
        }

        private static bool UsesActorBody(CombatEventCues cues)
        {
            for (int i = 0; i < cues.Effects.Count; i++)
                if (cues.Effects[i].Point == CombatCuePoint.ActorBody) return true;
            return false;
        }
    }
}
