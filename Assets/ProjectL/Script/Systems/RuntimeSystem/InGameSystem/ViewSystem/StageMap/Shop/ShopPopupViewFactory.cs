using System;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Currency;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Stage;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap.Shop
{
    /// <summary>고정 의존성으로 연결마다 상점 팝업을 만들고 부모 Scope에 소유권을 넘깁니다.</summary>
    internal sealed class ShopPopupViewFactory
    {
        private readonly ICurrentProgressBufferReadSink _current;
        private readonly IStageProgressBufferReadSink _stages;
        private readonly ICharacterBufferReadSink _characters;
        private readonly ICurrencyBufferReadSink _currency;
        private readonly IShopViewBufferReadSink _input;
        private readonly IShopViewBufferWriteSink _writer;
        private readonly IStageCommandResultReadSink _results;
        private readonly IUISystemService _ui;
        private readonly IUnitVisualTableQuery _visuals;
        private readonly IConsumableItemVisualTableQuery _itemVisuals;
        private readonly IStageOfferTextTableQuery _texts;
        private readonly ITraitVisualTableQuery _traitVisuals;
        private readonly IShopUnitStatsReadSink _shopUnitStats;
        private readonly IPlayerSkillVisualTableQuery _playerSkillVisuals;
        private readonly RuntimeFaultBoundary _faults;
        private readonly IAudioSystemService _audio;
        private readonly IRunDeckReadSink _runDeck;
        private readonly ICharacterStatsReadSink _stats;
        private readonly ICharacterStatsRequestSink _statsRequests;
        private readonly StageMapViewNotice _notice;

        internal ShopPopupViewFactory(ICurrentProgressBufferReadSink current, IStageProgressBufferReadSink stages,
            ICharacterBufferReadSink characters, ICurrencyBufferReadSink currency,
            IShopViewBufferReadSink input, IShopViewBufferWriteSink writer, IStageCommandResultReadSink results,
            IUISystemService ui, IUnitVisualTableQuery visuals, RuntimeFaultBoundary faults,
            IConsumableItemVisualTableQuery itemVisuals, IStageOfferTextTableQuery texts, ITraitVisualTableQuery traitVisuals,
            IAudioSystemService audio, IRunDeckReadSink runDeck, ICharacterStatsReadSink stats,
            ICharacterStatsRequestSink statsRequests, StageMapViewNotice notice,
            IShopUnitStatsReadSink shopUnitStats, IPlayerSkillVisualTableQuery playerSkillVisuals)
        {
            _current = current ?? throw new ArgumentNullException(nameof(current));
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _currency = currency ?? throw new ArgumentNullException(nameof(currency));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _results = results ?? throw new ArgumentNullException(nameof(results));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
            _itemVisuals = itemVisuals ?? throw new ArgumentNullException(nameof(itemVisuals));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _traitVisuals = traitVisuals ?? throw new ArgumentNullException(nameof(traitVisuals));
            _shopUnitStats = shopUnitStats ?? throw new ArgumentNullException(nameof(shopUnitStats));
            _playerSkillVisuals = playerSkillVisuals ?? throw new ArgumentNullException(nameof(playerSkillVisuals));
            _faults = faults ?? throw new ArgumentNullException(nameof(faults));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _runDeck = runDeck ?? throw new ArgumentNullException(nameof(runDeck));
            _stats = stats ?? throw new ArgumentNullException(nameof(stats));
            _statsRequests = statsRequests ?? throw new ArgumentNullException(nameof(statsRequests));
            _notice = notice ?? throw new ArgumentNullException(nameof(notice));
        }

        internal ShopPopupController Create(IStageOfferDisplay screen, PopupInputSession input,
            IPopupViewHost host, Action mapChanged, StageMapSelectionPresentation selection, bool trainingVisit = false)
        {
            if (_faults.IsFaulted)
                throw new InvalidOperationException("[ShopPopup] 정지한 런타임에는 팝업을 만들 수 없습니다.");
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            UIId expectedId = trainingVisit ? UIId.Training : UIId.Shop;
            if (screen.ID != expectedId)
                throw new InvalidOperationException($"[ShopPopup] 방문 종류에 맞는 화면 {expectedId}가 필요합니다. 연결된 ID: {screen.ID}");
            IShopPopupModelBuilder models = trainingVisit
                ? new TrainingPopupModelBuilder(_current, _characters, _currency, _runDeck, _stats, _visuals, _traitVisuals, _texts, _statsRequests)
                : new ShopPopupModelBuilder(_current, _currency, _characters, _texts, new IShopOfferContentBuilder[]
            {
                new UnitShopOfferContentBuilder(_characters, _visuals, _traitVisuals, _playerSkillVisuals, _shopUnitStats),
                new ItemShopOfferContentBuilder(_itemVisuals)
            });
            return new ShopPopupController(models, _current, _stages, _input, _writer, _results,
                _ui, screen, input, host, mapChanged, Report, _faults, _texts, _audio, _notice,
                (selection ?? throw new ArgumentNullException(nameof(selection))).Observe(new StageOfferPopupViewScreen(screen)),
                trainingVisit);
        }

        private static void Report(string message) => Debug.Log($"[StageMap] {message}");
    }
}
