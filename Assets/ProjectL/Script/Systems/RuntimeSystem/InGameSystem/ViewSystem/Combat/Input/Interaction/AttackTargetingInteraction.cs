#if UNITY_EDITOR || DEVELOPMENT_BUILD
using CombatInputProfiler = global::ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.CombatInputProfiler;
#endif
using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Tutorial;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.MovePath;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 전투 단계의 공격 조준 입력입니다(설계 §7·§21.1, W21, 계획 E2, 구조 개선 VR3).
        /// 공격 모드·행위자, 공격 범위 응답의 조준 목록, 공격 호버와 그 미리보기 요청 번호를 소유합니다.
    /// </summary>
    /// <remarks>
    /// 조준은 Core 공격 범위 응답의 조준 목록에서만 고르며 그 종류(칸·방향·전체)로 입력 방식을 정합니다. 유효 범위는 계산하지 않습니다.
    /// 범위 응답은 이후 호버 요청이 Buffer의 요청을 바꾸므로 모드 동안만 보관하고, 결과 후처리·모드 종료에서 버립니다.
    /// 명령은 Gate로 제출합니다. 미리보기는 Buffer의 최신 요청이 자기 번호일 때만 비웁니다.
    /// </remarks>
    internal sealed class AttackTargetingInteraction
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 이 기능의 계측 정의입니다. 일반 배포 빌드에서는 선언과 호출을 함께 제외합니다.
        private static readonly Unity.Profiling.ProfilerMarker _profileInteractionAttackEnter = new("Combat.Action.Interaction.Attack.Enter");
        private static readonly Unity.Profiling.ProfilerMarker _profileInteractionAttackAim = new("Combat.Action.Interaction.Attack.Aim");
        private static readonly Unity.Profiling.ProfilerMarker _profileInteractionAttackCancel = new("Combat.Action.Interaction.Attack.Cancel");
        private static readonly Unity.Profiling.ProfilerMarker _profileInteractionAttackRelease = new("Combat.Action.Interaction.Attack.Release");
        private static readonly Unity.Profiling.ProfilerMarker _profileInteractionAttackConfirm = new("Combat.Action.Interaction.Attack.Confirm");
        private static readonly Unity.Profiling.ProfilerMarker _profileInteractionAttackExit = new("Combat.Action.Interaction.Attack.Exit");
