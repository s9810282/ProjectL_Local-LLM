#if UNITY_EDITOR || DEVELOPMENT_BUILD
using CombatEventProfiler = global::ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support.CombatEventProfiler;
#endif
using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>
    /// 공격 사건의 연출 재생 수명입니다(구조 리팩토링 설계 D10). 출처 발사(클립 공격의 직선·곡사)의 투사체 진행·취소,
    /// 공격 후속 사건 대응(<see cref="CombatHitFollowUps"/>)과 해제(<see cref="CombatHitGate"/>)를 소유합니다.
    /// 투사체 풀·진행·정리는 투사체 진행(<see cref="CombatProjectileFlights"/>)에 맡깁니다(7기준 검사 K2, 클립 계획 T29a).
    /// 종류마다 무엇을 어디로 쏘고 언제 맞는지는 공격 종류 전략(<see cref="CombatAttackStyle"/>, 표 <see cref="CombatAttackStyles"/>)이 정하고,
    /// 이 객체는 수명(Gate·진행·Tick·취소)과 접촉 진행률 계산을 갖고 좁은 맥락(<see cref="ICombatAttackStyleContext"/>)으로 전략에 내줍니다(View 3라운드 W8).
    /// 공격 동작은 클립 하나라 코드 모션 수명은 없습니다(포효 설계 RA8).
    /// </summary>
    /// <remarks>
    /// <see cref="CombatSceneEventPresenter"/>가 만들고 사건 분배·표시 사실·오디오는 그쪽에 남습니다.
    /// 재생 세대는 사건 Presenter가 하나만 소유하고, 이 객체는 읽기 함수로 현재 세대를 확인합니다(늦은 완료 통지 무시).
    /// 다음 사건과의 겹침(<see cref="CanBegin"/>·<see cref="AllowsOverlap"/>)은 Gate 상태 하나에서 파생합니다(히트 타이밍 설계 H3).
    /// 공격·포효는 조립 실행이 출처 수명 창구(<see cref="ICombatSourceLifetime"/>, <see cref="BeginSource"/>~<see cref="EndSource"/>)로 한 수명을 열고,
    /// 클립의 해제 조각·탄 접촉이 히트입니다(조각·조립 설계 BP6). 이 객체는 포효 형식이나 순서를 모릅니다. 그것은 포효 조립이 가집니다.
    /// </remarks>
    internal sealed class CombatAttackPlayback : ICombatSourceLifetime, ICombatAttackStyleContext
    {
        private readonly Func<int> _generation;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal CombatEventProfiler Profiler { get; set; }

#endif
        private readonly CombatProjectileFlights _flights;
        private readonly CombatHitFollowUps _followUps = new();
        // 결과 동안 남는 Gate 신호입니다(행동 단위 연출 순서 계획 TP-5). 결과 시작·취소에 비웁니다.
        private readonly CombatSourceSignals _signals = new();
        private readonly CombatHitGate _gate;
        // 현재 표시 사실의 몸 조회입니다(설계 H4). 사실 목록은 사건 Presenter가 소유하고 여기에는 조회만 있습니다.
        private readonly CombatBodyLookup _bodies;
        // 접촉 칸 투영으로 대신한 진단 경고 기록입니다(설계 §6 Q3). 결과 하나 안에서 같은 이유·대상(키)당 한 번입니다.
        private readonly HashSet<(string Reason, string Subject)> _contactWarnings = new();
        private bool _ticking;
        // 투사체 접촉 이펙트를 내는 창구입니다(투사체 접촉 이펙트 설계 IE5, 필수, View 3라운드 W9-3).
        // 회수(재생 취소·해제)는 창구 주인인 사건 Presenter가 합니다.
        private readonly CombatEffectWindow _effects;
        private readonly Func<CombatSpecialAttackKey?, (Action Turned, Action Removed)> _pathAudioFor;
        // 맞은 부위의 몸 덮어쓰기입니다(꼬리 보스의 꼬리만 맞힌 탄 = 꼬리 몸, 꼬리 보스 View 계획 Td.3). 없으면 늘 대상 몸입니다.
        private readonly CombatShotBodyOverride _bodyOverride;

        /// <param name="generation">사건 Presenter가 소유한 현재 재생 세대입니다. 취소마다 바뀝니다.</param>
        /// <param name="bodies">대상의 현재 표시 사실로 몸을 찾는 조회입니다. 발사 경로가 정해질 때 한 번 부릅니다.</param>
        /// <param name="effects">투사체 접촉 이펙트 창구입니다(필수).</param>
        /// <param name="pathAudioFor">경로 탄의 방향 전환과 회수에 실행할 오디오 콜백을 고릅니다. 각 콜백은 선택입니다.</param>
        /// <param name="bodyOverride">맞은 부위가 몸이 아닐 때 접촉 시각에 쓸 몸입니다(꼬리 보스의 꼬리, 꼬리 보스 View 계획 Td.3). 없으면(null) 늘 대상 몸입니다.</param>
        /// <param name="canShowStatus">공격자 자신의 상태 표시 사건인지입니다(필수, <see cref="CombatHitGate"/> 규칙 2). 피격 상태 통과 규칙(<c>CombatHitStatusPass.Passes</c>)을 넘깁니다.</param>
        internal CombatAttackPlayback(Transform projectileRoot, Func<int> generation, CombatBodyLookup bodies, CombatEffectWindow effects,
            Func<CombatSpecialAttackKey?, (Action Turned, Action Removed)> pathAudioFor, CombatShotBodyOverride bodyOverride,
            Func<CombatEvent, bool> canShowStatus)
        {
            if (projectileRoot == null) throw new ArgumentNullException(nameof(projectileRoot));
            _generation = generation ?? throw new ArgumentNullException(nameof(generation));
            _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            _flights = new CombatProjectileFlights(projectileRoot, generation);
            _gate = new CombatHitGate(_followUps, canShowStatus, _signals);
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _pathAudioFor = pathAudioFor ?? throw new ArgumentNullException(nameof(pathAudioFor));
            _bodyOverride = bodyOverride;
        }

        /// <summary>다른 공격 출처가 열려 있는지입니다. 조기 공격이 출처 수명을 덮어쓰지 않도록 사용합니다.</summary>
        internal bool HasSource => _gate.IsActive;

        /// <summary>결과 동안 남는 Gate 신호의 읽기입니다(행동 단위 연출 순서 계획 TP-5). 재생 계약(<c>ICombatEventPlayback.Signals</c>)으로 행동 계획에 넘어갑니다.</summary>
        internal ICombatSourceSignals Signals => _signals;

        /// <summary>결과 하나의 재생을 시작합니다. 공격 후속 사건 대응을 이 결과로 다시 만듭니다.</summary>
        internal void BeginResult(CombatResult result)
        {
            _gate.Clear();
            _signals.Reset();
            _contactWarnings.Clear();
            _followUps.Begin(result);
        }

        /// <summary>남은 공격 연출과 겹쳐 이 사건을 시작해도 되는지입니다. 반응·걸음 같은 다른 재생 자원은 실행 목록(<see cref="CombatPresentationPlayers"/>)이 함께 봅니다.</summary>
        internal bool CanBegin(CombatEvent item) => _gate.CanBegin(item);

        /// <summary>
        /// 그 사건이 활성 출처 공격자 자신의 상태 표시이고 대상 접촉 뒤라 전체 종료 전에 보여도 되는지입니다(Gate 규칙 2의 공격자 갈래 — 판단 원본은 Gate).
        /// 재생 계약(<c>ICombatEventPlayback.CanShowAttackerStatus</c>)으로 공격 계획의 "동작 끝" 계기가 묻습니다(행동 단위 연출 순서 계획 TP-9).
        /// </summary>
        internal bool IsAttackerStatusReady(CombatEvent item) => _gate.IsAttackerStatusReady(item);

        /// <summary>
        /// 세대가 같을 때만 그 출처가 그 대상에 처음 닿았음을 신호 기록에 남깁니다(관통 조우). 반사 숫자 같은 앞 부분 항목의 "대상 첫 접촉" 계기가 읽습니다(계획 TP-20).
        /// </summary>
        internal void MarkContacted(CombatEvent source, EntityId target, int version)
        {
            if (version == _generation()) _signals.MarkContacted(source, target);
        }

        /// <summary>세대가 같을 때만 그 출처의 탄이 처음 닿았음(관통이 아님 — 맞는 대상 모두)을 신호 기록에 남깁니다(계획 TP-20).</summary>
        internal void MarkContactedAll(CombatEvent source, int version)
        {
            if (version == _generation()) _signals.MarkContactedAll(source);
        }

        /// <summary>이 결과에서 실제 공격 히트에 대응하는 피해 대상 사건인지 확인합니다.</summary>
        internal bool IsAttackHit(CombatCharacterEvent item) =>
            HitSourceOf(item) != null;

        /// <summary>기존 후속 대응표에서 히트로 해제되는 대상의 출처만 읽습니다.</summary>
        internal CombatEvent HitSourceOf(CombatEvent item) =>
            _followUps.TryGet(item, out var followUp) && followUp.ReleasedByHit &&
            _followUps.IsHitTarget(followUp.Source, followUp.Target) ? followUp.Source : null;

        /// <summary>
        /// 활성 출처(공격·포효)가 사건 완료를 알렸고 아직 전체 종료 전인지입니다. 이때만 남은 연출(클립 끝까지)과 다음 사건이 겹칠 수 있습니다.
        /// </summary>
        internal bool AllowsOverlap => _gate.AllowsOverlap;

        /// <summary>
        /// 출처 하나의 Gate 수명을 시작합니다(조각·조립 설계 BP6). 연출 시작보다 먼저 부르고, 사건 완료는 정책(<paramref name="completion"/>)을 따라
        /// 세대가 같을 때만 전합니다. 끝은 <see cref="EndSource"/>, 시작 실패·취소는 <see cref="AbortSource"/>입니다.
        /// 어떤 출처가 언제 열리고 닫히는지는 그 사건의 조립이 정합니다(클립 공격은 <see cref="Pieces.CombatClipAttack"/>).
        /// </summary>
        public void BeginSource(CombatEvent source, EntityId actorId, CombatHitCompletion completion, Action completed, int version)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var sourceProfile = Profiler?.Of(source) ?? CombatEventProfiler.Unknown;
            _gate.Profile = sourceProfile;
#endif
            _gate.Begin(source, actorId, completion, () =>
            {
                if (version == _generation())
                    completed?.Invoke();
            });
        }

        /// <summary>출처의 연출과 자원 반환이 정상으로 끝났음을 알립니다. 아직 사건 완료 전이면 지금 알립니다. 세대가 다르면 무시합니다.</summary>
        public void EndSource(CombatEvent source, int version)
        {
            if (version != _generation()) return;
            _gate.EndAnimation(source);
        }

        /// <summary>그 출처가 아직 활성일 때만 Gate를 비웁니다. 완료를 알리지 않습니다.</summary>
        public void AbortSource(CombatEvent source) => _gate.ClearIf(source);

        /// <summary>
        /// 날고 있는 출처 발사(클립 공격)를 한 프레임 진행합니다. 다른 진행을 막지 않습니다(막기·완료는 조각 실행과 Gate, 계획 P12).
        /// </summary>
        /// <returns>이 프레임에 반응·이동 진행을 계속해도 되면 true입니다. 진행 중 콜백이 재생 세대를 바꾸면 false입니다.</returns>
        internal bool Tick(float deltaTime)
        {
            if (!_flights.HasShots)
                return true;
            if (_ticking)
                throw new InvalidOperationException("[CombatAttackPlayback] 공격 Tick을 중첩 호출할 수 없습니다.");
            int version = _generation();
            _ticking = true;
            try
            {
                return _flights.Tick(deltaTime, version);
            }
            finally
            {
                _ticking = false;
            }
        }

        /// <summary>
        /// 출처 발사(클립 공격의 발사 조각)입니다(클립 설계 5차 AC12, 계획 T29b). 목표점과 맞는 순간은 종류의 전략이 정하고
        /// (곡사 = 주 칸 중심 착탄, 직선 = 발사 높이로 올린 목표점·주 대상 몸 접촉 진행률, View 3라운드 W8),
        /// 날리기·진행·회수는 투사체 진행이 합니다. 근접은 쏘지 않아 예외입니다.
        /// <paramref name="hit"/>은 접촉마다(대상, 그 탄의 마지막 접촉인지), <paramref name="arrived"/>는 끝에 닿은 순간이며(곡사는 같은 순간, 맞음 먼저)
        /// 재생 세대가 같을 때만 부릅니다. 관통 탄은 조우마다 접촉이 하나씩입니다(관통·죽음의 손 View 설계 §3.1).
        /// </summary>
        /// <param name="shape">공격 모양입니다(특성 발동 연출 설계 TA5).</param>
        /// <param name="from">발사 지점(포구)입니다. 직선의 목표점 해석 출발점도 이 점입니다(계획 P11).</param>
        internal ICombatShot FireShot(CombatAttackShape shape, CombatAttackPresentationData settings, Vector3 from, FieldGridMapper mapper,
            Action<EntityId, bool> hit, Action arrived, int version)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _flights.Profile = Profiler?.AttackOf(shape.AttackerId) ?? CombatEventProfiler.Unknown;
