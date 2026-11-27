using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaEruption.Item;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface ILavaEruptionVisualTableQuery : IServiceModule
    {
        LavaEruptionVisualData Config { get; }
    }

    /// <summary>
    /// 설정형 테이블입니다. 아이템이 정확히 1개여야 합니다. 값이 잘못되면 분출이 나오는 전투까지 기다리지 않고 DB를 만들 때 실패합니다.
    /// </summary>
    internal sealed class LavaEruptionVisualTable : ILavaEruptionVisualTableQuery, IExportSystemServices
    {
        public LavaEruptionVisualData Config { get; }

        internal LavaEruptionVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (item is not LavaEruptionVisualDataSO dataSO || dataSO.GetData() is not LavaEruptionVisualData data)
                    throw new InvalidOperationException("[LavaEruptionVisualTable] Requires non-null LavaEruptionVisualDataSO items.");
                if (Config != null)
                    throw new InvalidOperationException("[LavaEruptionVisualTable] Exactly one item is required, but found more.");

                Config = data;
            }

            if (Config == null)
                throw new InvalidOperationException("[LavaEruptionVisualTable] Exactly one item is required, but found none.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<ILavaEruptionVisualTableQuery>(this);
        }
    }
}