#endif

        private readonly ICombatViewBufferWriteSink _input;
        private readonly ICombatViewBufferReadSink _requests;
        // 구조물 점유 칸을 읽는 전투 상태입니다. 여러 칸 대상의 어느 칸을 눌러도 조준되게 할 때만 씁니다(BodyAimFor).
        private readonly ICombatStateBufferReadSink _state;
        private readonly ICombatPointerPicker _picker;
        // 공격 범위·영향·막힘·체력 계약입니다. 호버 칸은 호버 추적이 따로 받습니다(씬 표시 나누기 설계 DS2, 결정 Q-DS2 A).
        private readonly ICombatAttackRangeFeedback _feedback;
        private readonly CombatCommandGate _gate;
        private readonly CombatHoverTracker _hover;
        private readonly ICombatActionRejectionSink _rejections;
        // 공격 진입 가능 여부(Ready.CanAttack)와 진입 거절 이유를 읽는 가용성 조회입니다. 필수입니다(평가 C5-02).
        private readonly CombatActionAvailabilityTracker _actionAvailability;
        private AttackFailureReason? _rangeFailure;
        // 궤적 표시 의도입니다. 필수이고, 보일지는 조준 종류가 정합니다(ShowsTrajectory, 평가 C5-02).
        private readonly ICombatAttackTrajectoryFeedback _trajectory;
        // 넉백 미리보기 표시 의도입니다. 필수입니다(넉백 미리보기 결정 Q-KB4 A).
        private readonly ICombatKnockbackPreviewFeedback _knockback;
        // 공격 모드 대상(즉시 처치 대상) 표시 의도입니다. 범위 응답 동안 보이고 모드 끝·결과 재생 직전에 지웁니다(이펙트 끝 규칙 계획 TP-E16, 결정 Q-FS4 A — 호버 중 유지).
        private readonly ICombatAttackModeTargets _modeTargets;

        private bool _active;
        private int _modeGeneration;
        private EntityId _actor;
        // 취소 효과음 창구입니다(View 3라운드 W9-2 검토). 필수입니다(평가 C5-02).
        private readonly CombatInputSounds _sounds;
        private long _requestBattleId;
        private long _requestTurnSequence;

        // 조준 모드의 범위 응답(모드 수명 동안의 입력·표시 캐시, 원본은 Core Buffer)
        private int _rangeRequestNumber;
        private bool _rangeAnswered;
        private AttackAim[] _attackAims = Array.Empty<AttackAim>();
        private readonly Dictionary<CellCoord, List<AttackBlockedContact>> _rangeBlockers = new();

        // 적 정보 선택 전에 실제 위치의 사거리를 확인하는, 이동 모드의 클릭입니다.
        private (EntityId Actor, EntityId Target, CellCoord Cell, long Battle, long Revision)? _enemyClick;
        private int _enemyClickRangeRequest;

        // 호버 칸에 대한 마지막 공격 미리보기 요청 번호
        private int _hoverRequestNumber;
        // 그 요청에 실은 조준과 휩쓸기 쪽입니다. 요청 번호와 함께 비웁니다(InvalidateHoverPreview). 쪽이 null이던 요청은 답의 쪽(Core 기본)으로 채웁니다.
        private AttackAim? _hoverAim;
        private AttackSweepSide? _hoverSide;

        // 죽음의 손 휩쓸기 쪽 고르기입니다(마우스가 공격 방향의 어느 쪽인지, 2026-11-18 사용자). 모드 수명이고 범위 응답을 버릴 때 비웁니다.
        private readonly CombatSweepSideChoice _sweepSides = new();

        // 목록에 없는 칸을 눌렀을 때 그 이유를 묻는 미리보기 요청 번호입니다(하붑 View 계획 Q-HP1 A). 답이 오면 안내만 하고 호버 표시는 건드리지 않습니다.
        private int _rejectionRequestNumber;

        // 이 모드가 낸 공격 명령 번호와, 그 명령이 수락돼 결과 후처리에서 모드를 끝낼지입니다(2026-10-28 사용자 "공격 후에는 공격 모드를 자동으로 풀어줘").
        // 공격한 유닛은 더 행동할 수 없어서(Core 행동 규칙) 모드를 남기면 다른 칸 누름이 공격 거절 안내가 됩니다.
        private int _submittedAttackNumber;
        private bool _attackAccepted;

        // 고스트 공격 출처입니다(고스트 공격 설계 GA4, 계획 TP-4). 값이 있으면 그 경로로 이동했다고 보고 예상 정지 칸에서 범위·조준·궤적을 계산하고,
        // 확정은 "이동 명령 → 같은 조준 공격 명령"입니다(설계 GA2). 값이 없으면 지금처럼 확정 자리에서 공격합니다.
        private CombatGhostCandidate? _ghost;
        // 고스트 이동 제출·교체·정리 창구입니다. 입력 기능 묶음 생성 때 한 번 겁니다(BindGhostMove).
        private ICombatGhostMove _ghostMove;
        // 고스트 확정 뒤 그 이동 결과를 기다리는 후속 일입니다(설계 GA3·GA6). 모드가 끝난 뒤에도 그 결과까지 남습니다.
        private GhostFollowUp _followUp;
        // 이동만 확정했거나 이어 칠 공격이 조건에서 빠졌을 때, 실제 자리에서 공격 모드로 들어갈 행위자입니다(설계 GA6).
        private EntityId _autoEnterActor;
        private long _autoEnterBattle;
        private long _autoEnterTurn;

        // 조준 호버 그림의 지우기 목록 둘입니다(평가 C1-31). 새 호버 그림은 맞는 목록 한 곳에만 더하면 호버 표시 지우기(ClearHoverDisplay)·
        // 결과 재생 직전(ClearShotPreview)·모드 정리(ResetRangeAnswer)가 함께 따릅니다. 지울 때마다 대리자를 만들지 않도록 생성자에서 한 번 만듭니다.
        // 결과 후처리까지 남는 그림(영향 칸·막힌 벽)
        private readonly Action[] _hoverClears;
        // 결과 재생 직전에도 지우는 그림(넉백·궤적)
        private readonly Action[] _shotPreviewClears;

        internal AttackTargetingInteraction(
            ICombatViewBufferWriteSink input,
            ICombatViewBufferReadSink requests,
            ICombatStateBufferReadSink state,
            ICombatPointerPicker picker,
            ICombatAttackRangeFeedback feedback,
            ICombatHoverCellFeedback hover,
            CombatCommandGate gate, ICombatKnockbackPreviewFeedback knockback, ICombatAttackModeTargets modeTargets, CombatInputSounds sounds,
            ICombatActionRejectionSink rejections,
            ICombatAttackTrajectoryFeedback trajectory, CombatActionAvailabilityTracker actionAvailability)
        {
            _actionAvailability = actionAvailability ?? throw new ArgumentNullException(nameof(actionAvailability));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _requests = requests ?? throw new ArgumentNullException(nameof(requests));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _picker = picker ?? throw new ArgumentNullException(nameof(picker));
            _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
            _gate = gate ?? throw new ArgumentNullException(nameof(gate));
            _knockback = knockback ?? throw new ArgumentNullException(nameof(knockback));
            _modeTargets = modeTargets ?? throw new ArgumentNullException(nameof(modeTargets));
            _hover = new CombatHoverTracker(hover, CombatHoverKind.Attack);
            _sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));
            _rejections = rejections ?? throw new ArgumentNullException(nameof(rejections));
            _trajectory = trajectory ?? throw new ArgumentNullException(nameof(trajectory));
            _hoverClears = new Action[] { _feedback.ClearAffectedCells, _feedback.ClearAttackBlockers };
            _shotPreviewClears = new Action[] { _knockback.ClearKnockbackPreview, ClearTrajectory };
            InputOwner = new OwnerAdapter(this);
        }

        /// <summary>입력 기능 묶음의 공통 수명에 참여하는 창구입니다(View 2라운드 W5-1).</summary>
        internal CombatInputOwner InputOwner { get; }

        /// <summary>공격 모드인지입니다.</summary>
        internal bool IsActive => _active;

        /// <summary>현재 모드의 범위 응답을 받았는지입니다. 받기 전에는 호버 요청과 기록을 하지 않습니다.</summary>
        internal bool HasRangeAnswer => _rangeAnswered;

        internal bool HasEnemyClick => _enemyClick.HasValue;
        internal bool HasEnemyClickRangeRequest => _enemyClickRangeRequest != 0;

        internal bool TryBeginEnemyClick(in CombatInputFacts facts, EntityId target, CellCoord cell)
        {
            if (!CanCheckEnemyClick(facts) || _actionAvailability.Read(facts)?.CanAttack == false)
                return false;

            _enemyClick = (facts.SelectedActorId, target, cell, facts.BattleInstanceId, facts.QueryRevision);
            return true;
        }

        internal (EntityId Target, CombatPreviewResult Range)? CompleteEnemyClick(
            in CombatInputFacts facts, IReadOnlyList<CharacterData> characters)
        {
            if (_enemyClick is not { } click)
                return null;
            if (click.Battle != facts.BattleInstanceId || click.Revision != facts.QueryRevision
                || click.Actor != facts.SelectedActorId || !CanCheckEnemyClick(facts))
            {
                CancelEnemyClick();
                return null;
            }

            CombatActionAvailability availability = _actionAvailability.Read(facts);
            if (availability == null)
                return null;
            if (!availability.CanAttack)
            {
                CancelEnemyClick();
                return (click.Target, null);
            }

            if (_enemyClickRangeRequest == 0 || !_requests.HasPreview || _requests.Preview.Number != _enemyClickRangeRequest)
            {
                _enemyClickRangeRequest = SetRangePreview(CombatViewPreviewData.AttackRange(click.Actor));
                return null;
            }
            if (facts.PreviewAnswer is not { } answer || answer.RequestNumber != _enemyClickRangeRequest)
                return null;

            CancelEnemyClick();
            CharacterData target = CombatCharacterQueries.Find(characters, click.Target);
            bool canTarget = target is { Owner: Owner.Enemy, Area: CharacterRuntimeArea.Field }
                && !target.Health.IsDead && answer.Range is { Succeeded: true } range
                && range.AttackerId == click.Actor && IsEnemyInRange(range, target, click.Cell);
            return (click.Target, canTarget ? answer : null);
        }

        internal void CancelEnemyClick()
        {
            _enemyClick = null;
            if (_enemyClickRangeRequest == 0)
                return;
            int number = _enemyClickRangeRequest;
            _enemyClickRangeRequest = 0;
            _input.ClearPreview(number);
        }

        private bool CanCheckEnemyClick(in CombatInputFacts facts) =>
            facts.PointerTarget == CombatInputRouter.PointerTarget.Path && !facts.SelectedActorId.IsEmpty
            && facts.QueryRevision > 0 && CombatInputPolicy.CanSwitchPlayerActor(facts)
            && CombatInputPolicy.CanQueryActionAvailability(facts)
            && CombatInputPolicy.CanPreview(facts, _gate.HasPending, CombatViewPreviewKind.AttackRange);

        private static bool IsEnemyInRange(in AttackRangeResult range, CharacterData target, CellCoord cell)
        {
            if (range.AttackAims.IsEmpty || range.InRangeTargetIds.Span.IndexOf(target.EntityId) < 0)
                return false;

            if (IsReachableContact(range, cell))
                return true;
            // 여러 칸 유닛은 같은 몸의 다른 칸으로 조준할 수 있습니다. 노출된 꼬리는 몸과 별개입니다.
            return Contains(target.OccupiedCells, cell) && HasReachableContact(range, target.OccupiedCells);
        }

        private static bool HasReachableContact(in AttackRangeResult range, IReadOnlyList<CellCoord> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (IsReachableContact(range, cells[i]))
                    return true;
            }
            return false;
        }

        private bool HasReachableGhostEnemy(in AttackRangeResult range, IReadOnlyList<CharacterData> characters)
        {
            if (!range.Succeeded || range.AttackAims.IsEmpty || range.InRangeTargetIds.IsEmpty)
                return false;

            CombatStateData state = _state.HasBattle ? _state.Current : null;
            foreach (EntityId id in range.InRangeTargetIds.Span)
            {
                CharacterData target = CombatCharacterQueries.Find(characters, id);
                if (target is { Owner: Owner.Enemy, Area: CharacterRuntimeArea.Field } && !target.Health.IsDead
                    && (HasReachableContact(range, target.OccupiedCells)
                        || (TailBossGeometry.TryGetExposedTail(state?.TailBossPattern, target.ToFacts(), out CellCoord tail)
                            && IsReachableContact(range, tail))))
                    return true;
            }

            if (state != null)
            {
                foreach (StructureCombatFacts structure in state.Structures)
                {
                    if (structure.Owner == Owner.Enemy && !structure.IsDestroyed
                        && range.InRangeTargetIds.Span.IndexOf(structure.EntityId) >= 0
                        && HasReachableContact(range, structure.OccupiedCells))
                        return true;
                }
            }
            return false;
        }

        private static bool IsReachableContact(in AttackRangeResult range, CellCoord cell)
        {
            if (range.RangeCells.Span.IndexOf(cell) < 0)
                return false;
            foreach (AttackBlockedContact contact in range.BlockedContacts)
            {
                if (contact.Phase == AttackOcclusionPhase.Direct && contact.Contact == cell)
                    return false;
            }
            ReadOnlySpan<AttackAim> aims = range.AttackAims.Span;
            if (aims[0].Kind != AttackAimKind.Cell)
                return true;
            foreach (AttackAim aim in aims)
            {
                if (aim.Kind == AttackAimKind.Cell && aim.Cell == cell)
                    return true;
            }
            return false;
        }

        /// <summary>카우보이는 조준 가능한 아군을 누르면 끌어옵니다. 범위 응답을 기다리는 동안에도 선택을 유지합니다.</summary>
        internal bool KeepsAllyClickForPull(IReadOnlyList<CharacterData> characters, CellCoord cell) =>
            CombatCharacterQueries.Find(characters, _actor)?.CharacterKey == EntityKey.Unit_Cowboy
            && (!_rangeAnswered || AimFor(characters, cell).HasValue);

        /// <summary>고스트 자리에서 공격하는 모드인지입니다(고스트 공격 설계 GA4).</summary>
        internal bool IsGhost => _active && _ghost.HasValue;

        /// <summary>고스트 이동 창구를 겁니다. 입력 기능 묶음 생성 때 한 번 부릅니다.</summary>
        internal void BindGhostMove(ICombatGhostMove ghostMove)
        {
            if (_ghostMove != null) throw new InvalidOperationException("고스트 이동 창구는 한 번만 겁니다.");
            _ghostMove = ghostMove ?? throw new ArgumentNullException(nameof(ghostMove));
        }

        /// <summary>
        /// 승인된 고스트로 공격 모드에 들어갈 수 있는지입니다. 고른 행위자가 그 고스트의 행위자이고, 이전 고스트의 이동 결과를 기다리지 않으며,
        /// 이동 뒤 공격 범위를 물을 수 있어야 합니다(튜토리얼 이동 연습 단계는 묻지 못해 지금처럼 클릭 이동만 합니다, 계획 TP-1·TP-8).
        /// 이동 뒤 공격 자격(비용·무장 해제 등)은 Core 범위 응답이 답합니다.
        /// </summary>
        internal bool CanEnterGhost(in CombatInputFacts facts, in CombatGhostCandidate ghost)
        {
            return _ghostMove != null && !_followUp.IsArmed && ghost.IsInitialized && ResolveActor(facts) == ghost.ActorId
                && CombatInputPolicy.CanPreview(facts, _gate.HasPending, CombatViewPreviewKind.MoveAttackRange);
        }

        /// <summary>고스트 자리에서 공격 모드에 들어가 이동 뒤 공격 범위를 묻습니다(설계 GA4 b.4). 호출자가 먼저 <see cref="CanEnterGhost"/>를 봅니다.</summary>
        internal void EnterGhost(in CombatInputFacts facts, in CombatGhostCandidate ghost)
        {
            Enter(facts, ghost.ActorId, ghost);
        }

        /// <summary>
        /// 이동 입력이 고스트를 끝냈습니다(후보 교체·정리·제출). 고스트 모드면 고스트를 다시 버리지 않고 모드만 끝냅니다.
        /// 고스트 모드가 아니면 아무것도 하지 않습니다.
        /// </summary>
        internal void GhostEnded()
        {
            if (IsGhost)
                Exit(keepGhostCandidate: true);
        }

        /// <summary>
        /// 공격 모드에 들어갈 수 있는지입니다. 현재 키의 Ready.CanAttack도 요구합니다.
        /// 들어갈 수 있을 때만 호출자가 다른 소유자의 표시를 정리한 뒤 <see cref="Enter"/>를 부릅니다.
        /// </summary>
        internal bool CanEnter(in CombatInputFacts facts, out EntityId actor)
        {
            actor = ResolveActor(facts);
            return !actor.IsEmpty && CombatInputPolicy.CanPreview(facts, _gate.HasPending, CombatViewPreviewKind.AttackRange)
                && _actionAvailability.Read(facts)?.CanAttack == true;
        }

        /// <summary>실제 진입 시도에서만 현재 Core 불가 이유를 알립니다. 버튼 갱신/대기 응답에서는 호출하지 않습니다.</summary>
        internal void NotifyEntryRejected(in CombatInputFacts facts)
        {
            if (ResolveActor(facts).IsEmpty || !CombatInputPolicy.CanPreview(facts, _gate.HasPending, CombatViewPreviewKind.AttackRange))
                return;
            CombatActionAvailability availability = _actionAvailability.Read(facts);
            if (availability != null && !availability.CanAttack)
                _rejections.AttackRejected(availability.AttackFailure);
        }

        /// <summary>이전 공격 모드를 정리하고 새 행위자로 모드에 들어가 범위를 요청합니다.</summary>
        internal void Enter(in CombatInputFacts facts, EntityId actor, CombatPreviewResult range = null) =>
            Enter(facts, actor, null, range);

        private void Enter(in CombatInputFacts facts, EntityId actor, CombatGhostCandidate? ghost, CombatPreviewResult range = null)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileInteractionAttackEnterSample = _profileInteractionAttackEnter.Auto();
