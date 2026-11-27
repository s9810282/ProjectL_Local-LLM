using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageInput;
using ProjectL.Systems.ServiceKeys.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>배치 단계의 전투 진입 버튼입니다. 국면·대기 사실은 전투 View가 전달합니다.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleChangerUI : UIBase, IUIInputReceiver
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 이 기능의 계측 정의입니다. 일반 배포 빌드에서는 선언과 호출을 함께 제외합니다.
        private static readonly Unity.Profiling.ProfilerMarker _profileUIPhaseButtonClick = new("Combat.Action.UI.PhaseButton.Click");
        private static readonly Unity.Profiling.ProfilerMarker _profileUIPhaseButtonHoverEnter = new("Combat.Action.UI.PhaseButton.HoverEnter");
        private static readonly Unity.Profiling.ProfilerMarker _profileUIPhaseButtonHoverExit = new("Combat.Action.UI.PhaseButton.HoverExit");
#endif

        [SerializeField] private Button button;
        // 단축키 안내 글자는 꾸밈이라 선택 칸입니다. 비워 두면 키 글자를 쓰지 않습니다(씬마다 글자 오브젝트를 넣는 시점이 달라서).
        [Tooltip("버튼의 단축키 글자입니다. 키 설정의 전투 개시 키를 \"[Space]\" 꼴로 씁니다. 버튼과 함께 숨도록 이 오브젝트 아래에 둡니다. 비워 두면 쓰지 않습니다.")]
        [SerializeField] private TMP_Text keyText;
        private IUISystemService _ui;
        private IStageInputReceiver _input;
        // 단축키 안내 글자의 키 이름 원본입니다(키 설정 화면과 같은 서비스).
        private IKeyBindingService _keys;
        private bool _inputAttached;
        private bool _shown;

        public BattleChangerUI() => Policy = UIOpenPolicy.Parallel;
        public override UIId ID => UIId.BattleChanger;
        /// <summary>튜토리얼이 실제 버튼의 가장자리를 표시할 때 읽는 영역입니다.</summary>
        internal RectTransform ButtonRect => button != null
            ? (RectTransform)button.transform
            : throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger의 button 참조가 없습니다.");

        public override void BindUISystemService(IUISystemService service)
        {
            base.BindUISystemService(service);
            _ui = service;
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            ValidateReferences();
            // 단축키 안내 글자는 키 설정 화면(KeySettingUI)과 같은 경로로 키 설정 서비스를 받습니다.
            _keys = resolver.GetService(SystemGroupsService.Global).InputServiceCommand.KeyBindings
                ?? throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger에 키 설정 서비스(IKeyBindingService)가 없습니다.");
            if (!_inputAttached)
            {
                UIInputBinding.Attach(button, this, 0);
                _inputAttached = true;
            }
            if (isActiveAndEnabled)
                RefreshKeyHint();
        }

        public override void GetUIData(IServiceModule query) { }

        internal void BindInput(IStageInputReceiver input)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
        }

        internal void Refresh(in CombatInputFacts facts, bool suspended)
        {
            bool visible = !suspended && facts.IsBattleDisplayed && facts.HasBattle
                && !facts.HasCompletion && facts.StagePhase == StagePhase.Deployment
                && !facts.HasPendingCommand && !facts.IsPresenting && !facts.IsFinalizing;
            ValidateReferences();
            button.interactable = visible && CombatInputPolicy.CanSubmit(
                facts, facts.HasPendingCommand, CombatViewCommandKind.EnterCombat);
            SetVisible(visible);
        }

        internal void UnbindInput()
        {
            SetVisible(false);
            _input = null;
        }

        private void SetVisible(bool visible)
        {
            if (_shown == visible) return;
            if (_ui == null)
                throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger의 UISystem 연결이 필요합니다.");
            if (visible) _ui.OpenUI(ID, true);
            else _ui.CloseUI(ID);
        }

        public override void Open()
        {
            ValidateReferences();
            if (_input == null)
                throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger의 전투 입력 연결이 필요합니다.");
            RefreshKeyHint();
            _shown = true;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// 버튼의 단축키 안내 글자를 지금 키로 다시 씁니다. 버튼이 열릴 때마다 부르므로, 설정에서 키를 바꾸면 다음에 버튼이 보일 때 맞춰집니다.
        /// 열기는 UISystem이 서비스 연결(<see cref="BindUIService"/>) 뒤에만 부르므로, 글자 칸이 있는데 서비스가 없으면 구성 오류입니다.
        /// </summary>
        private void RefreshKeyHint()
        {
            if (keyText == null)
                return;
            if (_keys == null)
                throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger의 키 설정 서비스가 연결되기 전에 열렸습니다(BindUIService 필요).");
            StageInputKeyHints.Apply(keyText, _keys, KeyBindingAction.EnterCombat);
        }

        public override void Hide()
        {
            _shown = false;
            gameObject.SetActive(false);
        }

        void IUIInputReceiver.Click(int slot)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileUIPhaseButtonClickSample = _profileUIPhaseButtonClick.Auto();
#endif

            if (slot != 0 || !isActiveAndEnabled || !button.IsInteractable()) return;
            IStageInputReceiver input = _input
                ?? throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger의 전투 입력이 해제되었습니다.");
            SetVisible(false);
            input.EnterCombatRequested();
        }

        void IUIInputReceiver.HoverEnter(int slot) {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileUIPhaseButtonHoverEnterSample = _profileUIPhaseButtonHoverEnter.Auto();
#endif
 }
        void IUIInputReceiver.HoverExit(int slot) {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            using var profileUIPhaseButtonHoverExitSample = _profileUIPhaseButtonHoverExit.Auto();
#endif
 }

        private void ValidateReferences()
        {
            if (button == null)
                throw new InvalidOperationException("[BattleChangerUI] UIId.BattleChanger의 button 참조가 필요합니다.");
        }
    }
}
