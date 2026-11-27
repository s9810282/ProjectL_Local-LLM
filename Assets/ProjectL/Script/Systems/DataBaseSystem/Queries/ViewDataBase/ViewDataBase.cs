using ProjectL.Systems.ServiceKeys.DBFactory.Group;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase
{
    /// <summary>ViewGroup 테이블 조회를 묶은 쿼리입니다. View 시스템과 UI가 사용합니다.</summary>
    internal interface IViewQuery : IServiceModule
    {
        IViewStageTableQuery ViewStageTableQuery { get; }
        IStageViewPropTableQuery StageViewPropTableQuery { get; }
        IStageFieldViewTableQuery StageFieldViewTableQuery { get; }
        IStageMapViewTableQuery StageMapViewTableQuery { get; }
        IStageNodeVisualTableQuery StageNodeVisualTableQuery { get; }
        IUnitVisualTableQuery UnitVisualTableQuery { get; }
        IObjectVisualTableQuery ObjectVisualTableQuery { get; }
        ITerrainVisualTableQuery TerrainVisualTableQuery { get; }
        IStageEnvironmentVisualTableQuery StageEnvironmentVisualTableQuery { get; }
        IArtifactViewTableQuery ArtifactViewTableQuery { get; }
        IArtifactPopupConfigTableQuery ArtifactPopupConfigTableQuery { get; }
        ILobbyVisualTableQuery LobbyVisualTableQuery { get; }
        ITraitVisualTableQuery TraitVisualTableQuery { get; }
        ICategoryVisualTableQuery CategoryVisualTableQuery { get; }
        IRecoveryOptionVisualTableQuery RecoveryOptionVisualTableQuery { get; }
        IRailwayVisualTableQuery RailwayVisualTableQuery { get; }
        IRockfallVisualTableQuery RockfallVisualTableQuery { get; }
        IMeteorVisualTableQuery MeteorVisualTableQuery { get; }
        ILavaEruptionVisualTableQuery LavaEruptionVisualTableQuery { get; }
        IStage1BossVisualTableQuery Stage1BossVisualTableQuery { get; }
        IWhiteFlameVisualTableQuery WhiteFlameVisualTableQuery { get; }
        ISoulFieldVisualTableQuery SoulFieldVisualTableQuery { get; }
        ITailBossVisualTableQuery TailBossVisualTableQuery { get; }
        ILavaChainVisualTableQuery LavaChainVisualTableQuery { get; }
        IHaboobVisualTableQuery HaboobVisualTableQuery { get; }
        IPlatformVisualTableQuery PlatformVisualTableQuery { get; }
        IInputSettingsTableQuery InputSettingsTableQuery { get; }
        ICombatPresentationSettingsTableQuery CombatPresentationSettingsTableQuery { get; }
        IConsumableItemVisualTableQuery ConsumableItemVisualTableQuery { get; }
        IUnitStatusVisualTableQuery UnitStatusVisualTableQuery { get; }
        IBossPatternVisualTableQuery BossPatternVisualTableQuery { get; }
        IPlayerSkillVisualTableQuery PlayerSkillVisualTableQuery { get; }
        IStageOfferTextTableQuery StageOfferTextTableQuery { get; }
        ITutorialDefinitionTableQuery TutorialDefinitionTableQuery { get; }
    }

    internal sealed class ViewDataBase : SystemGroup, IViewQuery
    {
        public IViewStageTableQuery ViewStageTableQuery { get; }
        public IStageViewPropTableQuery StageViewPropTableQuery { get; }
        public IStageFieldViewTableQuery StageFieldViewTableQuery { get; }
        public IStageMapViewTableQuery StageMapViewTableQuery { get; }
        public IStageNodeVisualTableQuery StageNodeVisualTableQuery { get; }
        public IUnitVisualTableQuery UnitVisualTableQuery { get; }
        public IObjectVisualTableQuery ObjectVisualTableQuery { get; }
        public ITerrainVisualTableQuery TerrainVisualTableQuery { get; }
        public IStageEnvironmentVisualTableQuery StageEnvironmentVisualTableQuery { get; }
        public IArtifactViewTableQuery ArtifactViewTableQuery { get; }
        public ITraitVisualTableQuery TraitVisualTableQuery { get; }
        public ICategoryVisualTableQuery CategoryVisualTableQuery { get; }
        public IRecoveryOptionVisualTableQuery RecoveryOptionVisualTableQuery { get; }
        public IRailwayVisualTableQuery RailwayVisualTableQuery { get; }
        public IRockfallVisualTableQuery RockfallVisualTableQuery { get; }
        public IMeteorVisualTableQuery MeteorVisualTableQuery { get; }
        public ILavaEruptionVisualTableQuery LavaEruptionVisualTableQuery { get; }
        public IStage1BossVisualTableQuery Stage1BossVisualTableQuery { get; }
        public IWhiteFlameVisualTableQuery WhiteFlameVisualTableQuery { get; }
        public ISoulFieldVisualTableQuery SoulFieldVisualTableQuery { get; }
        public ITailBossVisualTableQuery TailBossVisualTableQuery { get; }
        public ILavaChainVisualTableQuery LavaChainVisualTableQuery { get; }
        public IHaboobVisualTableQuery HaboobVisualTableQuery { get; }
        public IPlatformVisualTableQuery PlatformVisualTableQuery { get; }
        public IInputSettingsTableQuery InputSettingsTableQuery { get; }
        public IArtifactPopupConfigTableQuery ArtifactPopupConfigTableQuery { get; }
        public ILobbyVisualTableQuery LobbyVisualTableQuery { get; }
        public ICombatPresentationSettingsTableQuery CombatPresentationSettingsTableQuery { get; }
        public IConsumableItemVisualTableQuery ConsumableItemVisualTableQuery { get; }
        public IUnitStatusVisualTableQuery UnitStatusVisualTableQuery { get; }
        public IBossPatternVisualTableQuery BossPatternVisualTableQuery { get; }
        public IPlayerSkillVisualTableQuery PlayerSkillVisualTableQuery { get; }
        public IStageOfferTextTableQuery StageOfferTextTableQuery { get; }
        public ITutorialDefinitionTableQuery TutorialDefinitionTableQuery { get; }

        public ViewDataBase(ISystemReader systemReader) : base(systemReader)
        {
            ViewStageTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.ViewStage);
            StageViewPropTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.StageViewProp);
            StageFieldViewTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.StageFieldView);
            StageMapViewTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.StageMapView);
            StageNodeVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.StageNodeVisual);
            UnitVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.UnitVisual);
            ObjectVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.ObjectVisual);
            TerrainVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.TerrainVisual);
            StageEnvironmentVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.StageEnvironmentVisual);
            ArtifactViewTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.ArtifactView);
            TraitVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.TraitVisual);
            CategoryVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.CategoryVisual);
            RecoveryOptionVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.RecoveryOptionVisual);
            RailwayVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.RailwayVisual);
            RockfallVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.RockfallVisual);
            MeteorVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.MeteorVisual);
            LavaEruptionVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.LavaEruptionVisual);
            Stage1BossVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.Stage1BossVisual);
            WhiteFlameVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.WhiteFlameVisual);
            SoulFieldVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.SoulFieldVisual);
            TailBossVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.TailBossVisual);
            LavaChainVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.LavaChainVisual);
            HaboobVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.HaboobVisual);
            PlatformVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.PlatformVisual);
            InputSettingsTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.InputSettings);
            ArtifactPopupConfigTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.ArtifactPopupConfig);
            LobbyVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.LobbyVisual);
            CombatPresentationSettingsTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.CombatPresentationSettings);
            ConsumableItemVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.ConsumableItemVisual);
            UnitStatusVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.UnitStatusVisual);
            BossPatternVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.BossPatternVisual);
            PlayerSkillVisualTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.PlayerSkillVisual);
            StageOfferTextTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.StageOfferText);
            TutorialDefinitionTableQuery = systemReader.ServiceStoreReader.GetService(ViewTableKey.TutorialDefinition);
        }

        public override void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IViewQuery>(this);
        }
    }
}