#endif
            Vector3 up = mapper.WorldUp.normalized;
            // 접촉 자리가 수평 길이 없이 정해질 때의 회전입니다(공격 방향, 계획 P5).
            Quaternion attackFacing = mapper.RotationToWorld(shape.Direction);
            return CombatAttackStyles.Of(settings.Kind).FireShot(this, shape, settings, from, mapper, up, attackFacing, hit, arrived, version);
        }

        /// <summary>
        /// 범위 공격 이벤트 줄 하나의 부채꼴 발사입니다(특수 공격 동작 설계 SA4, 계획 TP-13·TP-14). 모양의 맞은 대상(<see cref="CombatAttackShape.AreaTargets"/>)마다
        /// 한 발씩 쏘고(종류마다 한 발은 <see cref="CombatAttackStyle.FireAt"/>), 접촉 집계에는 탄 하나처럼 보입니다(<see cref="CombatAreaVolleyShot"/>).
        /// </summary>
        /// <param name="locate">대상의 목표점을 보인 사실에서 찾는 입구입니다.</param>
        /// <param name="hit">접촉 집계의 이 줄 접촉 입구입니다(대상, 이 줄의 마지막 접촉인지). 탄별 표시는 접촉 집계가 대상 접촉마다 냅니다(검토 L1).</param>
        /// <exception cref="InvalidOperationException">모양이 맞은 대상을 싣지 않을 때입니다(스킬 범위 사건 51만 실음, 검토 L2).</exception>
        internal ICombatShot FireAreaShot(CombatAttackShape shape, CombatAttackPresentationData settings, Vector3 from, FieldGridMapper mapper,
            CombatAreaTargetLocator locate, Action<EntityId, bool> hit, Action arrived, int version)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            IReadOnlyList<EntityId> targets = shape.AreaTargets
                ?? throw new InvalidOperationException($"[CombatAttackPlayback] 범위 부채꼴은 맞은 대상을 싣는 모양만 쏩니다: {shape.AttackerId}");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _flights.Profile = Profiler?.AttackOf(shape.AttackerId) ?? CombatEventProfiler.Unknown;
