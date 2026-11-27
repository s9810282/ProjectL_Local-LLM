using System;
using System.Globalization;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>끝난 여정의 결과와 통계를 표시하고 전투 완료 확인을 한 번 전달합니다.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby", sourceAssembly: "ProjectL.Systems", sourceClassName: "LobbyRunSummaryUI")]
    [DisallowMultipleComponent]
    public sealed class EndingRunSummaryUI : UIBase, IUIInputReceiver
    {
        private const int CloseSlot = 0;
        private const int RetrySlot = 1;

        [SerializeField] private TMP_Text stageText;
        [SerializeField] private TMP_Text outcomeText;
        [SerializeField] private TMP_Text goldSpentText;
        [SerializeField] private TMP_Text fameEarnedText;
        [SerializeField] private TMP_Text enemiesDefeatedText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button retryButton;

        private UIInputBinding _closeBinding;
        private UIInputBinding _retryBinding;
        private Navigation _closeNavigation;
        private Navigation _retryNavigation;
        private IUISystemService _ui;
        private Action _confirmed;
        private Func<DefeatChoice, bool> _chooseDefeat;
        private bool _choosing;
        private RunSummary _lastShown;
        private bool _initialized;
        private bool _isOpen;
        private bool _hideInProgress;

        public override UIId ID => UIId.EndingRunSummary;
        public bool IsOpen => _isOpen;

        private bool HasChoice => _confirmed != null || _chooseDefeat != null;
        private bool CanReceive => _isOpen && !_hideInProgress && !_choosing && HasChoice && isActiveAndEnabled;

        public EndingRunSummaryUI() => Policy = UIOpenPolicy.Parallel;

        public override void BindUISystemService(IUISystemService service)
        {
            base.BindUISystemService(service);
            _ui = service;
        }

        /// <summary>현재 Core가 확정한 요약을 표시합니다. RunId 대신 요약 객체 참조로 중복 표시를 막습니다.</summary>
        internal void Present(RunSummary summary, string stage, Action confirmed)
        {
            if (summary == null)
                throw new ArgumentNullException(nameof(summary));
            if (confirmed == null)
                throw new ArgumentNullException(nameof(confirmed));
            if (string.IsNullOrWhiteSpace(stage))
                throw new ArgumentException("완료 스테이지의 표시 번호가 필요합니다.", nameof(stage));
            if (_ui == null || _isOpen || HasChoice || ReferenceEquals(_lastShown, summary))
                throw new InvalidOperationException("[EndingRunSummaryUI] UI 연결 뒤 아직 표시하지 않은 요약을 한 번만 열 수 있습니다.");
            SetValues(summary.GoldSpent, summary.FameEarned, summary.EnemiesDefeated);
            stageText.text = $"STAGE {stage}";
            outcomeText.text = summary.Outcome == RunOutcome.Victory ? "최종 승리" : "패배";
            _confirmed = confirmed;
            OpenPrepared();
            _lastShown = summary;
        }

        internal void PresentPendingDefeat(string stage, (int GoldSpent, int FameEarned, int EnemiesDefeated) statistics,
            Func<DefeatChoice, bool> choose)
        {
            if (choose == null) throw new ArgumentNullException(nameof(choose));
            if (string.IsNullOrWhiteSpace(stage))
                throw new ArgumentException("패배한 스테이지의 표시 번호가 필요합니다.", nameof(stage));
            if (_ui == null || _isOpen || HasChoice)
                throw new InvalidOperationException("[EndingRunSummaryUI] UI 연결 뒤 패배 선택을 한 번만 열 수 있습니다.");

            SetValues(statistics.GoldSpent, statistics.FameEarned, statistics.EnemiesDefeated);
            stageText.text = $"STAGE {stage}";
            outcomeText.text = "패배";
            _chooseDefeat = choose;
            OpenPrepared();
        }

        private void OpenPrepared()
        {
            // 뒤로가기와 화면 등록은 UISystem의 기존 결과 표시 수명을 따릅니다.
            _ui.OpenUI(ID, true);
            if (!_isOpen)
                throw new InvalidOperationException("[EndingRunSummaryUI] 여정 기록 패널을 열 수 없습니다.");
        }

        internal void Dismiss()
        {
            if (_ui != null)
                _ui.CloseUI(ID);
        }

        private void Awake() => EnsureInitialized();

        private void OnDisable()
        {
            if (_initialized)
                Hide();
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null)
                throw new ArgumentNullException(nameof(resolver));
        }

        public override void GetUIData(IServiceModule query)
        {
            if (query == null)
                throw new ArgumentNullException(nameof(query));
        }

        public override void Open()
        {
            if (_isOpen || _hideInProgress)
                return;
            Validate();
            if (!HasChoice)
                throw new InvalidOperationException("[EndingRunSummaryUI] 여정 기록과 확인 동작을 준비한 뒤 열어야 합니다.");
            if (!enabled || (transform.parent != null && !transform.parent.gameObject.activeInHierarchy))
                throw new InvalidOperationException("[EndingRunSummaryUI] 컴포넌트와 부모 UI 계층이 활성 상태여야 합니다.");
            EnsureInitialized();
            _isOpen = true;
            gameObject.SetActive(true);
            if (!_isOpen)
                return;
            RefreshInputState();
            RefreshSelection();
        }

        public override void Hide()
        {
            if (_hideInProgress)
                return;
            EnsureInitialized();
            _isOpen = false;
            _confirmed = null;
            _chooseDefeat = null;
            _hideInProgress = true;
            try
            {
                _closeBinding.OnHoverExit();
                _retryBinding.OnHoverExit();
                RefreshInputState();
                ClearSelection();
                gameObject.SetActive(false);
            }
            finally
            {
                _hideInProgress = false;
            }
        }

        /// <summary>창을 열지 않고 전달받은 음이 아닌 세 수치를 표시합니다.</summary>
        public void SetValues(int goldSpent, int fameEarned, int enemiesDefeated)
        {
            if (goldSpent < 0)
                throw new ArgumentOutOfRangeException(nameof(goldSpent), "쓴 골드는 음수일 수 없습니다.");
            if (fameEarned < 0)
                throw new ArgumentOutOfRangeException(nameof(fameEarned), "획득 명성은 음수일 수 없습니다.");
            if (enemiesDefeated < 0)
                throw new ArgumentOutOfRangeException(nameof(enemiesDefeated), "처치 수는 음수일 수 없습니다.");
            EnsureInitialized();
            goldSpentText.text = goldSpent.ToString("N0", CultureInfo.InvariantCulture);
            fameEarnedText.text = fameEarned.ToString("N0", CultureInfo.InvariantCulture);
            enemiesDefeatedText.text = enemiesDefeated.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>표시나 입력 상태를 바꾸기 전에 필수 참조와 패널 계층을 검사합니다.</summary>
        public void Validate()
        {
            if (stageText == null || !stageText.transform.IsChildOf(transform))
                throw new InvalidOperationException($"[EndingRunSummaryUI] '{name}'의 stageText에 여정 기록 패널 안의 StageText를 연결하세요.");
            if (outcomeText == null || !outcomeText.transform.IsChildOf(transform))
                throw new InvalidOperationException($"[EndingRunSummaryUI] '{name}'의 outcomeText에 여정 기록 패널 안의 Outcome을 연결하세요.");
            if (goldSpentText == null)
                throw new InvalidOperationException("[EndingRunSummaryUI] EndingRunSummary의 goldSpentText 참조가 필요합니다.");
            if (fameEarnedText == null)
                throw new InvalidOperationException("[EndingRunSummaryUI] EndingRunSummary의 fameEarnedText 참조가 필요합니다.");
            if (enemiesDefeatedText == null)
                throw new InvalidOperationException("[EndingRunSummaryUI] EndingRunSummary의 enemiesDefeatedText 참조가 필요합니다.");
            if (closeButton == null)
                throw new InvalidOperationException("[EndingRunSummaryUI] EndingRunSummary의 closeButton 참조가 필요합니다.");
            if (retryButton == null || retryButton == closeButton || !retryButton.transform.IsChildOf(transform))
                throw new InvalidOperationException("[EndingRunSummaryUI] UIId.EndingRunSummary의 별도 RetryButton을 연결하세요.");
            if (!goldSpentText.transform.IsChildOf(transform) ||
                !fameEarnedText.transform.IsChildOf(transform) ||
                !enemiesDefeatedText.transform.IsChildOf(transform) ||
                !closeButton.transform.IsChildOf(transform))
                throw new InvalidOperationException("[EndingRunSummaryUI] 결과 텍스트와 closeButton은 여정 기록 패널 안에 있어야 합니다.");
            if (goldSpentText == fameEarnedText || goldSpentText == enemiesDefeatedText ||
                fameEarnedText == enemiesDefeatedText)
                throw new InvalidOperationException("[EndingRunSummaryUI] 세 결과 텍스트는 서로 다른 컴포넌트여야 합니다.");
            if (closeButton.onClick.GetPersistentEventCount() > 0 || retryButton.onClick.GetPersistentEventCount() > 0)
                throw new InvalidOperationException("[EndingRunSummaryUI] 확인·Retry 입력은 UIInputBinding으로 연결해야 합니다.");
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (!CanReceive)
                return;
            if (slot == RetrySlot && _chooseDefeat != null && retryButton.IsActive() && retryButton.IsInteractable())
            {
                ChooseDefeat(DefeatChoice.RestartStage);
                return;
            }
            if (slot != CloseSlot || !closeButton.IsActive() || !closeButton.IsInteractable())
                return;
            if (_chooseDefeat != null)
            {
                ChooseDefeat(DefeatChoice.EndRun);
                return;
            }

            Action confirmed = _confirmed;
            _confirmed = null;
            _ui.CloseUI(ID);
            confirmed();
        }

        private void ChooseDefeat(DefeatChoice choice)
        {
            _choosing = true;
            try
            {
                // 재시도는 전투 표시를 교체하며 현재 결과 창을 먼저 닫을 수 있습니다.
                if (_chooseDefeat(choice) && _isOpen)
                    _ui.CloseUI(ID);
            }
            finally { _choosing = false; }
        }

        // 확인 버튼에는 별도 호버 동작이 없습니다. 시각·오디오 상태는 Button과 UIInputBinding이 맡습니다.
        void IUIInputReceiver.HoverEnter(int slot)
        {
        }

        void IUIInputReceiver.HoverExit(int slot)
        {
        }

        private void EnsureInitialized()
        {
            Validate();
            if (_initialized)
                return;
            _closeBinding = UIInputBinding.Attach(closeButton, this, CloseSlot);
            _retryBinding = UIInputBinding.Attach(retryButton, this, RetrySlot);
            _closeNavigation = closeButton.navigation;
            _retryNavigation = retryButton.navigation;
            _initialized = true;
            RefreshInputState();
            gameObject.SetActive(false);
        }

        private void RefreshInputState()
        {
            bool pendingDefeat = CanReceive && _chooseDefeat != null;
            closeButton.interactable = CanReceive;
            retryButton.interactable = pendingDefeat;
            closeButton.navigation = pendingDefeat
                ? new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = retryButton }
                : _closeNavigation;
            retryButton.navigation = pendingDefeat
                ? new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = closeButton }
                : _retryNavigation;
        }

        private void RefreshSelection()
        {
            if (!CanReceive || !closeButton.IsActive() || !closeButton.IsInteractable())
            {
                ClearSelection();
                return;
            }
            EventSystem events = EventSystem.current;
            if (events == null || events.alreadySelecting)
                return;
            events.SetSelectedGameObject(closeButton.gameObject);
            // 선택 콜백이 창을 닫거나 입력을 해제했다면 방금 지정한 선택도 정리합니다.
            if (!CanReceive)
                ClearSelection();
        }

        private void ClearSelection()
        {
            EventSystem events = EventSystem.current;
            if (events == null || events.alreadySelecting)
                return;
            GameObject selected = events.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

    }
}
