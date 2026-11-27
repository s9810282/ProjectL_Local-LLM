using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Fame;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Items;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Artifact;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Map;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
#endif

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Core
{
    /// <summary>
    /// 전투 하나의 수명(준비·명령·영혼 행동·미리보기·완료·정리)을 저장소 간 원자적으로 게시한다.
    /// 규칙 판정은 Core 제안에 들어 있고, 여기서는 원본 비교와 준비→설치 순서만 지킨다.
    /// </summary>
    internal sealed class BattleTransactions : IBattleBufferWriteSink
    {
        private readonly IRunProgressBufferReadSink _run;
        private readonly IRunProgressBufferStore _runStore;
        private readonly IRunDeckReadSink _deck;
        private readonly IFameBufferReadSink _fameRead;
        private readonly IFameBufferStore _fameStore;
        private readonly ICurrencyBufferReadSink _currencyRead;
        private readonly ICurrencyBufferStore _currencyStore;
        private readonly IItemInventoryStore _items;
        private readonly BufferGuards _guards;
        private readonly BattleCompletionTransaction _completion;
        private readonly ICharacterBufferReadSink _characterRead;
        private readonly ICombatStateBufferReadSink _combatRead;
        private readonly ICombatViewBufferReadSink _combatViewRead;
        private readonly IArtifactBufferReadSink _artifactRead;
        private readonly IStageProgressBufferReadSink _stageRead;
        private readonly ICharacterBufferStore _characterStore;
        private readonly ICombatStateBufferStore _combatStore;
        private readonly ICurrentProgressBufferStore _currentStore;
        private readonly IItemInventoryReadSink _inventory;
        private readonly IMapProgressBufferReadSink _map;
        private (BattleOpening Opening, long BattleInstanceId) _checkpoint;

        internal BattleTransactions(BufferGuards guards, BattleCompletionTransaction completion,
            ICharacterBufferReadSink characterRead,
            ICombatStateBufferReadSink combatRead, ICombatViewBufferReadSink combatViewRead,
            IArtifactBufferReadSink artifactRead, IStageProgressBufferReadSink stageRead,
            ICharacterBufferStore characterStore, ICombatStateBufferStore combatStore, ICurrentProgressBufferStore currentStore, IItemInventoryStore items,
            ICurrencyBufferReadSink currencyRead, ICurrencyBufferStore currencyStore,
            IFameBufferReadSink fameRead, IFameBufferStore fameStore, IRunProgressBufferReadSink run,
            IRunProgressBufferStore runStore, IRunDeckReadSink deck, IItemInventoryReadSink inventory, IMapProgressBufferReadSink map)
        {
            _inventory = inventory ?? throw new System.ArgumentNullException(nameof(inventory));
            _map = map ?? throw new System.ArgumentNullException(nameof(map));
            _run = run ?? throw new System.ArgumentNullException(nameof(run));
            _runStore = runStore ?? throw new System.ArgumentNullException(nameof(runStore));
            _deck = deck ?? throw new System.ArgumentNullException(nameof(deck));
            _fameRead = fameRead ?? throw new System.ArgumentNullException(nameof(fameRead));
            _fameStore = fameStore ?? throw new System.ArgumentNullException(nameof(fameStore));
            _currencyRead = currencyRead ?? throw new System.ArgumentNullException(nameof(currencyRead));
            _currencyStore = currencyStore ?? throw new System.ArgumentNullException(nameof(currencyStore));
            _items = items ?? throw new System.ArgumentNullException(nameof(items));
            _guards = guards ?? throw new System.ArgumentNullException(nameof(guards));
            _completion = completion ?? throw new System.ArgumentNullException(nameof(completion));
            _characterRead = characterRead ?? throw new System.ArgumentNullException(nameof(characterRead));
            _combatRead = combatRead ?? throw new System.ArgumentNullException(nameof(combatRead));
            _combatViewRead = combatViewRead ?? throw new System.ArgumentNullException(nameof(combatViewRead));
            _artifactRead = artifactRead ?? throw new System.ArgumentNullException(nameof(artifactRead));
            _stageRead = stageRead ?? throw new System.ArgumentNullException(nameof(stageRead));
            _characterStore = characterStore ?? throw new System.ArgumentNullException(nameof(characterStore));
            _combatStore = combatStore ?? throw new System.ArgumentNullException(nameof(combatStore));
            _currentStore = currentStore ?? throw new System.ArgumentNullException(nameof(currentStore));
        }

        public void PrepareBattle(BattlePreparation preparation)
        {
            var prepared = PrepareBattleStores(preparation);
            _characterStore.InstallBattle(prepared.Characters);
            _combatStore.InstallBattle(prepared.Combat);
            _checkpoint = default;
        }

        public void PrepareBattle(BattlePreparation preparation, BattleEntrySelection selection)
        {
            if (preparation == null) throw new System.ArgumentNullException(nameof(preparation));
            if (selection == null) throw new System.ArgumentNullException(nameof(selection));
            _guards.EnsureRunInProgress();

            PreparedCurrentSelection current = _currentStore.PrepareSelection(selection);
            if (!_stageRead.GetStages(selection.ExpectedChapterKey).Any(stage =>
                stage.NodeId == selection.TargetNodeId.Value && stage.StageKey == selection.TargetStageKey.Value))
                throw new System.InvalidOperationException("전투 진입 대상의 노드와 스테이지 연결이 현재 기록과 다릅니다.");

            var prepared = PrepareBattleStores(preparation);
            var opening = new BattleOpening(selection, prepared.Combat.State, _combatRead.SoulField,
                _characterStore.CaptureOpening(prepared.Characters), _inventory.Current,
                (_currencyRead.Amount, _currencyRead.RunSpent), (_fameRead.Amount, _fameRead.RunEarned),
                _run.EnemiesDefeated);
            // 모든 저장소의 검증과 준비를 마친 뒤 선택과 전투를 함께 설치한다.
            _characterStore.InstallBattle(prepared.Characters);
            _currentStore.InstallSelection(current);
            _combatStore.InstallBattle(prepared.Combat);
            _checkpoint = (opening, prepared.Combat.BattleInstanceId);
        }

        public bool TryRestartBattle(long expectedBattleInstanceId, bool fromPendingDefeat)
        {
            var opening = _checkpoint.Opening;
            if (opening == null || expectedBattleInstanceId != _checkpoint.BattleInstanceId ||
                !_combatRead.HasBattle || _combatRead.BattleInstanceId != expectedBattleInstanceId ||
                _combatRead.Completion != null || _run.Outcome != RunOutcome.InProgress ||
                _run.RunId != opening.Combat.Membership.RunId ||
                !_deck.TryGetCurrent(out var deck) || !ReferenceEquals(deck, opening.Combat.Membership))
                return false;

            var visit = opening.Visit;
            var pending = _combatRead.PendingDefeat;
            if (fromPendingDefeat != (pending != null) ||
                (!fromPendingDefeat && _combatRead.Phase == CombatFlowPhase.Finished) ||
                _combatViewRead.PresentedResultSequence != _combatRead.LatestResultSequence ||
                (pending != null && (pending.BattleInstanceId != expectedBattleInstanceId ||
                    pending.RunId != _run.RunId || pending.FinalResultSequence != _combatRead.LatestResultSequence ||
                    pending.ChapterKey != visit.ExpectedChapterKey || pending.NodeId != visit.TargetNodeId ||
                    pending.StageKey != visit.TargetStageKey)))
                return false;

            if (!_guards.MatchesSelection(visit.ExpectedChapterKey, visit.TargetNodeId, visit.TargetStageKey) ||
                !_map.Maps.Any(map => map.MapKey == visit.ExpectedChapterKey && !map.IsClear) ||
                !_stageRead.GetStages(visit.ExpectedChapterKey).Any(stage => !stage.IsClear &&
                    stage.NodeId == visit.TargetNodeId.Value && stage.StageKey == visit.TargetStageKey.Value) ||
                expectedBattleInstanceId == long.MaxValue || _characterRead.RosterRevision == long.MaxValue)
                return false;

            var combat = _combatStore.PrepareRestart(opening.Combat);
            var characters = _characterStore.PrepareRestart(opening.Characters);
            var inventory = _items.Prepare(new ItemInventoryChange(_inventory.Current, opening.Inventory));
            var commands = _combatViewRead.Commands;
            int handled = commands.Count == 0 ? _combatRead.HandledCommandNumber :
                System.Math.Max(_combatRead.HandledCommandNumber, commands[commands.Count - 1].Number);
            int answered = _combatViewRead.HasPreview ?
                System.Math.Max(_combatRead.AnsweredPreviewNumber, _combatViewRead.Preview.Number) : _combatRead.AnsweredPreviewNumber;

            // 검증·복사·번호 발급 준비가 모두 끝났다. 이후에는 저장소에 이미 유효한 진입 값을 설치한다.
            _characterStore.InstallRestart(opening.Characters, characters);
            _items.Install(inventory);
            _currencyStore.RestoreOpening(opening.Gold);
            _fameStore.RestoreOpening(opening.Fame);
            _runStore.InstallEnemiesDefeated(opening.EnemiesDefeated);
            _combatStore.InstallRestart(combat, opening.Field, handled, answered);
            _checkpoint.BattleInstanceId = combat.BattleInstanceId;
            return true;
        }

        private sealed class BattleOpening
        {
            internal BattleEntrySelection Visit { get; }
            internal CombatStateData Combat { get; }
            internal SoulFieldSnapshot Field { get; }
            internal CharacterBattleOpening Characters { get; }
            internal ItemInventorySnapshot Inventory { get; }
            internal (int Amount, int RunSpent) Gold { get; }
            internal (int Amount, int RunEarned) Fame { get; }
            internal int EnemiesDefeated { get; }

            internal BattleOpening(BattleEntrySelection visit, CombatStateData combat, SoulFieldSnapshot field,
                CharacterBattleOpening characters, ItemInventorySnapshot inventory, (int Amount, int RunSpent) gold,
                (int Amount, int RunEarned) fame, int enemiesDefeated)
            {
                Visit = visit;
                Combat = combat;
                Field = field;
                Characters = characters;
                Inventory = inventory;
                Gold = gold;
                Fame = fame;
                EnemiesDefeated = enemiesDefeated;
            }
        }

        private (PreparedCharacterBattle Characters, PreparedCombatState Combat) PrepareBattleStores(BattlePreparation preparation)
        {
            if (preparation == null)
                throw new System.ArgumentNullException(nameof(preparation));
            _guards.EnsureRunInProgress();

            // 모든 전투는 진입 때 포착한 참가 목록을 가진다. 참가 목록 없는(전체 보유) 전투 모드는 없다.
            if (preparation.Membership == null)
                throw new System.InvalidOperationException("전투 준비에는 진입 때 포착한 참가 목록이 필요합니다.");
            // 설치 직전에 포착 원본(Run·로스터 버전·확정 덱 인스턴스)을 대조한다. 설치 뒤에는 이 버전을 따로 저장하지 않는다.
            if (preparation.Membership.RunId != _run.RunId || _characterRead.RosterRevision != preparation.RosterRevision ||
                !_deck.TryGetCurrent(out var currentDeck) || !ReferenceEquals(currentDeck, preparation.Membership))
                throw new System.InvalidOperationException("전투 진입 선택 또는 보유 버전이 변경되었습니다.");
            BattlePreparationValidator.Validate(preparation);

            var drawIds = new HashSet<CharacterInstanceId>();
            foreach (CharacterInstanceId id in preparation.Combat.DrawOrder)
            {
                // 드로우 대상 역할(서브만)은 Core 전투 준비가 정한다. 여기서는 중복과 보유 참조만 확인한다.
                if (drawIds.Add(id) == false || _characterRead.TryGetOwned(id, out _) == false)
                    throw new System.InvalidOperationException("드로우 순서가 현재 보유 캐릭터와 맞지 않습니다.");
            }

            PreparedCharacterBattle characters = _characterStore.PrepareBattle(preparation.Characters, preparation.Membership);
            PreparedCombatState combat = _combatStore.PrepareBattle(preparation);

            return (characters, combat);
        }

        public void Apply(CharacterChanges changes)
        {
            _guards.EnsureActiveBattle();
            PreparedCharacterChanges characters = _characterStore.PrepareChanges(changes, ActiveMembership());
            var undo = PrepareUndoInvalidation(characters, changes, _combatRead.SoulField);
            _combatStore.ValidateQueryRevision(undo.ExpectedRevision);
            _characterStore.InstallChanges(characters);
            _combatStore.InstallMovementUndoState(undo);
        }

        public void Apply(SoulActionChanges changes)
        {
            if (changes == null) throw new System.ArgumentNullException(nameof(changes));
            _guards.EnsureActiveBattle();
            SoulFieldSnapshot field = _combatStore.PrepareSoulField(changes.Field);
            // 모든 캐릭터 제안을 검증한 뒤 영혼 필드와 함께 게시한다.
            PreparedCharacterChanges characters = _characterStore.PrepareChanges(changes.Characters, ActiveMembership());
            var undo = PrepareUndoInvalidation(characters, changes.Characters, field);
            _combatStore.ValidateQueryRevision(undo.ExpectedRevision);
            _characterStore.InstallChanges(characters);
            _combatStore.InstallSoulField(field);
            _combatStore.InstallMovementUndoState(undo);
        }

        private (CombatStateData State, long ExpectedRevision, long FinalRevision) PrepareUndoInvalidation(
            PreparedCharacterChanges prepared, CharacterChanges changes, SoulFieldSnapshot field, bool completion = false) =>
            _combatStore.PrepareMovementUndoInvalidation(_characterRead.Characters.Select(c => c.ToFacts()).ToArray(),
                prepared.Views.Select(c => c.ToFacts()).ToArray(), changes, field, completion);

        /// <summary>활성 전투의 참가 목록이다. 원본은 Combat 상태 하나이며 캐릭터 Store의 검사에 그대로 넘긴다.</summary>
        private RunDeckSnapshot ActiveMembership() => _combatRead.Current?.Membership
            ?? throw new System.InvalidOperationException("활성 전투의 참가 목록이 없습니다.");

        public bool CompleteBattle(BattleCompletionChanges changes)
        {
            if (changes == null) throw new System.ArgumentNullException(nameof(changes));
            var progress = changes.Progression;
            _guards.ValidateSelection(progress.ChapterKey, progress.NodeId, progress.StageKey);
            BattleCompletionChanges previous = _combatRead.Completion;
            if (previous != null)
            {
                if (previous.Progression.ChapterKey != progress.ChapterKey ||
                    previous.Progression.NodeId != progress.NodeId || previous.Progression.StageKey != progress.StageKey ||
                    previous.Outcome.Outcome != changes.Outcome.Outcome || previous.Outcome.Reason != changes.Outcome.Reason)
                    throw new System.InvalidOperationException("이미 기록한 완료 결과와 다릅니다.");
                return false;
            }
            _guards.EnsureActiveBattle();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (changes.Outcome.Reason == StageOutcomeReason.DevelopmentVictory)
                throw new System.InvalidOperationException("개발 승리 완료는 번호가 있는 명령 거래로만 게시할 수 있습니다.");
#endif
            if (changes.Rewards != null)
                throw new System.InvalidOperationException("보상 완료는 명령 거래로만 게시할 수 있습니다.");
            BattleCompletionTransaction.Prepared prepared = _completion.Prepare(changes);
            PreparedCharacterChanges characters = _characterStore.PrepareChanges(changes.Characters, ActiveMembership());
            var undo = PrepareUndoInvalidation(characters, changes.Characters, _combatRead.SoulField, completion: true);
            _combatStore.ValidateQueryRevision(undo.ExpectedRevision);
            _characterStore.InstallChanges(characters);
            InstallCompletion(prepared);
            _combatStore.InstallMovementUndoState(undo);
            return true;
        }

        public void PublishPreview(CombatPreviewResult preview)
        {
            if (preview == null) throw new System.ArgumentNullException(nameof(preview));
            _guards.EnsureNoPendingDefeat();
            if (!_combatRead.HasBattle) throw new System.InvalidOperationException("미리볼 전투가 없습니다.");
            if (!_combatViewRead.HasPreview || _combatViewRead.Preview.Number != preview.RequestNumber)
                throw new System.InvalidOperationException("현재 미리보기 요청과 응답 번호가 다릅니다.");
            if (preview.RequestNumber <= _combatRead.AnsweredPreviewNumber) return;
            var request = _combatViewRead.Preview.Data;
            var platformForecast = preview.PlatformForecast;
            bool platformRequest = request.Kind == CombatViewPreviewKind.PlatformForecast;
            if (platformRequest != (platformForecast != null) || platformForecast != null &&
                !platformForecast.Source.Matches(_combatRead.BattleInstanceId, _combatRead.QueryRevision,
                    _combatRead.Current.CommandState))
                throw new System.InvalidOperationException("플랫폼 예측의 종류·전투·턴·원본 버전이 현재 요청과 다릅니다.");
            // 1장 보스 패턴 예보도 요청 종류와 답이 짝이고, 지금 전투·조회 판·진영 턴에서 계산한 답만 받습니다(음파 예고 끊기 계획 TP-4).
            var stage1BossForecast = preview.Stage1BossForecast;
            bool stage1BossRequest = request.Kind == CombatViewPreviewKind.Stage1BossForecast;
            if (stage1BossRequest != (stage1BossForecast != null) || stage1BossForecast != null &&
                !stage1BossForecast.Matches(_combatRead.BattleInstanceId, _combatRead.QueryRevision,
                    _combatRead.Current.CommandState.Turn.ControllerTurnSequence))
                throw new System.InvalidOperationException("1장 보스 패턴 예보의 종류·전투·턴·원본 버전이 현재 요청과 다릅니다.");
            var skillSource = preview.SkillAvailability?.Source ?? preview.SkillSelection?.Source ?? preview.SkillForecast?.Source;
            bool skillRequest = request.Kind is CombatViewPreviewKind.SkillAvailability or CombatViewPreviewKind.SkillSelection or CombatViewPreviewKind.SkillForecast;
            if (skillRequest || skillSource.HasValue)
            {
                bool sameArm = request.Kind switch
                {
                    CombatViewPreviewKind.SkillAvailability => preview.SkillAvailability != null,
                    CombatViewPreviewKind.SkillSelection => preview.SkillSelection != null,
                    CombatViewPreviewKind.SkillForecast => preview.SkillForecast != null,
                    _ => false
                };
                if (!sameArm || !skillSource.HasValue || request.PlayerSkill == null ||
                    skillSource.Value.BattleInstanceId != _combatRead.BattleInstanceId ||
                    skillSource.Value.ControllerTurnSequence != _combatRead.Current.CommandState.Turn.ControllerTurnSequence ||
                    skillSource.Value.QueryRevision != _combatRead.QueryRevision || skillSource.Value.ActorId != request.EntityId ||
                    preview.SkillSelection != null && !preview.SkillSelection.SelectedPoints.SequenceEqual(request.PlayerSkill.Points) ||
                    preview.SkillForecast != null && !preview.SkillForecast.SelectedPoints.SequenceEqual(request.PlayerSkill.Points))
                    throw new System.InvalidOperationException("스킬 조회의 종류·선택·전투·턴·행위자·원본 버전이 현재 요청과 다릅니다.");
            }
            var availability = preview.ActionAvailability;
            if (request.Kind == CombatViewPreviewKind.ActionAvailability || availability != null)
            {
                if (request.Kind != CombatViewPreviewKind.ActionAvailability || availability == null ||
                    !IsCurrentAvailability(availability) || availability.ActorId != request.EntityId)
                    throw new System.InvalidOperationException("행동 조회의 전투·턴·개체·원본 버전이 현재 요청과 다릅니다.");
            }
            // 묶음 답은 요청에 개체가 없으므로 항목마다 원본 판·전투·턴만 봅니다(새 SSOT 설계 SN2).
            var availabilities = preview.ActionAvailabilities;
            if (request.Kind == CombatViewPreviewKind.ActionAvailabilities || availabilities != null)
            {
                bool valid = request.Kind == CombatViewPreviewKind.ActionAvailabilities && availabilities != null;
                for (int i = 0; valid && i < availabilities.Count; i++)
                    valid = availabilities[i] != null && !availabilities[i].ActorId.IsEmpty && IsCurrentAvailability(availabilities[i]);
                if (!valid)
                    throw new System.InvalidOperationException("행동 조회 묶음의 전투·턴·원본 버전이 현재 요청과 다릅니다.");
            }
            // 이동 뒤 공격 응답(이동 견적 + 범위/공격)은 그 두 종류의 요청에만 있습니다. 그 요청에는 늘 이동 견적이 있고,
            // 이동이 성공했으면 승인 문맥도 있습니다(실패면 일반 이동 견적처럼 문맥이 없을 수 있음, 고스트 공격 설계 GA1).
            bool afterMoveRequest = request.Kind is CombatViewPreviewKind.MoveAttackRange or CombatViewPreviewKind.MoveAttack;
            if (afterMoveRequest || preview.IsAfterMoveAttack)
            {
                bool rangeRequest = request.Kind == CombatViewPreviewKind.MoveAttackRange;
                var context = preview.MovementContext;
                bool valid = afterMoveRequest && preview.Move.HasValue &&
                    (context == null ? !preview.Move.Value.CanMove :
                        context.ActorId == request.EntityId && context.BattleInstanceId == _combatRead.BattleInstanceId) &&
                    (preview.Range?.AttackerId ?? preview.Attack?.AttackerId ?? request.EntityId) == request.EntityId &&
                    (rangeRequest ? !preview.Attack.HasValue : !preview.Range.HasValue) &&
                    preview.Move.Value.CanMove == (rangeRequest ? preview.Range.HasValue : preview.Attack.HasValue);
                if (!valid)
                    throw new System.InvalidOperationException("이동 뒤 공격 미리보기의 종류·이동 견적·승인 문맥·개체·전투가 현재 요청과 다릅니다.");
            }
            _combatStore.InstallPreview(preview);
        }

        // 행동 가능 답이 지금 전투·턴·조회 원본 판에서 계산됐는지입니다. 단일 답과 묶음 답이 함께 씁니다.
        private bool IsCurrentAvailability(CombatActionAvailability availability) =>
            availability.SourceRevision != 0 && availability.SourceRevision == _combatRead.QueryRevision &&
            availability.BattleInstanceId == _combatRead.BattleInstanceId &&
            availability.ControllerTurnSequence == _combatRead.Current.CommandState.Turn.ControllerTurnSequence;

        public void Apply(CombatCommandTransition transition) => Apply(transition, holdDefeat: false);

        public void PublishPendingDefeat(CombatCommandTransition transition) => Apply(transition, holdDefeat: true);

        private void Apply(CombatCommandTransition transition, bool holdDefeat)
        {
            if (transition == null) throw new System.ArgumentNullException(nameof(transition));
            _guards.EnsureNoPendingDefeat();
            transition.Input.RequireAuthoritativeCalculation();
            if (transition.Input.ProcessingKind == CombatProcessingKind.Command &&
                transition.Input.Number <= _combatRead.HandledCommandNumber) return;
            _characterStore.ValidateCommandInput(transition.Input, _combatRead.Current?.Membership);
            if (transition.Input.ArtifactItems != null)
            {
                var currentItems = _artifactRead.Current.PlacedItems;
                if (currentItems.Count != transition.Input.ArtifactItems.Count || transition.Input.ArtifactItems.Any(expected =>
                    !currentItems.Any(item => item.InstanceId == expected.InstanceId && item.ArtifactId == expected.ArtifactId)))
                    throw new System.InvalidOperationException("명령 계산이 읽은 Artifact 배치 원본이 변경되었습니다.");
            }
            _guards.EnsureRunInProgress();
            if (!_combatRead.HasBattle) throw new System.InvalidOperationException("처리할 전투가 없습니다.");
            if (transition.Accepted && _combatRead.Completion != null)
                throw new System.InvalidOperationException("완료된 전투에는 게임 변경을 게시할 수 없습니다.");

            // 결과 번호를 포함한 모든 제안을 준비하고, 이후에는 설치만 수행한다.
            if (transition.InventoryChange != null && !transition.Input.ItemInventory.SameValues(transition.InventoryChange.Expected))
                throw new System.InvalidOperationException("명령 입력과 재고 변경의 기대값이 다릅니다.");
            PreparedItemInventoryChange items = transition.InventoryChange == null ? null : _items.Prepare(transition.InventoryChange);
            // 슬롯에서 발동한 명령도 계산 때 읽은 공용 재고와 일치해야 한다. 검증용 제안은 설치하지 않는다.
            if (transition.InventoryChange == null)
                _items.Prepare(new ItemInventoryChange(transition.Input.ItemInventory, transition.Input.ItemInventory));
            PreparedCharacterChanges characters = _characterStore.PrepareCommandChanges(transition.Characters, ActiveMembership(), transition.UndoMovement,
                transition.Events.OfType<CombatReinforcementEvent>().ToArray());
            SoulFieldSnapshot field = _combatStore.PrepareSoulField(transition.Field, transition.UndoMovement);
            PreparedCombatCommand command = _combatStore.PrepareCommand(transition,
                characters.Views.Select(c => c.ToFacts()).ToArray());
            var rewards = PrepareRewards(transition);
            var settlement = transition.RewardSettlement;
            int? kills = settlement != null && settlement.KillCount > 0
                ? _runStore.PrepareEnemiesDefeated(settlement.KillCount) : (int?)null;
            BattleCompletionTransaction.Prepared completion = transition.Completion == null ? null : _completion.Prepare(transition.Completion);
            // 종료된 명령은 완료 기록과 같은 거래로 설치해야 한다(저장소 간 원자성). 제안 내부의 일관성은 계약 생성자가 확인한다.
            if (transition.Accepted && transition.Outcome.IsStageEnded && completion == null)
                throw new System.InvalidOperationException("종료된 명령에는 일치하는 완료 제안이 필요합니다.");
            var pending = holdDefeat
                ? new PendingBattleDefeat(transition.Completion, _run.RunId, _combatRead.BattleInstanceId, command.Result.Sequence)
                : null;
            _combatStore.ValidateQueryRevision(command.ExpectedRevision);
            _characterStore.InstallChanges(characters);
            _combatStore.InstallSoulField(field);
            // Run 종료 요약은 완료 설치 순간의 처치 수·쓴 골드·획득 명성으로 만든다.
            // 그래서 이 걸음의 처치·재화를 완료보다 먼저 설치한다(Run 요약 설계 S5).
            if (kills.HasValue) _runStore.InstallEnemiesDefeated(kills.Value);
            if (rewards.Gold.HasValue) _currencyStore.InstallAmount(rewards.Gold.Value);
            if (rewards.Fame.HasValue) _fameStore.InstallAmount(rewards.Fame.Value);
            if (pending != null) _combatStore.InstallPendingDefeat(pending);
            else if (completion != null) InstallCompletion(completion);
            if (items != null) _items.Install(items);
            _combatStore.InstallCommand(command);
        }

        public bool TryFinalizeOrdinaryDefeat(long expectedBattleInstanceId)
        {
            var pending = _combatRead.PendingDefeat;
            if (pending == null || pending.BattleInstanceId != expectedBattleInstanceId ||
                _combatRead.BattleInstanceId != expectedBattleInstanceId || pending.RunId != _run.RunId ||
                _run.Outcome != RunOutcome.InProgress || !_combatRead.HasBattle ||
                _combatViewRead.PresentedResultSequence != pending.FinalResultSequence ||
                !_guards.MatchesSelection(pending.ChapterKey, pending.NodeId, pending.StageKey))
                return false;

            // 마지막 행동의 캐릭터·영혼·재화는 이미 게시했다. 현재 위치와 진행을 다시 검증하고 종료만 확정한다.
            var completion = _completion.Prepare(pending.Proposal, prepareSoulField: false);
            InstallCompletion(completion);
            return true;
        }

        private (int? Gold, int? Fame) PrepareRewards(CombatCommandTransition transition)
        {
            var input = transition.Input;
            if (input.GoldBalance.HasValue && input.GoldBalance.Value != _currencyRead.Amount ||
                input.FameBalance.HasValue && input.FameBalance.Value != _fameRead.Amount)
                throw new System.InvalidOperationException("보상 계산이 읽은 재화 잔액이 변경되었습니다.");
            // 정산·영수증·경험치 사건·잔액 제안이 서로 맞는지는 계약(CombatRewardConsistency)이 확인한다.
            // 옛 코드는 처치 골드 차이를 잔액 대조보다 먼저 계산했지만, 두 누적값이 모두 0 이상이라 넘치지 않으므로 순서가 결과를 바꾸지 않는다.
            CombatRewardChange change = CombatRewardConsistency.Validate(transition);
            if (change == null) return (null, null);
            return (_currencyStore.PrepareAmount(change.ExpectedGold, change.FinalGold),
                _fameStore.PrepareAmount(change.ExpectedFame, change.FinalFame));
        }

        private void InstallCompletion(BattleCompletionTransaction.Prepared prepared)
        {
            _completion.Install(prepared);
            _checkpoint = default;
        }

        public void EndBattle()
        {
            _guards.EnsureNoPendingDefeat();
            _characterStore.EndBattle();
            _combatStore.EndBattle();
            _checkpoint = default;
        }
    }
}