#endif

            int generation = ++_modeGeneration;
            Exit(generation);
            if (generation != _modeGeneration)
                return;
            _hover.Clear();
            if (generation != _modeGeneration)
                return;
            _active = true;
            _actor = actor;
            _ghost = ghost;
            _autoEnterActor = EntityId.Empty;
            _submittedAttackNumber = 0;
            _attackAccepted = false;
            _requestBattleId = facts.BattleInstanceId;
            _requestTurnSequence = facts.ControllerTurnSequence;
            // 궤적은 고스트 칸에서 출발합니다(설계 GA4 b.7). 고스트가 아니면 덮어쓰기를 지웁니다.
            _trajectory.SetAttackOrigin(actor, ghost?.Stop);
            if (generation != _modeGeneration)
                return;
            if (range == null)
                RequestRange(facts);
            else
                ApplyRangeAnswer(range);
        }

        internal void PointerMoved(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, float screenX, float screenY)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileInteractionAttackAimSample = _profileInteractionAttackAim.Auto();
#endif

            if (!_active)
                return;

            if (!CanShowHealthPreview(facts))
                _feedback.ClearAttackHealthPreview();

            if (!_picker.TryPickPoint(screenX, screenY, out CellCoord cell, out float gridX, out float gridY))
            {
                _sweepSides.ClearPointer();
                _hover.Clear();
                ClearHoverDisplay();
                InvalidateHoverPreview();
                return;
            }

            _sweepSides.SetPointer(gridX, gridY);
            // 같은 칸이어도 마우스가 공격 방향 줄을 넘어 휩쓸기 쪽이 바뀌면 그 쪽으로 다시 묻습니다(호버 칸·상태는 그대로).
            bool sameCell = _hover.HasHover && _hover.Cell == cell;
            if (sameCell && !HasSweepSideMoved(characters))
                return;

            if (!sameCell)
                _hover.Set(cell, CombatHoverState.Neutral);
            RequestHoverForCell(facts, characters, cell);
        }

        internal void Cancel(IReadOnlyList<CharacterData> characters)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileInteractionAttackCancelSample = _profileInteractionAttackCancel.Auto();
#endif

            // 부르는 곳은 Buffer 캐릭터 목록을 늘 넘깁니다(평가 C5-02).
            var selected = !_active ? null : CombatCharacterQueries.Find(characters, _actor);
            if (selected != null)
                _sounds.Play(UnitEvent.UnitCancel, _sounds.PresetOf(UnitEvent.UnitCancel, selected));
            Exit();
        }

        internal void SelectReleased(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, float screenX, float screenY)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileInteractionAttackReleaseSample = _profileInteractionAttackRelease.Auto();
#endif

            if (_active && _picker.TryPickPoint(screenX, screenY, out CellCoord cell, out float gridX, out float gridY))
            {
                _sweepSides.SetPointer(gridX, gridY);
                if (_ghost.HasValue)
                    ReleaseInGhost(facts, characters, cell);
                else
                    SubmitTarget(facts, characters, cell);
            }
            else if (_active && _rangeAnswered)
                NotifyRejectedTarget(facts);
        }

        /// <summary>
        /// 자기 요청의 응답이면 반영하고 true입니다. 범위 응답이면 조준 목록·범위을 보관·표시하고,
        /// 호버 요청의 응답이면 가능 여부·영향 칸을 표시합니다. 거절 응답은 표시만 비웁니다(정상 Core 결과).
        /// </summary>
        internal bool PreviewAnswered(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters)
        {
            CombatPreviewResult answer = facts.PreviewAnswer;
            if (!_active || answer == null || !_requests.HasPreview || _requests.Preview.Number != answer.RequestNumber)
                return false;

            if (!_rangeAnswered && _rangeRequestNumber != 0 && answer.RequestNumber == _rangeRequestNumber)
            {
                // 실습에서는 사거리 내 적이 없어도 고스트 칸의 확정 조작을 이어갑니다.
                if (IsGhost && facts.CombatInputRestriction != TutorialCombatInputRestriction.GhostConfirm
                    && answer.Move is { CanMove: true } && answer.Range is { } range
                    && !HasReachableGhostEnemy(range, characters))
                {
                    Exit(keepGhostCandidate: true);
                    if (!range.Succeeded)
                        _rejections.AttackRejected(range.FailureReason);
                    return true;
                }

                ApplyRangeAnswer(answer);
                // 범위를 받기 전부터 올려 둔 칸이 있으면 이제 그 칸을 요청한다.
                if (_hover.HasHover)
                    RequestHoverForCell(facts, characters, _hover.Cell);
                return true;
            }

            if (_rejectionRequestNumber != 0 && answer.RequestNumber == _rejectionRequestNumber)
            {
                ApplyRejectionAnswer(facts, answer);
                return true;
            }

            if (_hoverRequestNumber == 0 || answer.RequestNumber != _hoverRequestNumber)
                return false;

            if (_hover.HasHover && answer.Attack.HasValue && answer.Attack.Value.AttackerId == _actor)
                ApplyAttackAnswer(facts, characters, answer.Attack.Value);
            else
            {
                ClearHoverDisplay();
                _hover.SetStateIfHovered(CombatHoverState.Invalid);
                InvalidateHoverPreview();
            }
            return true;
        }

        /// <summary>
        /// 결과 재생 전에 상세 응답과 예상 체력만 무효화하고 모드·범위·명령을 유지합니다.
        /// 궤적·넉백 미리보기는 지웁니다(<see cref="ClearShotPreview"/>) — 실제 발사체·밀림 재생 위에 겹치지 않게 합니다.
        /// 공격 모드 대상 표시도 지웁니다. 모드가 남으면 결과 후처리의 새 범위 응답이 다시 보입니다.
        /// </summary>
        internal void BeforeResult()
        {
            CancelEnemyClick();
            if (!_active)
                return;
            InvalidateHoverPreview();
            ClearShotPreview();
            _modeTargets.ClearAttackModeTargets();
        }

        /// <summary>
        /// 결과를 그린 직후(후처리 전) 명령 결과를 받습니다. 이 모드가 낸 공격 명령이 수락됐으면 후처리(<see cref="AfterResult"/>)에서 모드를 끝내도록 표시합니다.
        /// 거절이면 그 번호만 잊고 모드를 남겨 다시 고를 수 있게 합니다. 다른 결과는 무시합니다.
        /// </summary>
        internal void CommandResolved(CombatResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _followUp.Resolve(result);
            if (!_active || _submittedAttackNumber == 0
                || result.Kind != CombatProcessingKind.Command || result.CommandNumber != _submittedAttackNumber)
                return;
            _submittedAttackNumber = 0;
            _attackAccepted = result.Accepted;
        }

        /// <summary>
        /// 결과 후처리: 이 모드의 공격이 수락됐거나 행위자·Layer가 맞지 않으면 모드를 끝내고, 남은 모드는 보관한 범위 응답을 버리고 새 번호로 다시 요청합니다.
        /// 이전 행위자로는 재요청하지 않습니다.
        /// </summary>
        internal void AfterResult(in CombatInputFacts facts)
        {
            if (!_active)
                return;

            if (_attackAccepted || !IsModeStillValid(facts))
            {
                Exit();
                return;
            }

            ClearOwnedPreview();
            _hoverRequestNumber = 0;
            _rejectionRequestNumber = 0;
            ResetRangeAnswer();
            _hover.SetStateIfHovered(CombatHoverState.Neutral);
            RequestRange(facts);
        }

        /// <summary>공격 모드·범위·영향 칸·공격 호버·자기 미리보기를 정리합니다. 모드가 아니면 아무것도 하지 않습니다.</summary>
        internal void Exit(bool keepGhostCandidate = false)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileInteractionAttackExitSample = _profileInteractionAttackExit.Auto();
