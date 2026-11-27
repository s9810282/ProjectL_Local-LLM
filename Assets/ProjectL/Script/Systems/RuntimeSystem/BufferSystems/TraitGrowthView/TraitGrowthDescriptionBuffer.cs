using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Enhancements;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.TraitGrowthView
{
    internal interface ITraitGrowthDescriptionReadSink : IServiceModule
    {
        TraitGrowthDescriptionValues Get(TraitKey key);
    }

    internal readonly struct TraitGrowthDescriptionValues
    {
        internal TraitSpec Normal { get; }
        internal TraitSpec Enhanced { get; }
        internal TraitRankValues Rank2 { get; }
        internal TraitRankValues Rank3 { get; }

        internal TraitGrowthDescriptionValues(TraitSpec normal, TraitSpec enhanced, TraitRankValues rank2, TraitRankValues rank3)
        {
            Normal = normal;
            Enhanced = enhanced;
            Rank2 = rank2;
            Rank3 = rank3;
        }
    }

    /// <summary>아직 획득하지 않은 후보의 설정을 성장 정의에서 게시합니다.</summary>
    internal sealed class TraitGrowthDescriptionBuffer : ITraitGrowthDescriptionReadSink,
        ISystemInitData<IDataBaseQueryContext>, IExportSystemServices
    {
        private Dictionary<TraitKey, TraitGrowthDescriptionValues> _values = new();

        public TraitGrowthDescriptionValues Get(TraitKey key) => _values.TryGetValue(key, out var values)
            ? values : throw new KeyNotFoundException($"[TraitGrowthDescriptionBuffer] {key}의 TraitGrowthDefinition 등록을 확인하세요.");

        public void InitData(IDataBaseQueryContext data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var values = new Dictionary<TraitKey, TraitGrowthDescriptionValues>();
            var definitions = (data.InGameQuery as IHasTraitGrowthTables)?.TraitGrowthDefinitions;
            if (definitions != null)
            {
                foreach (var row in definitions.GetAll())
                {
                    var normal = TraitSpecAdapter.Read(row.Normal);
                    var enhanced = row.Enhanced == null ? null : TraitSpecAdapter.Read(row.Enhanced);
                    values.Add(row.Key, new TraitGrowthDescriptionValues(normal, enhanced, row.Rank2, row.Rank3));
                }
            }
            _values = values;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<ITraitGrowthDescriptionReadSink>(this);
            sink.AddModule<ISystemModule>(this);
        }
    }
}
