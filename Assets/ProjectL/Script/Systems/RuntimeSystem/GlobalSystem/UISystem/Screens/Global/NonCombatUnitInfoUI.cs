using System;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using ProjectL.Systems.ServiceKeys.Runtime;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>보유 유닛과 상점 상품의 상세창입니다. 화면 바인딩·조회·입력 독점은 이 창의 수명을 따릅니다.</summary>
    [DisallowMultipleComponent]
    public sealed class NonCombatUnitInfoUI : UnitInfoPopupUI
    {
        private ICharacterStatsReadSink _stats;
        private ICharacterStatsRequestSink _statsRequests;
        private ICharacterBufferReadSink _characters;
        private IRunDeckReadSink _runDeck;
        private IUnitVisualTableQuery _units;
        private ITraitVisualTableQuery _traits;
        private IPlayerSkillVisualTableQuery _skills;
        private IPlayerSkillUpgradeAvailabilityRead _skillRoster;
        private OwnedUnitInfoButton _source;
        // 표시한 값의 원본(Run·로스터 버전)입니다. 바뀌면 지난 값을 띄워 두지 않고 닫습니다.
        private RunId _shownRun;
        private long _shownRoster;
        protected override bool HasTarget => _source != null;
        public override UIId ID => UIId.NonCombatUnitInfo;

        public override void GetUIData(IServiceModule query)
        {
            base.GetUIData(query);
            var view = (query as IHasViewQuery)?.ViewQuery ??
                throw DeckSlotInfoReferences.Error(transform, "View DB 연결이 필요합니다.");
            _units = view.UnitVisualTableQuery;
            _traits = view.TraitVisualTableQuery;
            _skills = view.PlayerSkillVisualTableQuery;
        }

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            base.BindUIService(resolver);
            var buffers = resolver.GetService(BufferSystemKey.Buffer);
            _stats = buffers.CharacterStatsReadSink;
            _statsRequests = buffers.CharacterStatsRequestSink;
            _characters = buffers.CharacterReadSink;
            _runDeck = buffers.RunDeckReadSink;
            _skillRoster = resolver.GetService(SystemGroupsService.InGame).CoreGroup.Characters;
        }

        internal void Show(OwnedUnitInfoButton source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!source.CanInspect) return;
            if (_source == source) { CloseUnitInfo(); return; }
            if (source.Preview.Stats != null)
            {
                if (_runDeck == null || _characters == null || UISystemService == null)
                    throw DeckSlotInfoReferences.Error(transform, "상점 유닛 상세를 표시하려면 화면 등록과 Run·로스터 바인딩이 필요합니다.");
                if (_runDeck.TryGetCurrent(out var previewDeck) && previewDeck != null)
                    OpenFor(source, source.Preview.Content, source.Preview.Stats, previewDeck.RunId, _characters.RosterRevision);
                return; // 현재 Run이 끝난 뒤 도착한 입력은 무시합니다.
            }
            if (_stats == null || _statsRequests == null || _units == null || _traits == null)
                throw DeckSlotInfoReferences.Error(transform, "상세 조회 전 서비스·View DB 바인딩이 필요합니다.");
            // Core가 게시한 보유 능력치만 읽습니다. 게시 대기 중이면 요청만 남기고 이번 입력은 표시하지 않습니다.
            long rosterRevision = _characters.RosterRevision;
            CharacterStatsQueryResult read = _stats.ReadOwned();
            if (read.Status == CharacterStatsQueryStatus.Pending) _statsRequests.RequestRefresh();
            if (read.Status != CharacterStatsQueryStatus.Ready || !_runDeck.TryGetCurrent(out var deck) || deck == null)
                return;
            OwnedCharacterStatsSnapshot owned = null;
            foreach (var item in read.Items)
                if (item.OwnedId == source.OwnedId) { owned = item; break; }
            if (owned == null) return; // 표시 직후 로스터에서 빠진 대상의 늦은 입력입니다.
            var visual = _units.GetUnitVisual(owned.CharacterKey);
            var abilities = UnitCardTraitContent.Create(_traits, owned);
            if (owned.OwnedId == deck.MainId)
                abilities = UnitCardTraitContent.WithOwnedPlayerSkill(abilities, _skills, _skillRoster,
                    owned.OwnedId, deck.RunId, rosterRevision);
            OpenFor(source, UnitInfoContent.FromStats(owned, visual, abilities), owned, deck.RunId, rosterRevision);
        }

        private void OpenFor(OwnedUnitInfoButton source, UnitInfoContent content, OwnedCharacterStatsSnapshot stats,
            RunId runId, long rosterRevision)
        {
            Render(content, stats, showNavigation: false);
            _source = source;
            _shownRun = runId;
            _shownRoster = rosterRevision;
            UISystemService.OpenUI(ID);
        }

        internal void Forget(OwnedUnitInfoButton source)
        {
            if (_source == source) CloseUnitInfo();
        }

        private void Update()
        {
            if (_source == null || !_source.isActiveAndEnabled ||
                _shownRoster != _characters.RosterRevision || !_runDeck.TryGetCurrent(out var deck) ||
                deck == null || deck.RunId != _shownRun) CloseUnitInfo();
        }

        protected override void OnUIHidden()
        {
            _source = null;
            base.OnUIHidden();
        }
    }
}