#endif
            Vector3 up = mapper.WorldUp.normalized;
            Quaternion attackFacing = mapper.RotationToWorld(shape.Direction);
            CombatAttackStyle style = CombatAttackStyles.Of(settings.Kind);
            return CombatAreaVolleyShot.Fire(targets, locate,
                (target, floor, cell, reached, landed) =>
                    style.FireAt(this, shape, settings, from, floor, target, cell, mapper, up, attackFacing, reached, landed, version),
                hit, arrived);
        }

        /// <summary>
        /// 이 공격 연출 값의 투사체를 한 발 미리 만들어 둡니다(GC 끊김 설계 GH6, 계획 TP-6). 한 공격에 한 발이 날고 맞으면 바로 풀로 돌아와 하나면 됩니다.
        /// 투사체를 쏘지 않는 종류(근접)는 아무것도 하지 않습니다. 전투 설치 때 사건 Presenter가 부릅니다.
        /// </summary>
        internal void Prewarm(CombatAttackPresentationData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (CombatUnitAnimationRules.FiresProjectile(settings.Kind))
                _flights.Prewarm(settings.ProjectilePrefab, 1);
        }

        /// <summary>진행 중 투사체를 버리고 Gate·후속 대응을 비웁니다. 재생 세대는 호출자가 먼저 올립니다. 완료를 알리지 않습니다.</summary>
        internal void Cancel()
        {
            _gate.Clear();
            _signals.Reset();
            _followUps.Clear();
            _contactWarnings.Clear();
            _flights.Clear();
        }

        /// <summary>투사체 풀을 최종 해제합니다.</summary>
        internal void Release() => _flights.Release();

        /// <summary>
        /// 발사 때 접촉 자리가 정해지는 출처 발사(클립 원거리)의 맞음입니다(투사체 접촉 이펙트 설계 IE5). 접촉 자리에 그 공격 표시의 접촉 이펙트를 낸 뒤
        /// 맞음(해제)을 부릅니다. 늦은 접촉은 투사체 진행이 세대로 거릅니다.
        /// </summary>
        private Action ImpactThen(CombatAttackPresentationData settings, Action hit, CombatProjectileContact contact) =>
            () =>
            {
                PlayImpact(settings, contact);
                hit?.Invoke();
            };

        /// <summary>
        /// "투사체가 닿으면 무엇을 내나"의 한 곳입니다(설계 IE5, 범용 연출 구조 계획 Gd.7). 공격 칸 큐 가운데 접촉(Contact)의 Every 이펙트를 접촉 자리에 냅니다.
        /// 접촉의 Every는 이펙트만 두고 지연은 0이라(계획 P5) 조립 항목이 아니라 여기서 바로 냅니다. 자리 해석은 큐 자리 한 곳(<see cref="Pieces.CombatCuePoints.Contact"/>)입니다.
        /// 낸 이펙트의 회수는 창구 주인(사건 Presenter)이 재생 취소·해제 때 합니다(클립 이펙트 결정 Q-E4 A).
        /// </summary>
        private void PlayImpact(CombatAttackPresentationData settings, CombatProjectileContact contact)
        {
            IReadOnlyList<CombatEffectCue> effects = settings.Cues.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (!CombatPresentationCueRules.IsEveryContact(effects[i].Anchor, effects[i].ContactFilter)) continue;
                // 접촉 자리의 보정은 여기서 적용합니다(이펙트 창구 확장 계획 P3).
                Pose at = Pieces.CombatCuePoints.Apply(Pieces.CombatCuePoints.Contact(contact), effects[i]);
                _effects.Play(effects[i].Effect, at, CombatEffectPlacement.ForCue(effects[i], EntityId.Empty));
            }
        }

        /// <summary>
        /// 세대가 같을 때만 이 출처의 대상을 모두 해제합니다. 클립 공격의 해제 조각·접촉 집계가 이 입구를 씁니다
        /// (해제 순서 규칙은 <see cref="CombatContactRelease"/>·<see cref="CombatHitMoment.ReleaseThenSignal"/>).
        /// </summary>
        public void ReleaseAll(CombatEvent source, int version)
        {
            if (version == _generation()) _gate.ReleaseAll(source);
        }

        /// <summary>세대가 같을 때만 이 출처의 대상 하나를 해제합니다(투사체가 그 대상에 닿는 순간, 관통·죽음의 손 View 설계 D6).</summary>
        public void Release(CombatEvent source, EntityId target, int version)
        {
            if (version == _generation()) _gate.Release(source, target);
        }

        /// <summary>
        /// 직선 탄 하나의 접촉 목록입니다(관통·죽음의 손 View 설계 §3.1, 규칙 원본 <see cref="CombatProjectileContacts.Collect"/>). 발사 경로가 정해질 때 한 번 부릅니다.
        /// 관통이면 조우마다, 아니면 접촉 대상(주 대상, 가로채졌으면 실제로 맞은 수호자 몸, 유닛 행동 설계 P5) 하나입니다.
        /// </summary>
        private IReadOnlyList<CombatShotContact> CollectContacts(CombatAttackShape shape, Vector3 from, Vector3 to, FieldGridMapper mapper)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            return CombatProjectileContacts.Collect(shape.PiercingShot, shape.ContactTargetId, shape.DeliveryCell,
                (target, cell) => ContactProgressOf(shape, target, cell, from, to, mapper));
        }

        /// <summary>
        /// 대상 하나의 몸 접촉 진행률입니다(설계 H6). 몸 조회에 실패하면 관통 조우는 Core 조우 칸 투영, 그 밖은 종점 도착(1, 옛 주 대상 규칙)입니다.
        /// 몸과 궤적이 닿지 않으면 Core 칸 투영(설계 §6 Q3 B)이며 칸 사실이 없으면 오류입니다.
        /// </summary>
        private float ContactProgressOf(CombatAttackShape shape, EntityId target, CellCoord? cell, Vector3 from, Vector3 to, FieldGridMapper mapper)
        {
            if (target.IsEmpty)
                return 1f;
            if (!_bodies(target, out CombatBody body, out EntityKey key))
                return shape.PiercingShot != null && cell.HasValue ? ProjectCell(cell.Value, from, to, mapper) : 1f;
            // 꼬리 보스의 꼬리만 맞힌 탄은 꼬리 몸으로 접촉 시각을 구합니다(꼬리 보스 View 계획 Td.3). 일반 유닛은 덮어쓰기가 답하지 않아 그대로입니다.
            if (_bodyOverride != null && _bodyOverride(shape, target, out CombatBody part))
                body = part;
            return ContactProgress(shape, target, key.ToString(), body, cell, from, to, mapper);
        }

        private static float ProjectCell(CellCoord cell, Vector3 from, Vector3 to, FieldGridMapper mapper) =>
            CombatContactGeometry.ProjectOnSegment(CombatBody.Flatten(mapper.WorldToLocal(from)), CombatBody.Flatten(mapper.WorldToLocal(to)),
                CombatBody.Flatten(mapper.CellCenterToLocal(cell)));

        /// <summary>
        /// 접촉 시각 결정 경계입니다(설계 H5·§6 Q3). 점 투사체와 몸의 처음 닿는 진행률이고, 닿지 않으면
        /// Core가 준 접촉 칸(<paramref name="cell"/>)을 경로에 투영한 진행률입니다. 대체할 때는 진단 경고를 남기되 점 몸의 미교차는
        /// 콜라이더 없음 경고(<see cref="FieldUnitPresenter.TryGetBodyShape"/>)가 원인을 이미 알려 내지 않습니다. 경고는 진행을 바꾸지 않습니다.
        /// 몸 조회 실패는 부르는 쪽(<c>ContactProgressOf</c>)이 이미 처리했습니다(관통 조우 = Core 칸 투영, 그 밖 = 종점 도착).
        /// </summary>
        /// <param name="subject">경고에 쓸 대상 이름입니다(외형 키).</param>
        private float ContactProgress(CombatAttackShape shape, EntityId target, string subject, CombatBody body, CellCoord? cell,
            Vector3 from, Vector3 to, FieldGridMapper mapper)
        {
            Vector2 start = CombatBody.Flatten(mapper.WorldToLocal(from));
            Vector2 end = CombatBody.Flatten(mapper.WorldToLocal(to));
            if (CombatContactGeometry.TrySegmentContact(start, end, Vector2.zero, body, out float time))
                return time;
            if (!cell.HasValue)
                throw new InvalidOperationException(
                    $"[CombatAttackPlayback] 접촉 시각을 대신할 Core 접촉 칸 사실이 없습니다: 공격자 {shape.AttackerId}, 대상 {target}.");
            if (!body.IsPoint)
                WarnContact("몸·궤적 미교차", shape, target, subject, "프리팹 BoxCollider가 점유 칸을 덮는지 확인하세요");
            return CombatContactGeometry.ProjectOnSegment(start, end, CombatBody.Flatten(mapper.CellCenterToLocal(cell.Value)));
        }

        private void WarnContact(string reason, CombatAttackShape shape, EntityId target, string subject, string hint)
        {
            if (!_contactWarnings.Add((reason, subject))) return;
            Debug.LogWarning($"[CombatAttackPlayback] {reason}: 공격자 {shape.AttackerId}, 대상 {target}({subject}). " +
                $"Core가 준 접촉 칸을 경로에 투영한 시각으로 대신합니다. {hint}.");
        }

        // 공격 종류 전략에 내주는 좁은 맥락입니다(View 3라운드 W8). 모두 이 객체의 수명·계산을 그대로 넘깁니다.
        ICombatShot ICombatAttackStyleContext.FireArc(GameObject prefab, Vector3 from, Vector3 to, float duration, float height, Vector3 up,
            Vector3 spin, CombatProjectileEasing easing, Action hit, Action arrived, int version, CombatArcRotationMode rotationMode) =>
            _flights.FireArc(prefab, from, to, duration, height, up, spin, easing, hit, arrived, version, rotationMode);

        ICombatShot ICombatAttackStyleContext.FireLinear(GameObject prefab, Vector3 from, Vector3 to, float speed, Vector3 up,
            CombatProjectileEasing easing, IReadOnlyList<(float Time, Action Reached)> contacts, Action arrived, int version) =>
            _flights.FireLinear(prefab, from, to, speed, up, easing, contacts, arrived, version);

        ICombatShot ICombatAttackStyleContext.FirePath(CombatSpecialAttackKey? special, CombatShotRoute route, GameObject prefab, float speed, Vector3 up,
            CombatProjectileEasing easing, IReadOnlyList<(float Time, Action Reached)> contacts, Action arrived, int version)
        {
            var (turned, removed) = _pathAudioFor(special);
            return _flights.FirePath(prefab, route.Points, speed, up, easing, route.WithTurns(contacts, turned), arrived, version, removed);
        }

        Action ICombatAttackStyleContext.ImpactThen(CombatAttackPresentationData settings, Action hit, CombatProjectileContact contact) =>
            ImpactThen(settings, hit, contact);

        IReadOnlyList<CombatShotContact> ICombatAttackStyleContext.CollectContacts(CombatAttackShape shape, Vector3 from, Vector3 to,
            FieldGridMapper mapper) =>
            CollectContacts(shape, from, to, mapper);

        float ICombatAttackStyleContext.ContactProgress(CombatAttackShape shape, EntityId target, CellCoord cell, Vector3 from, Vector3 to,
            FieldGridMapper mapper)
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            return ContactProgressOf(shape, target, cell, from, to, mapper);
        }
    }

    /// <summary>
    /// 그 공격이 그 대상의 몸이 아닌 부위만 맞혔을 때 접촉 시각에 쓸 몸입니다(꼬리 보스의 꼬리, 꼬리 보스 View 계획 Td.3). 답하지 않으면(false) 대상 몸 그대로입니다.
    /// 부위는 Core 공개 접촉 사실만 근거입니다(결과 시작 부위 해석 <c>CombatContactParts</c>).
    /// </summary>
    internal delegate bool CombatShotBodyOverride(CombatAttackShape shape, EntityId target, out CombatBody body);
}