#endif

            Exit(++_modeGeneration, keepGhostCandidate);
        }

        private void Exit(int generation, bool keepGhostCandidate = false)
        {
            CancelEnemyClick();
            if (!_active)
                return;

            // 공격 가능한 적이 없으면 승인된 이동 후보를 클릭 이동으로 돌려줍니다. 다른 취소에서는 후보도 정리합니다.
            bool dropGhost = _ghost.HasValue && !keepGhostCandidate;
            _active = false;
            _actor = EntityId.Empty;
            _ghost = null;
            _submittedAttackNumber = 0;
            _attackAccepted = false;
            // 외부 표시 콜백 전에 옛 요청을 놓습니다. 콜백에서 열린 새 공격 수명은 옛 정리가 건드리지 않습니다.
            ClearOwnedPreview();
            _rangeRequestNumber = 0;
            _hoverRequestNumber = 0;
            _rejectionRequestNumber = 0;
            CleanupErrors.RunAll("[AttackTargetingInteraction] 공격 정리 중 실패했습니다.",
                () => ResetRangeAnswer(generation),
                () =>
                {
                    if (generation == _modeGeneration)
                        _hover.Clear();
                },
                () =>
                {
                    if (generation == _modeGeneration)
                        _trajectory.SetAttackOrigin(EntityId.Empty, null);
                },
                () =>
                {
                    if (dropGhost)
                        _ghostMove?.CancelGhost();
                });
        }

        /// <summary>현재 모드의 범위를 요청하고 번호를 기억합니다. 응답을 받기 전까지 호버 요청·기록을 하지 않습니다.</summary>
        private void RequestRange(in CombatInputFacts facts)
        {
            CombatViewPreviewData range = _ghost.HasValue
                ? CombatViewPreviewData.MoveAttackRange(_actor, _ghost.Value.Path)
                : CombatViewPreviewData.AttackRange(_actor);

            _rangeRequestNumber = CombatInputPolicy.CanPreview(facts, _gate.HasPending, range.Kind)
                ? SetRangePreview(range)
                : 0;
        }

        private int SetRangePreview(in CombatViewPreviewData range)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return CombatInputProfiler.SetPreview(_input, range);
#else
            return _input.SetPreview(range);
#endif
        }

        private void ApplyRangeAnswer(CombatPreviewResult answer)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profilePreview = CombatInputProfiler.Apply(CombatViewPreviewKind.AttackRange).Auto();
#endif

            // 고스트 이동이 지금 사실로 더는 안 되면(이동 뒤 공격 응답의 이동 견적 실패) 고스트를 버리고 이동 모드로 돌아갑니다.
            if (_ghost.HasValue && answer.Move.HasValue && !answer.Move.Value.CanMove)
            {
                _rejections.MovementRejected(answer.Move.Value.FailureReason);
                Exit();
                return;
            }

            _rangeAnswered = true;
            _rangeFailure = answer.Range?.FailureReason;
            _rangeBlockers.Clear();
            if (answer.Range.HasValue && answer.Range.Value.Succeeded)
            {
                AttackRangeResult range = answer.Range.Value;
                _attackAims = range.AttackAims.ToArray();
                foreach (var contact in range.BlockedContacts)
                {
                    if (contact.Phase != AttackOcclusionPhase.Direct)
                        continue;
                    if (!_rangeBlockers.TryGetValue(contact.Contact, out var contacts))
                        _rangeBlockers.Add(contact.Contact, contacts = new List<AttackBlockedContact>());
                    contacts.Add(contact);
                }
                _feedback.ShowRangeCells(ReachableRangeCells(range.RangeCells.Span),
                    ReachableRangeCells(range.BasicAttackCells.Span));
                // 즉시 처치 대상의 판정 원본은 Core 범위 응답입니다. 그대로 넘기고, 무엇을 낼지는 특성 외형이 정합니다(마무리 사격 FS-b).
                _modeTargets.ShowAttackModeTargets(_actor, range.InstantDefeatTargetIds);
                return;
            }

            // 범위 응답이 실패면 고를 수 있는 것이 없다. 표시만 비운다.
            _attackAims = Array.Empty<AttackAim>();
            _feedback.ClearRangeCells();
            _modeTargets.ClearAttackModeTargets();
        }

        // 직접 전달이 막힌 칸을 범위 표시에서 뺍니다. 조준별 광역 피해 범위는 상세 응답의 AffectedCells를 따릅니다.
        private IReadOnlyList<CellCoord> ReachableRangeCells(ReadOnlySpan<CellCoord> cells)
        {
            if (_rangeBlockers.Count == 0)
                return cells.ToArray();

            var reachable = new List<CellCoord>(cells.Length);
            foreach (CellCoord cell in cells)
            {
                if (!_rangeBlockers.ContainsKey(cell))
                    reachable.Add(cell);
            }
            return reachable;
        }

        private void ApplyAttackAnswer(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, AttackPreview attack)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profilePreview = CombatInputProfiler.Apply(CombatViewPreviewKind.Attack).Auto();
