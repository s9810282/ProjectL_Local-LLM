using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.ServiceKeys.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>Combat 씬의 덱·필드 정보창 UI 루트입니다. 카드의 자동 개폐는 전투 배치 표시가 맡습니다.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "ProjectL.Systems", sourceAssembly: "ProjectL.Systems", sourceClassName: "DeckButtonUI")]
    public sealed class DeckButtonUI : UIBase, IUIInputReceiver
    {
        private const int SpeedSlot = 0;

        [SerializeField] private DeckCardList cards;
        [SerializeField] private Button speedButton;
        [SerializeField] private TMP_Text speedText;

        private IGameTimeService _gameTime;
        private bool _speedBound;

        public DeckButtonUI() => Policy = UIOpenPolicy.Parallel;

        public override UIId ID => UIId.Deck;
        public override UIId ParentID => UIId.None;

        public override void ExportUIService(IUIRegistry registry)
        {
            Validate();
            base.ExportUIService(registry);
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            base.BindUIService(resolver);
            Validate();
            _gameTime = resolver.GetService(SystemGroupsService.Global).GameTime
                ?? throw new InvalidOperationException($"[DeckButtonUI] UIId.{ID}, '{name}': 배속 서비스가 필요합니다.");
            if (!_speedBound)
            {
                UIInputBinding.Attach(speedButton, this, SpeedSlot);
                _speedBound = true;
            }
            ShowRate(_gameTime.SelectedCombatRate);
        }

        public override void GetUIData(IServiceModule query)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
        }

        protected override void OnUIOpened()
        {
            // 프리팹 활성화가 씬 서비스 바인딩보다 먼저 실행될 수 있습니다.
            if (_gameTime != null) ShowRate(_gameTime.SelectedCombatRate);
        }

        void IUIInputReceiver.Click(int slot)
        {
            if (slot == SpeedSlot) ShowRate(_gameTime.CycleCombatRate());
        }

        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        private void ShowRate(int rate) => speedText.SetText("x{0}", rate);

        private void Validate()
        {
            if (cards == null)
                throw new InvalidOperationException($"[DeckButtonUI] UIId.{ID}, '{name}': cards 참조가 필요합니다.");
            if (cards.gameObject == gameObject || !cards.transform.IsChildOf(transform))
                throw new InvalidOperationException($"[DeckButtonUI] UIId.{ID}, '{name}': cards는 덱 루트의 자식이어야 합니다.");
            if (speedButton == null || speedButton.gameObject == gameObject || !speedButton.transform.IsChildOf(transform))
                throw new InvalidOperationException($"[DeckButtonUI] UIId.{ID}, '{name}': speedButton은 덱 루트의 자식이어야 합니다.");
            if (speedText == null || speedText.gameObject == speedButton.gameObject || !speedText.transform.IsChildOf(speedButton.transform))
                throw new InvalidOperationException($"[DeckButtonUI] UIId.{ID}, '{name}': speedText는 speedButton의 자식이어야 합니다.");
        }
    }
}
