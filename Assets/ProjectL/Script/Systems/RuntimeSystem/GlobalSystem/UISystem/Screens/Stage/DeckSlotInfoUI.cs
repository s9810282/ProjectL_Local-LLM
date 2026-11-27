using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Deck;
using ProjectL.Systems.ServiceKeys.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>덱 공용 상세창의 등록·입력·포커스 수명을 맡습니다. 표시 기능은 내부 위젯에 전달합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class DeckSlotInfoUI : UIBase, IUIInputReceiver, IUnitInfoCloseReceiver
    {
        [SerializeField] private UnitInfoPanelView panelView;
        private IDeckSlotInfoReceiver _input;
        private IPlayerSkillVisualTableQuery _skillVisuals;
        private IPlayerSkillUpgradeAvailabilityRead _roster;
        private bool _prepared;
        private bool _opened;
        private GameObject _previousSelection;

        public DeckSlotInfoUI() => Policy = UIOpenPolicy.Parallel;
        public override UIId ID => UIId.DeckSlotInfo;
        public override UIId ParentID => UIId.DeckEdit;

        public override void GetUIData(IServiceModule query)
        {
            base.GetUIData(query);
            _skillVisuals = (query as IHasViewQuery)?.ViewQuery.PlayerSkillVisualTableQuery ??
                throw DeckSlotInfoReferences.Error(transform, "액티브 스킬 표시를 위한 View DB가 필요합니다.");
            DeckSlotInfoReferences.RequireChild(panelView, transform, nameof(panelView));
            panelView.BindVisuals(query);
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            base.BindUIService(resolver);
            _roster = resolver.GetService(SystemGroupsService.InGame).CoreGroup.Characters;
        }

        internal void Validate()
        {
            DeckSlotInfoReferences.RequireChild(panelView, transform, nameof(panelView));
            panelView.ValidateReferences();
        }

        internal void BindInput(IDeckSlotInfoReceiver input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            Prepare();
            _input = input;
        }

        internal void Render(DeckEditCardModel card, string displayName, Sprite portrait, ITraitVisualTableQuery traits,
            RunId runId, long rosterRevision)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            Prepare();
            // 필수 특성 데이터를 먼저 변환하여 오류가 나면 일부 수치만 갱신하지 않습니다.
            UnitCardTraitContent[] contents = card.Stats == null ? Array.Empty<UnitCardTraitContent>() :
                UnitCardTraitContent.Create(traits, card.Stats.TraitKeys.Span, card.DescriptionSource);
            if (card.IsMain && card.DescriptionSource != null)
                contents = UnitCardTraitContent.WithOwnedPlayerSkill(contents, _skillVisuals, _roster, card.OwnedId,
                    runId, rosterRevision);
            var content = new UnitInfoContent(card.Category,
                string.IsNullOrWhiteSpace(displayName) ? card.CharacterKey.ToString() : displayName, portrait,
                card.Level, card.Stats?.MaxHealth, card.Stats?.AttackPower, card.Stats?.PhysicalDefense,
                card.Stats?.MoveRange, card.Stats?.AttackRange, contents, card.Stats?.MoveMethod);
            panelView.Render(content, card.DescriptionSource?.Experience, card.DescriptionSource?.AttackPattern);
        }

        public override void Open()
        {
            Prepare();
            if (_input == null)
                throw DeckSlotInfoReferences.Error(transform, "Open 전에 상세창 입력 수신자 바인딩이 필요합니다.");
            if (!_opened)
                _previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _opened = true;
            base.Open();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(panelView.CloseButton.gameObject);
        }

        private void Prepare()
        {
            if (_prepared) return;
            Validate();
            panelView.Bind(this, this, showNavigation: true);
            _prepared = true;
        }

        void IUIInputReceiver.Click(int slot)
        {
            // 바인딩 전 대기와 숨겨진 화면의 입력은 정상적으로 무시합니다.
            if (!isActiveAndEnabled || !_opened || _input == null) return;
            switch (slot)
            {
                case UnitInfoPanelView.CloseSlot: CloseUnitInfo(); break;
                case UnitInfoPanelView.PreviousSlot: _input.MoveSlotInfo(-1); break;
                case UnitInfoPanelView.NextSlot: _input.MoveSlotInfo(1); break;
            }
        }
        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        private void CloseUnitInfo()
        {
            if (isActiveAndEnabled && _opened) _input?.CloseSlotInfo();
        }

        void IUnitInfoCloseReceiver.CloseUnitInfo() => CloseUnitInfo();

        protected override void OnUIHidden()
        {
            _opened = false;
            GameObject previous = _previousSelection;
            _previousSelection = null;
            EventSystem events = EventSystem.current;
            if (events != null)
            {
                if (previous != null && previous.activeInHierarchy) events.SetSelectedGameObject(previous);
                else if (events.currentSelectedGameObject != null &&
                    events.currentSelectedGameObject.transform.IsChildOf(transform)) events.SetSelectedGameObject(null);
            }
            _input?.SlotInfoHidden();
        }
    }
}
