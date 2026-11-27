using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Hud;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Selection
{
    /// <summary>선택 검증, 정보 갱신, 직접 선택의 효과음 호출을 조정합니다.</summary>
    internal sealed class CombatInspectionPresenter
    {
        private readonly CombatSelectionState _selection;
        private readonly ICombatInspectionFactsReader _facts;
        private readonly CombatInspectionInfoMapper _mapper;
        private readonly CombatUnitInfo _panel;
        private readonly CombatInputSounds _sounds;
        private Action _selectionChanged;
        internal void BindSelectionChanged(Action changed) => _selectionChanged = changed;
        private IReadOnlyList<OwnedCharacterRecord> _owned = Array.Empty<OwnedCharacterRecord>();
        private IReadOnlyList<OwnedCharacterStatsSnapshot> _ownedStats = Array.Empty<OwnedCharacterStatsSnapshot>();
        // 같은 표시에서 받은 전투 중 불변 설정을 보관하고, 연출 중에는 최신 Buffer를 다시 읽지 않습니다.
        private BattleTraitSettings _traitSettings;
        private PlayerSkillBattleState _playerSkill;
        // 2장 꼬리 보스 표시 사실입니다(같은 게시, 결과 끝마다 받음 — 보스 패턴 정보창 설계 BI5). 일반 전투면 null입니다.
        private TailBossPresentation _tailBoss;
        // 입력이 판과 유닛을 대조한 범위 답입니다. 공격 방식과 1장 음파 보스 패턴을 여기서 읽습니다.
        private UnitAttackRangeResult? _rangeAnswer;
        private int _generation;
        private bool _released;
        internal CombatInspectionPresenter(CombatSelectionState selection, ICombatInspectionFactsReader facts,
            CombatInspectionInfoMapper mapper, CombatUnitInfo panel, CombatInputSounds sounds, Action selectionChanged)
        {
            _selection = selection ?? throw new ArgumentNullException(nameof(selection));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _panel = panel != null ? panel : throw new ArgumentNullException(nameof(panel));
            _sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));
            _selectionChanged = selectionChanged;
            _panel.BindInspection(ReadSelection);
        }
        internal void Synchronize(in CombatDisplayValues values)
        {
            if (_released) return;
            var state = values.State;
            _traitSettings = state.TraitSettings;
            _playerSkill = state.CommandState.PlayerSkill;
            _tailBoss = values.TailBoss;
            _owned = values.Owned;
            _ownedStats = values.OwnedStats;
            _selection.Synchronize(state.CommandState.Turn.StagePhase);
        }
        internal void SelectCell(CellCoord? cell)
        {
            if (_released) return;
            _selection.SelectCell(cell);
            Refresh();
        }
        internal void SelectPicked(EntityId entity, bool fromInput)
        {
            if (_released) return;
            _selection.SelectPicked(entity);
            Refresh(fromInput);
        }

        internal bool TrySelectActor(EntityId actor)
        {
            if (_released || !_selection.TrySelectActor(actor)) return false;
            Refresh(fromInput: true);
            return true;
        }

        internal TargetingMethodSpec ReadSelectedAttackMethod(long queryRevision)
        {
            if (_released) return null;
            EntityId actor = _selection.SelectedActorId;
            if (RangeAnswerOf(actor) is UnitAttackRangeResult range && range.SourceRevision == queryRevision)
                return range.AttackMethod?.Method;

            // 범위 답을 기다리는 동안에는 이미 게시된 보유 유닛의 기본 공격 방식을 사용합니다.
            if (actor.IsEmpty || !_facts.TryGet(actor, out var facts) || facts.Character?.OwnedId is not CharacterInstanceId ownedId)
                return null;
            for (int i = 0; i < _ownedStats.Count; i++)
            {
                var item = _ownedStats[i];
                if (item.OwnedId == ownedId) return item.AttackPattern?.Method;
            }
            return null;
        }

        internal CombatInspectionInfo ReadSelection()
        {
            if (_released || !_facts.TryGet(_selection.SelectedEntityId, out var facts)) return null;
            if (_traitSettings == null)
                throw new InvalidOperationException("[CombatInspectionPresenter] 선택 정보를 표시하기 전에 전투 특성 설정을 연결해야 합니다.");
            UnitAttackRangeResult? range = RangeAnswerOf(facts.Id);
            return _mapper.Map(facts, _owned, facts.Character != null ? _traitSettings.For(facts.Character) : null,
                _ownedStats, _tailBoss, range, _playerSkill);
        }

        /// <summary>
        /// 입력이 고른 유닛의 범위 답을 넘깁니다. 정보창에 쓰는 패턴이나 곡사 여부가 바뀔 때 다시 그립니다.
        /// </summary>
        internal void ShowRangeAnswer(UnitAttackRangeResult answer)
        {
            if (_released) return;
            UnitAttackRangeResult? before = RangeAnswerOf(_selection.SelectedEntityId);
            _rangeAnswer = answer;
            RedrawIfChanged(before);
        }

        /// <summary>범위 답을 지우고 해당 답으로 표시하던 내용을 갱신합니다.</summary>
        internal void ClearRangeAnswer()
        {
            if (_released || !_rangeAnswer.HasValue) return;
            UnitAttackRangeResult? before = RangeAnswerOf(_selection.SelectedEntityId);
            _rangeAnswer = null;
            RedrawIfChanged(before);
        }

        // 유닛을 바꾼 직후에는 이전 유닛의 답을 쓰지 않습니다.
        private UnitAttackRangeResult? RangeAnswerOf(EntityId id) =>
            _rangeAnswer is UnitAttackRangeResult answer && !id.IsEmpty && answer.UnitId == id ? answer : null;

        // 정보창 내용만 다시 씁니다. 선택이 바뀐 것이 아니라 선택 강조·HUD 선택은 맞추지 않습니다. 열려 있을 때만(여닫기는 배치 표시가 맡음).
        private void RedrawIfChanged(UnitAttackRangeResult? before)
        {
            UnitAttackRangeResult? after = RangeAnswerOf(_selection.SelectedEntityId);
            bool attackSourceChanged = before.HasValue != after.HasValue ||
                before?.AttackMethod?.Kind != after?.AttackMethod?.Kind;
            if ((!ReferenceEquals(before?.Stage1Boss, after?.Stage1Boss) || attackSourceChanged) &&
                _panel.gameObject.activeSelf)
                _panel.ShowSelection();
        }
        internal void Refresh() => Refresh(fromInput: false);

        private void Refresh(bool fromInput)
        {
            if (_released) return;
            int generation = _generation;
            _selection.ValidateSelection();
            var selected = _selection.SelectedEntityId;
            _selectionChanged?.Invoke();
            if (_released || generation != _generation || selected != _selection.SelectedEntityId) return;
            if (fromInput && _selection.IsCombat && _facts.TryGet(selected, out var facts) &&
                facts.Character != null && facts.Owner == Owner.Player)
                _sounds.PlayPick(facts.Character.CharacterKey, facts.Character.Owner);
            _panel.ShowSelection();
        }
        internal void Clear()
        {
            _generation++;
            _selection.Clear();
            _owned = Array.Empty<OwnedCharacterRecord>();
            _ownedStats = Array.Empty<OwnedCharacterStatsSnapshot>();
            _traitSettings = null;
            _playerSkill = null;
            _tailBoss = null;
            _rangeAnswer = null;
        }
        internal void Release()
        {
            if (_released) return;
            _released = true;
            Clear();
            _panel.BindInspection(null);
        }
    }
}
