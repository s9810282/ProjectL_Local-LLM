using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface ITailBossVisualTableQuery : IServiceModule
    {
        TailBossVisualData Config { get; }
    }

    /// <summary>
    /// 설정형 테이블입니다. 아이템이 정확히 1개여야 합니다. 값이 잘못되면 꼬리 보스가 나오는 전투까지 기다리지 않고 DB를 만들 때 실패합니다.
    /// </summary>
    internal sealed class TailBossVisualTable : ITailBossVisualTableQuery, IExportSystemServices
    {
        public TailBossVisualData Config { get; }

        internal TailBossVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (item is not TailBossVisualDataSO dataSO || dataSO.GetData() is not TailBossVisualData data)
                    throw new InvalidOperationException("[TailBossVisualTable] Requires non-null TailBossVisualDataSO items.");
                if (Config != null)
                    throw new InvalidOperationException("[TailBossVisualTable] Exactly one item is required, but found more.");

                Config = data;
            }

            if (Config == null)
                throw new InvalidOperationException("[TailBossVisualTable] Exactly one item is required, but found none.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<ITailBossVisualTableQuery>(this);
        }
    }
}
