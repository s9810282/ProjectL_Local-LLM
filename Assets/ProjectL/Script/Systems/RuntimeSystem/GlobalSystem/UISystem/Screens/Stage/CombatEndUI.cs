using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Combat;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Core;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CombatSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Hud;
using ProjectL.Systems.ServiceKeys.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage
{
    /// <summary>승리·패배·포기 완료를 표시하고 기존 완료 확인 입구를 한 번 호출합니다. 보상을 지급하지 않습니다.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatEndUI : UIBase, IUIInputReceiver
    {
        [SerializeField] private EndingRunSummaryUI ending;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private TMP_Text victoryStage;
        [SerializeField] private TMP_Text victoryGold;
        [SerializeField] private TMP_Text victoryReputation;
        [SerializeField] private CombatRewardSlot[] characters;
        [SerializeField] private Button confirmButton;
        [Tooltip("각 레벨 구간을 채우는 시간입니다. 중간 요구 경험치를 재계산하지 않고 비율만 연출합니다.")]
        [SerializeField, Min(0.01f)] private float experienceSegmentSeconds = 0.65f;

        private IUISystemService _ui;
        private IUnitVisualTableQuery _visuals;
        private IStageProgressBufferReadSink _stages;
        private IRunProgressBufferReadSink _run;
        private IBufferQuery _buffers;
        private Action _confirmed;
        private bool _inputBound;
        private bool _shown;

        public CombatEndUI() => Policy = UIOpenPolicy.Parallel;
        public override UIId ID => UIId.CombatEnd;

        public override void BindUISystemService(IUISystemService service)
        {
            base.BindUISystemService(service);
            _ui = service;
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            ValidateReferences();
            var buffers = resolver.GetService(BufferSystemKey.Buffer);
            _stages = buffers.StageProgressReadSink
                ?? throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd의 StageProgress Buffer가 없습니다.");
            _run = buffers.RunProgressReadSink
                ?? throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd의 RunProgress Buffer가 없습니다.");
            _buffers = buffers;
            if (!_inputBound)
            {
                UIInputBinding.Attach(confirmButton, this, 0);
                _inputBound = true;
            }
        }

        public override void GetUIData(IServiceModule query) { }

        internal void Configure(IUnitVisualTableQuery visuals)
        {
            _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
        }

        internal void Present(BattleCompletionChanges completion, Action confirmed)
        {
            if (completion == null) throw new ArgumentNullException(nameof(completion));
            if (confirmed == null) throw new ArgumentNullException(nameof(confirmed));
            ValidateReferences();
            if (_ui == null || !_inputBound || _visuals == null || _stages == null || _run == null)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd의 UISystem·입력·외형·Buffer 연결이 필요합니다.");
            if (_shown || _confirmed != null || ending.IsOpen)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd에 이미 완료가 표시되어 있습니다.");

            if (completion.Outcome.Outcome == StageOutcome.Defeat || _run.Outcome == RunOutcome.Victory)
            {
                ending.Present(ReadRunSummary(completion), ReadStage(completion), confirmed);
                return;
            }

            // 모든 필수 데이터·자원을 검증한 뒤 표시 상태를 변경합니다.
            BattleRewardReceipt reward = completion.Rewards
                ?? throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd: 승리 보상 영수증이 없습니다.");
            if (reward.ClearParticipantIds.Count > characters.Length)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd: 최초 배치 참가자가 4개 슬롯보다 많습니다.");
            var rows = new CharacterRewardReceipt[reward.ClearParticipantIds.Count];
            var icons = new Sprite[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                foreach (CharacterRewardReceipt row in reward.Characters)
                    if (row.CharacterId == reward.ClearParticipantIds[i]) { rows[i] = row; break; }
                if (rows[i] == null)
                    throw new InvalidOperationException($"[CombatEndUI] 참가자 {reward.ClearParticipantIds[i]}의 보상 행이 없습니다.");
                icons[i] = _visuals.GetUnitVisual(rows[i].CharacterKey).InfoIcon;
            }

            string stage = ReadStage(completion);
            ClearWidgets();
            victoryPanel.SetActive(true);
            victoryStage.text = stage;
            victoryGold.SetText("+{0}", reward.TotalGoldEarned);
            victoryReputation.SetText("+{0}", reward.ClearFame);
            for (int i = 0; i < rows.Length; i++)
                characters[i].Show(rows[i], icons[i], experienceSegmentSeconds);
            _confirmed = confirmed;
            confirmButton.interactable = true;
            confirmButton.gameObject.SetActive(true);
            _ui.OpenUI(ID, true);
        }

        internal void PresentPendingDefeat(PendingBattleDefeat defeat, Func<DefeatChoice, bool> choose)
        {
            if (defeat == null) throw new ArgumentNullException(nameof(defeat));
            if (choose == null) throw new ArgumentNullException(nameof(choose));
            ValidateReferences();
            if (_buffers == null || _stages == null)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd의 패배 통계 Buffer가 연결되어야 합니다.");
            if (_shown || _confirmed != null || ending.IsOpen)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd에 이미 완료가 표시되어 있습니다.");
            if (!_buffers.TryReadPendingDefeatStatistics(defeat.BattleInstanceId, out var statistics))
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd의 패배 선택과 일치하는 통계가 없습니다.");

            ending.PresentPendingDefeat(ReadStage(defeat.ChapterKey, defeat.NodeId.Value, defeat.StageKey.Value),
                statistics, choose);
        }

        private string ReadStage(BattleCompletionChanges completion)
        {
            var reward = completion.Rewards;
            if (reward != null)
                return StageLabel(completion.Progression.ChapterKey, reward.StageDepth);
            return ReadStage(completion.Progression.ChapterKey, completion.Progression.NodeId.Value,
                completion.Progression.StageKey.Value);
        }

        private string ReadStage(int chapterKey, int nodeId, int stageKey)
        {
            foreach (StageProgressData stage in _stages.GetStages(chapterKey))
                if (stage.NodeId == nodeId && stage.StageKey == stageKey)
                    return StageLabel(chapterKey, stage.Depth);
            throw new InvalidOperationException($"[CombatEndUI] 결과 노드 {nodeId}의 스테이지 좌표가 없습니다.");
        }

        /// <summary>
        /// "챕터-몇 번째 칸" 글자입니다. 노드는 늘 깊이 1씩 나아가고 비전투 노드도 한 칸을 차지하므로 깊이가 그 챕터에서 몇 번째 스테이지인지입니다.
        /// 챕터는 그 전투의 완료 기록 값이라, 보스 승리 뒤 다음 챕터로 넘어가도 이긴 챕터 번호가 나옵니다.
        /// </summary>
        private static string StageLabel(int chapterKey, int depth) => $"{chapterKey}-{depth}";

        /// <summary>
        /// 패배·포기의 종료 영수증은 전투 완료에, 최종 승리의 영수증은 챕터 완료 후 Run에 기록됩니다.
        /// </summary>
        private RunSummary ReadRunSummary(BattleCompletionChanges completion)
        {
            RunSummary summary = _run.LastSummary;
            bool victory = completion.Outcome.Outcome == StageOutcome.Victory;
            RunCompletionReceipt receipt = victory ? _run.Completion : completion.RunCompletion;
            var progress = completion.Progression;
            if (receipt == null || summary == null || !ReferenceEquals(summary.Completion, receipt) ||
                summary.Outcome != (victory ? RunOutcome.Victory : RunOutcome.Defeat) ||
                receipt.ChapterKey != progress.ChapterKey || receipt.NodeId != progress.NodeId || receipt.StageKey != progress.StageKey)
                throw new InvalidOperationException("[CombatEndUI] 현재 전투 결과와 일치하는 여정 종료 기록이 필요합니다.");
            return summary;
        }

        internal void Dismiss()
        {
            if (ending != null) ending.Dismiss();
            // 최초 Install 전과 반복 정리에서는 아직 열린 화면이 없을 수 있습니다.
            if (!_shown && _confirmed == null) return;
            if (_ui == null) throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd의 UISystem 연결이 없습니다.");
            _ui.CloseUI(ID);
        }

        public override void Open()
        {
            ValidateReferences();
            if (_confirmed == null)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd는 완료 데이터를 준비한 뒤 열어야 합니다.");
            _shown = true;
            gameObject.SetActive(true);
            // 실제 화면에서는 즉시 키보드/게임패드 Submit으로 확인할 수 있게 선택합니다.
            // EventSystem이 없는 격리 표시 시험에서는 선택만 생략합니다.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
        }

        public override void Hide()
        {
            _shown = false;
            _confirmed = null;
            ClearWidgets();
            confirmButton.interactable = false;
            ClearSelection();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            _shown = false;
            _confirmed = null;
            ClearSelection();
            // 에디터에서 컴포넌트를 붙인 직후에는 아직 직렬화 참조가 연결되기 전일 수 있습니다.
            if (characters != null)
                for (int i = 0; i < characters.Length; i++)
                    if (characters[i] != null) characters[i].Clear();
        }

        private void ClearSelection()
        {
            EventSystem events = EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(transform)) events.SetSelectedGameObject(null);
        }

        private void Update()
        {
            if (!_shown) return;
            float delta = Time.unscaledDeltaTime;
            for (int i = 0; i < characters.Length; i++) characters[i].Tick(delta);
        }

        private void ClearWidgets()
        {
            for (int i = 0; i < characters.Length; i++) characters[i].Clear();
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (slot != 0 || !_shown || !isActiveAndEnabled || !confirmButton.IsInteractable()) return;
            Action confirmed = _confirmed;
            if (confirmed == null) return;
            _confirmed = null;
            confirmButton.interactable = false;
            // 닫기는 실제 활성 변경을 UISystem 수명 안에서 수행합니다. 콜백은 보상 지급 없이 기존 Plan 확인만 합니다.
            _ui.CloseUI(ID);
            confirmed();
        }

        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        internal void ValidateReferences()
        {
            // 패배·최종 승리의 여정 기록은 일반 전투 보상과 독립적으로 열립니다.
            if (ending == null)
                throw new InvalidOperationException($"[CombatEndUI] '{name}' UIId.CombatEnd.{nameof(ending)} 참조가 없습니다.");
            if (ending.transform.IsChildOf(transform))
                throw new InvalidOperationException(
                    "[CombatEndUI] CombatResultUI의 RunSummaryPanel을 BattleResultPanel과 같은 부모 아래에 두고 ending 필드에 연결하세요.");
            // 엔딩이 열릴 때 보는 부모 계층 조건과 같습니다(EndingRunSummaryUI.Open). 엔딩 자신은 평소 꺼져 있는 것이 정상이라 부모 계층만 봅니다.
            Transform endingParent = ending.transform.parent;
            if (endingParent != null && !endingParent.gameObject.activeInHierarchy)
                throw new InvalidOperationException(
                    "[CombatEndUI] RunSummaryPanel의 부모를 활성화해야 패배·최종 승리 때 여정 기록을 열 수 있습니다.");
            Require(victoryPanel, nameof(victoryPanel));
            Require(victoryStage, nameof(victoryStage));
            Require(victoryGold, nameof(victoryGold));
            Require(victoryReputation, nameof(victoryReputation));
            Require(confirmButton, nameof(confirmButton));
            if (characters == null || characters.Length != 4)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd.characters는 정확히 4개여야 합니다.");
            for (int i = 0; i < characters.Length; i++)
            {
                if (characters[i] == null)
                    throw new InvalidOperationException($"[CombatEndUI] UIId.CombatEnd.characters[{i}] 참조가 없습니다.");
                if (!characters[i].transform.IsChildOf(victoryPanel.transform))
                    throw new InvalidOperationException($"[CombatEndUI] UIId.CombatEnd.characters[{i}]는 victoryPanel 내부에 있어야 합니다.");
                for (int j = 0; j < i; j++)
                    if (characters[i] == characters[j])
                        throw new InvalidOperationException($"[CombatEndUI] UIId.CombatEnd.characters[{i}]가 [{j}]와 중복됩니다.");
                characters[i].BindOwner(this);
                characters[i].ValidateReferences();
            }
            if (float.IsNaN(experienceSegmentSeconds) || float.IsInfinity(experienceSegmentSeconds) || experienceSegmentSeconds <= 0)
                throw new InvalidOperationException("[CombatEndUI] UIId.CombatEnd.experienceSegmentSeconds는 유한한 양수여야 합니다.");
        }

        private void Require(UnityEngine.Object reference, string field)
        {
            if (reference == null)
                throw new InvalidOperationException($"[CombatEndUI] '{name}' UIId.CombatEnd.{field} 참조가 없습니다.");
            Transform target = reference is GameObject go ? go.transform : ((Component)reference).transform;
            if (!target.IsChildOf(transform))
                throw new InvalidOperationException($"[CombatEndUI] '{name}' UIId.CombatEnd.{field}는 종료 화면 내부에 있어야 합니다.");
        }
    }
}
