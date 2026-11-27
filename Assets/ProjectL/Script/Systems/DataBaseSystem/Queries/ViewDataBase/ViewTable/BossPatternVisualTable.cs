using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.BossPattern.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface IBossPatternVisualTableQuery : IServiceModule
    {
        BossPatternVisualData Get(BossPatternKey key);
        bool TryGet(BossPatternKey key, out BossPatternVisualData data);
    }

    /// <summary>보스 패턴의 정보창 외형을 Core 패턴 키 기준으로 제공합니다(보스 패턴 정보창 설계 BI2).</summary>
    internal sealed class BossPatternVisualTable : IBossPatternVisualTableQuery, IExportSystemServices
    {
        private readonly Dictionary<BossPatternKey, BossPatternVisualData> _dataByKey = new();

        internal BossPatternVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (item is not BossPatternVisualDataSO dataSO || dataSO.GetData() is not BossPatternVisualData data)
                    throw new InvalidOperationException("[BossPatternVisualTable] Requires non-null BossPatternVisualDataSO items.");

                data.Validate();

                if (!_dataByKey.TryAdd(data.Key, data))
                    throw new InvalidOperationException($"[BossPatternVisualTable] Duplicate boss pattern key: {data.Key}.");
            }
        }

        public BossPatternVisualData Get(BossPatternKey key)
        {
            if (_dataByKey.TryGetValue(key, out BossPatternVisualData data))
                return data;

            throw new KeyNotFoundException($"[BossPatternVisualTable] Boss pattern visual not found. Key: {key}.");
        }

        public bool TryGet(BossPatternKey key, out BossPatternVisualData data) => _dataByKey.TryGetValue(key, out data);

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IBossPatternVisualTableQuery>(this);
        }
    }
}