#endif

            // 휩쓸기 쪽이 지금 마우스 쪽과 다르면 이 답은 보이지 않고 그 쪽으로 다시 묻습니다(옛 쪽 화살표가 한 번 보였다 바뀌지 않게).
            if (ResendForSweepSide(facts, characters, attack))
                return;

            if (attack.CanAttack)
            {
                var cells = attack.AffectedCells.ToArray();
                // 연쇄 폭발이 맞히는 칸도 영향 칸으로 보입니다. 범위는 Core가 폭발마다 주는 칸 그대로입니다(가시 폭탄 Phase 4 D4).
                if (attack.ThornBombExplosions.Count > 0)
                    cells = cells.Concat(attack.ThornBombExplosions.SelectMany(explosion => explosion.BlastCells)).Distinct().ToArray();
                _feedback.ShowAffectedCells(cells, attack.Pull, closeOutline: attack.ProjectedCategory.Key == CategoryKey.Cannon);
            }
            else
                _feedback.ClearAffectedCells();

            _hover.SetStateIfHovered(attack.CanAttack ? CombatHoverState.Valid : CombatHoverState.Invalid);
            _feedback.ShowAttackBlockers(attack.BlockedContacts);

            // 궤적: 가능 응답은 끝까지, 불가 응답은 막힘 증거가 있을 때만 막힘으로(공격 궤적 설계 TJ5). 끊는 위치·모양은 표시가 정한다.
            if (!ShowsTrajectory)
                ClearTrajectory();
            else if (attack.CanAttack)
                _trajectory.ShowAttackTrajectory(_actor, attack);
            else if (attack.BlockedContacts.Count > 0)
                _trajectory.ShowBlockedAttackTrajectory(_actor, _hover.Cell, attack.BlockedContacts);
            else
                ClearTrajectory();

            // 결과 예상(체력·넉백)은 같은 조건 하나로 보입니다. 결과 재생 중에도 미리보기 답은 오므로, 재생 중에는 그리지 않아
            // 움직이는 유닛 위에 화살표가 겹치지 않게 합니다(넉백 미리보기 결정 Q-KBb1 A). 넉백은 이 요청을 보낼 때 이미 지웠습니다.
            if (attack.CanAttack && CanShowHealthPreview(facts))
            {
                _feedback.ShowAttackHealthPreview(attack);
                _knockback.ShowKnockbackPreview(attack);
            }
            else
                InvalidateHoverPreview();
        }

        /// <summary>범위 응답을 받은 뒤에만 호버 칸의 공격 미리보기를 요청합니다. 목록에 없으면 불가로 표시합니다.</summary>
        private void RequestHoverForCell(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
            InvalidateHoverPreview();
            ClearHoverDisplay();
            // 범위 응답을 받은 뒤에만 고를 수 있다.
            if (!_rangeAnswered)
                return;
            // 고스트 자리에서는 유닛·구조물이 있는 칸만 공격으로 받습니다. 빈 칸은 다른 목적지 고르기라 미리보지 않습니다(계획 TP-2).
            if (_ghost.HasValue && !IsGhostTargetCell(characters, cell))
            {
                _hover.SetStateIfHovered(CombatHoverState.Neutral);
                return;
            }

            AttackAim? aim = AimFor(characters, cell);
            // 불가 조준은 상세 미리보기를 요청하지 않는다. 범위 응답의 해당 접촉 증거만 표시한다(막힌 궤적 포함).
            // 여러 칸 대상의 다른 칸으로 조준을 옮겼으면(IsBodyAim) 누른 칸의 막힘 증거는 보이지 않는다 — 그 조준의 답이 그림을 정한다.
            if (!IsBodyAim(aim, cell) && _rangeBlockers.TryGetValue(cell, out var contacts))
            {
                _feedback.ShowAttackBlockers(contacts);
                if (ShowsTrajectory)
                    _trajectory.ShowBlockedAttackTrajectory(_actor, cell, contacts);
            }

            if (!aim.HasValue)
            {
                _hover.SetStateIfHovered(CombatHoverState.Invalid);
                return;
            }

            AttackSweepSide? side = SweepSideFor(characters, aim.Value);
            CombatViewPreviewData preview = _ghost.HasValue
                ? CombatViewPreviewData.MoveAttack(_actor, _ghost.Value.Path, aim.Value, side)
                : CombatViewPreviewData.Attack(_actor, aim.Value, side);
            if (CombatInputPolicy.CanPreview(facts, _gate.HasPending, preview.Kind))
            {
                DropRejectionRequest(facts);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                _hoverRequestNumber = CombatInputProfiler.SetPreview(_input, preview);
#else
                _hoverRequestNumber = _input.SetPreview(preview);
#endif
                _hoverAim = aim;
                _hoverSide = side;
            }
        }

        /// <summary>
        /// 지금 마우스로 고른 휩쓸기 쪽입니다(<see cref="CombatSweepSideChoice"/>). 행위자 앵커가 없으면 null(Core 기본 Right)입니다.
        /// 미리보기와 명령이 같이 불러, 마지막 미리보기와 제출이 같은 쪽을 씁니다(Core → View 인계).
        /// </summary>
        private AttackSweepSide? SweepSideFor(IReadOnlyList<CharacterData> characters, AttackAim aim)
        {
            return TryGetAttackOrigin(characters, out CellCoord origin) ? _sweepSides.Choose(aim, origin) : null;
        }

        /// <summary>지금 호버 요청이 있고, 지금 마우스로 고른 휩쓸기 쪽이 그 요청(또는 그 답)의 쪽과 다른지입니다.</summary>
        private bool HasSweepSideMoved(IReadOnlyList<CharacterData> characters) =>
            _hoverAim.HasValue && SweepSideFor(characters, _hoverAim.Value) != _hoverSide;

        /// <summary>
        /// 휩쓸기가 실린 답이면 그 조준의 공격 방향을 배웁니다. 지금 마우스 쪽이 답의 쪽과 다르면 그 쪽으로 다시 묻고 true입니다(이 답은 보이지 않음).
        /// 이미 그 쪽으로 물었는데 답이 다른 쪽이면 다시 묻지 않고 답을 그대로 보입니다(되풀이 막기). 쪽 없이 물은 요청은 답의 쪽으로 채웁니다.
        /// </summary>
        private bool ResendForSweepSide(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, AttackPreview attack)
        {
            AttackSweepSnapshot sweep = attack.Sweep;
            if (sweep == null || !_hoverAim.HasValue)
                return false;

            _sweepSides.Learn(_hoverAim.Value, sweep);
            AttackSweepSide? side = SweepSideFor(characters, _hoverAim.Value);
            if (side.HasValue && side != sweep.Side && side != _hoverSide)
            {
                RequestHoverForCell(facts, characters, _hover.Cell);
                return true;
            }

            if (!_hoverSide.HasValue)
                _hoverSide = sweep.Side;
            return false;
        }

        private void SubmitTarget(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileInteractionAttackConfirmSample = _profileInteractionAttackConfirm.Auto();
#endif

            // 범위 응답을 받기 전에는 무엇을 고를 수 있는지 모르므로 기록하지 않는다.
            if (_actor.IsEmpty || !_rangeAnswered)
            {
                if (!CanShowHealthPreview(facts))
                    _feedback.ClearAttackHealthPreview();
                return;
            }

            AttackAim? aim = AimFor(characters, cell);
            if (aim.HasValue)
            {
                int number = _gate.TrySubmit(facts, CombatViewCommandData.Attack(_actor, aim.Value, _requestBattleId, _requestTurnSequence,
                    SweepSideFor(characters, aim.Value)));
                if (number > 0)
                {
                    _submittedAttackNumber = number;
                    InvalidateHoverPreview();
                }
                else if (!CanShowHealthPreview(facts))
                {
                    _feedback.ClearAttackHealthPreview();
                }
            }
            else
            {
                InvalidateHoverPreview();
                if (!TryRequestRejectionReason(facts, cell))
                    NotifyRejectedTarget(facts);
            }
        }

        /// <summary>
        /// 칸 조준에서 목록에 없는 칸을 눌렀을 때 그 칸의 공격 미리보기로 이유를 한 번 묻습니다(하붑 View 계획 Q-HP1 A). Core가 막힌 칸을 범위와 목록에서 빼서,
        /// 묻지 않으면 일반 문구만 나옵니다. 조준 목록이 비었으면 종류를 알 수 없지만, 구름 때문에 범위가 모두 막힌 경우이므로 칸으로 묻습니다(다른 종류면 Core가 다른 이유로 답합니다).
        /// 물을 수 없으면 false이고 부르는 쪽이 바로 일반 안내를 냅니다.
        /// </summary>
        private bool TryRequestRejectionReason(in CombatInputFacts facts, CellCoord cell)
        {
            bool asksCell = _attackAims.Length == 0 ? _rangeFailure == AttackFailureReason.None : _attackAims[0].Kind == AttackAimKind.Cell;
            if (!asksCell)
                return false;

            CombatViewPreviewData preview = _ghost.HasValue
                ? CombatViewPreviewData.MoveAttack(_actor, _ghost.Value.Path, AttackAim.ForCell(cell))
                : CombatViewPreviewData.Attack(_actor, AttackAim.ForCell(cell));
            if (!CombatInputPolicy.CanPreview(facts, _gate.HasPending, preview.Kind))
                return false;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _rejectionRequestNumber = CombatInputProfiler.SetPreview(_input, preview);
#else
            _rejectionRequestNumber = _input.SetPreview(preview);
#endif
            return true;
        }

        /// <summary>
        /// 답을 받기 전의 이유 요청을 호버 요청이 덮기 직전에 놓습니다(슬롯에는 요청이 하나뿐이라 답이 오지 않습니다). 클릭이 조용히 지나가지 않게 일반 안내를 냅니다.
        /// </summary>
        private void DropRejectionRequest(in CombatInputFacts facts)
        {
            if (_rejectionRequestNumber == 0)
                return;
            _rejectionRequestNumber = 0;
            NotifyRejectedTarget(facts);
        }

        /// <summary>
        /// 이유 요청의 답입니다. 하붑으로 막혔으면 그 안내를, 다른 이유면 지금까지처럼 일반 안내를 냅니다. 사거리 밖처럼 안내 표가 모르는 이유가 조용히 지나가지 않게 합니다.
        /// </summary>
        private void ApplyRejectionAnswer(in CombatInputFacts facts, CombatPreviewResult answer)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var previewSample = CombatInputProfiler.Apply(CombatViewPreviewKind.Attack).Auto();
#endif

            _rejectionRequestNumber = 0;
            _input.ClearPreview(answer.RequestNumber);
            bool haboob = answer.Attack.HasValue && answer.Attack.Value.AttackerId == _actor
                && answer.Attack.Value.FailureReason == AttackFailureReason.HaboobDesignationBlocked;
            if (!haboob)
                NotifyRejectedTarget(facts);
            else if (CombatInputPolicy.CanSubmit(facts, _gate.HasPending, CombatViewCommandKind.Attack))
                _rejections.AttackRejected(AttackFailureReason.HaboobDesignationBlocked);
        }

        private void NotifyRejectedTarget(in CombatInputFacts facts)
        {
            if (_rangeFailure.HasValue && CombatInputPolicy.CanSubmit(facts, _gate.HasPending, CombatViewCommandKind.Attack))
                _rejections.AttackRejected(_rangeFailure.Value != AttackFailureReason.None ? _rangeFailure.Value :
                    AttackFailureReason.InvalidAttackAim);
        }

        /// <summary>
        /// 공격 범위 응답의 조준 목록에서 칸에 맞는 조준을 고릅니다(설계 §21.1).
        /// 칸 조준이면 같은 칸, 없으면 그 칸을 차지한 여러 칸 대상의 목록 칸(<see cref="BodyAimFor"/>),
        /// 방향 조준이면 행위자 → 칸 각도에 가장 가까운 목록 방향, 전체 조준이면 그 하나입니다.
        /// 목록에 맞는 것이 없으면 null입니다. 미리보기(호버)와 명령(뗌)이 같이 불러, 보인 조준과 낸 조준이 같습니다.
        /// </summary>
        private AttackAim? AimFor(IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
            if (_attackAims.Length == 0)
                return null;

            switch (_attackAims[0].Kind)
            {
                case AttackAimKind.All:
                    return _attackAims[0];
                case AttackAimKind.Cell:
                    for (int i = 0; i < _attackAims.Length; i++)
                    {
                        if (_attackAims[i].Kind == AttackAimKind.Cell && _attackAims[i].Cell == cell)
                            return _attackAims[i];
                    }

                    return BodyAimFor(characters, cell);
                case AttackAimKind.Direction:
                    return TryGetAttackOrigin(characters, out CellCoord anchor) ? NearestDirectionAim(anchor, cell) : null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// 칸 조준에서 누른 칸이 목록에 없을 때, 그 칸을 차지한 여러 칸 대상(살아 있는 필드 캐릭터, 없으면 부서지지 않은 구조물)의
        /// 다른 점유 칸 중 목록에 있는 칸으로 조준합니다(2026-11-23 사용자 "일부분이라도 사거리에 들어올 때 대상의 어떤 부분을 고르더라도 작동").
        /// 그런 칸이 여럿이면 누른 칸에 가장 가까운 칸, 거리가 같으면 목록(Core 칸 순서) 앞의 것입니다. 없으면 null입니다.
        /// 고를 수 있는지는 여전히 Core 목록만 정합니다 — View는 누른 칸을 같은 대상의 목록 칸으로 옮길 뿐입니다.
        /// 꼬리 보스의 드러난 꼬리 칸은 점유 칸이 아니고 몸과 다른 부위라(<see cref="TailBossGeometry"/>) 잇지 않습니다.
        /// </summary>
        private AttackAim? BodyAimFor(IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
            IReadOnlyList<CellCoord> body = CombatCharacterQueries.FindAnyAt(characters, cell)?.OccupiedCells ?? StructureCellsAt(cell);
            if (body == null || body.Count < 2)
                return null;

            AttackAim? best = null;
            long bestDistance = long.MaxValue;
            for (int i = 0; i < _attackAims.Length; i++)
            {
                AttackAim aim = _attackAims[i];
                if (aim.Kind != AttackAimKind.Cell || aim.Cell is not CellCoord aimCell || !Contains(body, aimCell))
                    continue;

                long dx = (long)aimCell.X - cell.X;
                long dy = (long)aimCell.Y - cell.Y;
                long distance = (dx * dx) + (dy * dy);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = aim;
                }
            }

            return best;
        }

        /// <summary>그 칸을 차지한 부서지지 않은 구조물의 점유 칸입니다. 전투가 없거나 그런 구조물이 없으면 null입니다.</summary>
        private IReadOnlyList<CellCoord> StructureCellsAt(CellCoord cell)
        {
            CombatStateData state = _state.HasBattle ? _state.Current : null;
            if (state == null)
                return null;

            IReadOnlyList<StructureCombatFacts> structures = state.Structures;
            for (int i = 0; i < structures.Count; i++)
            {
                StructureCombatFacts structure = structures[i];
                if (!structure.IsDestroyed && Contains(structure.OccupiedCells, cell))
                    return structure.OccupiedCells;
            }

            return null;
        }

        /// <summary>칸 조준이 누른 칸이 아니라 같은 대상의 다른 칸으로 옮겨졌는지입니다(<see cref="BodyAimFor"/>).</summary>
        private static bool IsBodyAim(AttackAim? aim, CellCoord cell) =>
            aim.HasValue && aim.Value.Kind == AttackAimKind.Cell && aim.Value.Cell != cell;

        private static bool Contains(IReadOnlyList<CellCoord> cells, CellCoord cell)
        {
            if (cells == null)
                return false;
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == cell)
                    return true;
            }

            return false;
        }

        private AttackAim? NearestDirectionAim(CellCoord origin, CellCoord cell)
        {
            int dx = cell.X - origin.X;
            int dy = cell.Y - origin.Y;
            if (dx == 0 && dy == 0)
                return null;

            double pointer = Math.Atan2(dy, dx);
            AttackAim? best = null;
            double bestDelta = double.MaxValue;
            for (int i = 0; i < _attackAims.Length; i++)
            {
                AttackAim aim = _attackAims[i];
                if (aim.Kind != AttackAimKind.Direction || !TryGetDirectionVector(aim.Direction, out int vx, out int vy))
                    continue;

                double delta = Math.Abs(Math.Atan2(vy, vx) - pointer);
                if (delta > Math.PI)
                    delta = (2.0 * Math.PI) - delta;
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best = aim;
                }
            }

            return best;
        }

        /// <summary>Core의 방향 정의와 같은 칸 변화입니다(Up = +Y, AppointShapeCalculator).</summary>
        private static bool TryGetDirectionVector(AttackDirection direction, out int x, out int y)
        {
            switch (direction)
            {
                case AttackDirection.Up: x = 0; y = 1; return true;
                case AttackDirection.UpRight: x = 1; y = 1; return true;
                case AttackDirection.Right: x = 1; y = 0; return true;
                case AttackDirection.DownRight: x = 1; y = -1; return true;
                case AttackDirection.Down: x = 0; y = -1; return true;
                case AttackDirection.DownLeft: x = -1; y = -1; return true;
                case AttackDirection.Left: x = -1; y = 0; return true;
                case AttackDirection.UpLeft: x = -1; y = 1; return true;
                default: x = 0; y = 0; return false;
            }
        }

        private void ResetRangeAnswer() => ResetRangeAnswer(_modeGeneration);

        private void ResetRangeAnswer(int generation)
        {
            _rangeAnswered = false;
            _rangeFailure = null;
            _attackAims = Array.Empty<AttackAim>();
            _rangeBlockers.Clear();
            // 배운 공격 방향은 이 범위 응답의 행위자 자리 기준이라 함께 버립니다(결과 뒤 다시 배움).
            _sweepSides.Reset();
            // 그림마다 실패를 떼어 두고(하나가 실패해도 나머지를 시도), 그림마다 세대를 다시 봅니다(정리 콜백 안에서 열린 새 모드의 표시는 건드리지 않음).
            // 호버 그림은 그 목록 한 곳을 돕니다(평가 C1-31).
            List<Exception> errors = null;
            ClearIfSameMode(generation, _feedback.ClearRangeCells, ref errors);
            for (int i = 0; i < _hoverClears.Length; i++)
                ClearIfSameMode(generation, _hoverClears[i], ref errors);
            for (int i = 0; i < _shotPreviewClears.Length; i++)
                ClearIfSameMode(generation, _shotPreviewClears[i], ref errors);
            ClearIfSameMode(generation, _modeTargets.ClearAttackModeTargets, ref errors);
            ClearIfSameMode(generation, _feedback.ClearAttackHealthPreview, ref errors);
            CleanupErrors.ThrowIfAny(errors, "[AttackTargetingInteraction] 공격 표시 정리 중 실패했습니다.");
        }

        /// <summary>모드 정리의 그림 하나를 지웁니다. 세대가 그대로일 때만 지우고, 실패는 <paramref name="errors"/>에 모읍니다.</summary>
        private void ClearIfSameMode(int generation, Action clear, ref List<Exception> errors)
        {
            if (generation == _modeGeneration)
                CleanupErrors.Try(clear, ref errors);
        }

        /// <summary>
        /// 지금 조준 종류가 궤적을 보이는지입니다. 칸·방향 조준은 보이고 전체 조준은 보이지 않습니다(공격 궤적 설계 TJ4, 결정 Q-T1 A).
        /// 이 규칙의 원본은 이곳 한 곳입니다. 조준 목록은 범위 응답 하나에서 같은 종류만 옵니다.
        /// </summary>
        private bool ShowsTrajectory => _attackAims.Length > 0 && _attackAims[0].Kind != AttackAimKind.All;

        private void ClearTrajectory() => _trajectory.ClearAttackTrajectory();

        /// <summary>
        /// 호버 칸 하나에 대한 그림(영향 칸·막힌 벽·넉백·궤적)을 지웁니다(공격 궤적 구현 평가 P-V2).
        /// 지울 그림은 생성자의 두 목록 한 곳이 정하고, 모드 정리(<see cref="ResetRangeAnswer(int)"/>)도 같은 목록을 돕니다(평가 C1-31).
        /// </summary>
        private void ClearHoverDisplay()
        {
            RunClears(_hoverClears);
            ClearShotPreview();
        }

        /// <summary>
        /// 결과 재생 직전에도 지우는 호버 그림(넉백·궤적)입니다. 실제 재생과 겹치지 않게 합니다(공격 궤적 계획 P8, 넉백 미리보기 결정 Q-KB3 A).
        /// 영향 칸·막힌 벽은 결과 후처리까지 남습니다. 호버 표시 지우기와 결과 재생 직전이 같이 부릅니다.
        /// </summary>
        private void ClearShotPreview() => RunClears(_shotPreviewClears);

        /// <summary>목록을 차례로 지웁니다. 하나가 실패하면 그 자리에서 던집니다(그림마다 실패를 떼어 두는 것은 모드 정리뿐입니다).</summary>
        private static void RunClears(Action[] clears)
        {
            for (int i = 0; i < clears.Length; i++)
                clears[i]();
        }

        /// <summary>새 호버가 미리보기를 요청하지 않아도 이전 응답은 다시 적용할 수 없게 한다.</summary>
        private void InvalidateHoverPreview()
        {
            _feedback.ClearAttackHealthPreview();
            _input.ClearPreview(_hoverRequestNumber);
            _hoverRequestNumber = 0;
            _hoverAim = null;
            _hoverSide = null;
        }

        /// <summary>
        /// Buffer의 최신 미리보기 요청이 자기 범위·호버·이유 요청일 때만 비웁니다(판단은 Buffer). 슬롯에는 요청이 하나뿐이라
        /// 셋 중 많아야 하나만 비워집니다.
        /// </summary>
        private void ClearOwnedPreview()
        {
            if (!_input.ClearPreview(_rangeRequestNumber) && !_input.ClearPreview(_hoverRequestNumber))
                _input.ClearPreview(_rejectionRequestNumber);
        }

        private bool IsModeStillValid(in CombatInputFacts facts)
        {
            return facts.CurrentLayer == CombatInputPolicy.LayerOf(StagePhase.Combat)
                && !_actor.IsEmpty
                && ResolveActor(facts) == _actor
                && facts.BattleInstanceId == _requestBattleId && facts.ControllerTurnSequence == _requestTurnSequence;
        }

        /// <summary>
        /// 결과 예상(체력·넉백)을 그려도 되는지의 원본입니다. 결과 재생 중이 아니고 모드가 그대로이며 공격 미리보기를 낼 수 있어야 합니다.
        /// 그리는 조건만 정합니다. 지우는 때는 따로입니다(체력은 <see cref="InvalidateHoverPreview"/>, 넉백은 <see cref="ClearShotPreview"/>).
        /// </summary>
        private bool CanShowHealthPreview(in CombatInputFacts facts)
        {
            return !facts.IsPresenting
                && IsModeStillValid(facts)
                && CombatInputPolicy.CanPreview(facts, _gate.HasPending, CombatViewPreviewKind.Attack);
        }

        /// <summary>공격 행위자는 View가 선택한 아군입니다. 없으면 Empty입니다.</summary>
        private static EntityId ResolveActor(in CombatInputFacts facts) => facts.SelectedActorId;

        #region 고스트 공격 (고스트 공격 설계 GA2~GA6, 계획 GA-b·GA-c)

        /// <summary>
        /// 조준·쓸기 쪽을 계산할 공격자 칸입니다. 고스트면 예상 정지 칸, 아니면 행위자의 지금 칸입니다(계획 TP-4). Core 이동 뒤 공격 범위가 같은 자리 기준입니다.
        /// </summary>
        private bool TryGetAttackOrigin(IReadOnlyList<CharacterData> characters, out CellCoord origin)
        {
            if (_ghost.HasValue)
            {
                origin = _ghost.Value.Stop;
                return true;
            }
            CharacterData actor = CombatCharacterQueries.Find(characters, _actor);
            origin = actor?.Anchor ?? default;
            return actor?.Anchor != null;
        }

        /// <summary>
        /// 고스트 상태에서 공격으로 받는 칸인지입니다: 살아 있는 필드 캐릭터(행위자 자신 제외), 노출된 꼬리 또는 부서지지 않은 구조물이 있는 칸.
        /// 빈 칸은 다른 목적지 고르기, 행위자 칸은 취소입니다.
        /// </summary>
        private bool IsGhostTargetCell(IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
            CharacterData occupant = CombatCharacterQueries.FindAnyAt(characters, cell);
            if (occupant != null)
                return occupant.EntityId != _actor;
            var tail = _state.HasBattle ? _state.Current.TailBossPattern : null;
            return StructureCellsAt(cell) != null
                || (tail != null && TailBossGeometry.TryGetExposedTail(tail,
                    CombatCharacterQueries.Find(characters, tail.BossId)?.ToFacts(), out CellCoord exposed) && exposed == cell);
        }

        /// <summary>
        /// 고스트 상태의 클릭 차례입니다(설계 §2, 계획 TP-2): 출발 칸 = 취소(이동 모드로), 고스트 칸 = 이동만 확정, 유닛·구조물 칸 = 이동 뒤 공격,
        /// 빈 칸 = 그 칸으로 새 고스트(이동 범위 밖이면 고스트 정리).
        /// </summary>
        private void ReleaseInGhost(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
            CombatGhostCandidate ghost = _ghost.Value;
            if (cell == ghost.Origin)
            {
                CharacterData selected = CombatCharacterQueries.Find(characters, _actor);
                if (selected != null)
                    _sounds.Play(UnitEvent.UnitCancel, _sounds.PresetOf(UnitEvent.UnitCancel, selected));
                Exit();
                return;
            }

            if (cell == ghost.Stop || cell == ghost.Path.Endpoint)
            {
                ConfirmGhostMove(facts);
                return;
            }

            if (IsGhostTargetCell(characters, cell))
            {
                SubmitGhostAttack(facts, characters, cell);
                return;
            }

            // 빈 칸: 이동 입력이 새 고스트를 세웁니다. 그 과정에서 지금 고스트가 끝나 이 모드도 끝나고, 새 고스트가 승인되면 다시 들어옵니다.
            _ghostMove.TryRetargetGhost(cell);
        }

        internal bool CanConfirmGhostMove(in CombatInputFacts facts) =>
            IsGhost && !facts.HasUnhandledCommand && CombatInputPolicy.CanSubmit(facts, _gate.HasPending, CombatViewCommandKind.Move);

        /// <summary>고스트 재클릭 또는 공격 버튼·G 키로 이동을 확정합니다. 이동 결과 뒤 실제 자리에서 공격 모드로 들어갑니다.</summary>
        internal void ConfirmGhostMove(in CombatInputFacts facts)
        {
            if (!CanConfirmGhostMove(facts))
                return;
            EntityId actor = _actor;
            CellCoord stop = _ghost.Value.Stop;
            long battle = _requestBattleId;
            long turn = _requestTurnSequence;
            if (!_ghostMove.TrySubmitGhostMove(out int number))
                return;
            // 제출 순간 이동 입력이 고스트를 정리했고, 그 알림으로 이 모드는 이미 끝났습니다(GhostEnded).
            _followUp = GhostFollowUp.EnterAttackMode(number, actor, stop, battle, turn);
        }

        /// <summary>
        /// 이동 뒤 공격입니다(설계 GA2). 고스트 자리 범위의 조준 목록에서 조준을 고른 뒤 이동 명령을 먼저 내고, 그 결과를 소비한 직후 같은 조준으로 공격합니다(<see cref="TickFollowUp"/>).
        /// 조준이 없으면 이동하지 않고 거절 이유를 알립니다.
        /// </summary>
        private void SubmitGhostAttack(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters, CellCoord cell)
        {
            // 고스트 실습에서는 고스트 칸을 직접 눌러 이동만 확정합니다.
            if (facts.CombatInputRestriction == TutorialCombatInputRestriction.GhostConfirm)
                return;

            AttackAim? aim = _rangeAnswered ? AimFor(characters, cell) : null;
            if (!aim.HasValue)
            {
                InvalidateHoverPreview();
                if (!_rangeAnswered || !TryRequestRejectionReason(facts, cell))
                    NotifyRejectedTarget(facts);
                return;
            }

            EntityId actor = _actor;
            CellCoord stop = _ghost.Value.Stop;
            AttackSweepSide? side = SweepSideFor(characters, aim.Value);
            long battle = _requestBattleId;
            long turn = _requestTurnSequence;
            if (!CombatInputPolicy.CanSubmit(facts, _gate.HasPending, CombatViewCommandKind.Move)
                || !_ghostMove.TrySubmitGhostMove(out int number))
                return;
            _followUp = GhostFollowUp.Attack(number, actor, stop, aim.Value, side, battle, turn);
        }

        /// <summary>
        /// 고스트 확정 뒤 후속 일을 매 Tick 진행합니다(입력 기능 묶음이 부름). 이동 결과가 수락되고 화면에 다 그려져 새 명령을 낼 수 있게 되면:
        /// 이어 칠 공격이면 행위자가 예상 정지 칸에 살아 있을 때만 같은 조준으로 공격하고(Core가 다시 검사), 아니면 안내 뒤 실제 자리 공격 모드로 갑니다(설계 GA3).
        /// 이동만 확정이면 실제 자리 공격 모드로 갑니다(설계 GA6). 공격 모드에 들어가야 하면 true입니다(진입은 묶음이 전경 규칙과 함께 합니다).
        /// </summary>
        internal bool TickFollowUp(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters)
        {
            if (_followUp.IsArmed)
                AdvanceFollowUp(facts, characters);
            return TryTakeAutoEnter(facts);
        }

        private void AdvanceFollowUp(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters)
        {
            GhostFollowUp followUp = _followUp;
            if (facts.BattleInstanceId != followUp.Battle || facts.ControllerTurnSequence != followUp.Turn || !followUp.Resolved && facts.IsFinalizing)
            {
                _followUp = default;
                return;
            }
            if (!followUp.Resolved)
                return;
            if (!followUp.Accepted)
            {
                _followUp = default;
                return;
            }
            // 이동 결과가 다 그려지고 새 명령을 낼 수 있을 때까지 기다립니다(전투가 끝나거나 턴이 바뀌면 위에서 버림).
            // 실습 중에도 조준 모드는 열 수 있지만 공격 제출은 제한합니다.
            bool tutorialAttackMode = followUp.Kind == GhostFollowUpKind.EnterAttackMode
                && (facts.CombatInputRestriction is TutorialCombatInputRestriction.GhostConfirm or TutorialCombatInputRestriction.AttackCancel);
            bool ready = tutorialAttackMode
                ? CombatInputPolicy.CanShowGuidance(facts)
                : CombatInputPolicy.CanSubmit(facts, _gate.HasPending, CombatViewCommandKind.Attack);
            if (!ready)
                return;

            _followUp = default;
            CharacterData actor = CombatCharacterQueries.Find(characters, followUp.Actor);
            bool alive = actor != null && actor.Area == CharacterRuntimeArea.Field && !actor.Health.IsDead;
            if (followUp.Kind == GhostFollowUpKind.Attack)
            {
                if (alive && actor.Anchor == followUp.Stop)
                {
                    if (_gate.TrySubmit(facts, CombatViewCommandData.Attack(followUp.Actor, followUp.Aim, followUp.Battle,
                            followUp.Turn, followUp.Side)) > 0)
                        return;
                }
                else if (alive)
                    _rejections.GhostAttackInterrupted();
            }
            if (alive)
            {
                _autoEnterActor = followUp.Actor;
                _autoEnterBattle = followUp.Battle;
                _autoEnterTurn = followUp.Turn;
            }
        }

        // 실제 자리 공격 모드 자동 진입입니다. 가용성 답(이동한 뒤의 공격 가능)이 올 때까지 기다리고, 공격할 수 없다는 답이면 들어가지 않습니다.
        private bool TryTakeAutoEnter(in CombatInputFacts facts)
        {
            if (_autoEnterActor.IsEmpty)
                return false;
            if (_active || facts.BattleInstanceId != _autoEnterBattle || facts.ControllerTurnSequence != _autoEnterTurn
                || ResolveActor(facts) != _autoEnterActor)
            {
                _autoEnterActor = EntityId.Empty;
                return false;
            }
            if (!CombatInputPolicy.CanPreview(facts, _gate.HasPending, CombatViewPreviewKind.AttackRange))
                return false;
            CombatActionAvailability availability = _actionAvailability.Read(facts);
            if (availability == null)
                return false;
            _autoEnterActor = EntityId.Empty;
            return availability.CanAttack;
        }

        /// <summary>후속 일을 모두 버립니다(연결 해제·정지).</summary>
        private void ClearFollowUp()
        {
            _followUp = default;
            _autoEnterActor = EntityId.Empty;
        }

        private enum GhostFollowUpKind
        {
            None = 0,
            Attack = 1,
            EnterAttackMode = 2
        }

        /// <summary>고스트 확정 뒤 그 이동 명령의 결과를 기다리는 후속 일 하나입니다.</summary>
        private struct GhostFollowUp
        {
            internal GhostFollowUpKind Kind;
            internal int MoveNumber;
            internal bool Resolved;
            internal bool Accepted;
            internal EntityId Actor;
            internal CellCoord Stop;
            internal AttackAim Aim;
            internal AttackSweepSide? Side;
            internal long Battle;
            internal long Turn;

            internal bool IsArmed => Kind != GhostFollowUpKind.None;

            internal static GhostFollowUp Attack(int moveNumber, EntityId actor, CellCoord stop, AttackAim aim, AttackSweepSide? side,
                long battle, long turn) => new GhostFollowUp
                {
                    Kind = GhostFollowUpKind.Attack, MoveNumber = moveNumber, Actor = actor, Stop = stop, Aim = aim, Side = side,
                    Battle = battle, Turn = turn
                };

            internal static GhostFollowUp EnterAttackMode(int moveNumber, EntityId actor, CellCoord stop, long battle, long turn) =>
                new GhostFollowUp
                {
                    Kind = GhostFollowUpKind.EnterAttackMode, MoveNumber = moveNumber, Actor = actor, Stop = stop, Battle = battle, Turn = turn
                };

            // 이 이동 명령의 결과면 수락 여부를 기억합니다.
            internal void Resolve(CombatResult result)
            {
                if (!IsArmed || Resolved || result.Kind != CombatProcessingKind.Command || result.CommandNumber != MoveNumber)
                    return;
                Resolved = true;
                Accepted = result.Accepted;
            }
        }

        #endregion

        /// <summary>
        /// 공통 수명의 단계마다 공격 조준의 어느 메서드인지만 답합니다. 조준 제출은 뗄 때라 누름에는 할 일이 없고,
        /// 강제 선택 종료에는 모드를 유지합니다(V2-b 전 묶음과 같음).
        /// </summary>
        private sealed class OwnerAdapter : CombatInputOwner
        {
            private readonly AttackTargetingInteraction _attack;

            internal OwnerAdapter(AttackTargetingInteraction attack) => _attack = attack;

            internal override CombatInputRouter.PointerTarget Target => CombatInputRouter.PointerTarget.Attack;
            internal override bool IsActive => _attack.IsActive;

            internal override void SelectCanceled() => _attack.CancelEnemyClick();

            internal override void PointerMoved(in CombatPointerInput input) =>
                _attack.PointerMoved(input.Facts, input.Characters, input.ScreenX, input.ScreenY);

            internal override void SelectReleased(in CombatPointerInput input) =>
                _attack.SelectReleased(input.Facts, input.Characters, input.ScreenX, input.ScreenY);

            internal override bool PreviewAnswered(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters) =>
                _attack.PreviewAnswered(facts, characters);

            internal override void BeforeResult() => _attack.BeforeResult();

            internal override void AfterResult(in CombatInputFacts facts, IReadOnlyList<CharacterData> characters) =>
                _attack.AfterResult(facts);

            internal override void CancelPresentation() => _attack.Exit();

            // 정지(연결 해제·오류)에서는 고스트 확정 뒤 후속 일도 버립니다. 일반 입력 정리(포커스 상실 등)는 이미 낸 이동의 후속을 남깁니다.
            internal override void Stop()
            {
                _attack.ClearFollowUp();
                base.Stop();
            }
        }
    }
}
