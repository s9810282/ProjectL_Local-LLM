using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface IStage1BossVisualTableQuery : IServiceModule
    {
        Stage1BossVisualData Config { get; }
    }

    /// <summary>
    /// 설정형 테이블입니다. 아이템이 정확히 1개여야 합니다. 값이 잘못되면 1장 보스 전투까지 기다리지 않고 DB를 만들 때 실패합니다.
    /// </summary>
    internal sealed class Stage1BossVisualTable : IStage1BossVisualTableQuery, IExportSystemServices
    {
        public Stage1BossVisualData Config { get; }

        internal Stage1BossVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (item is not Stage1BossVisualDataSO dataSO || dataSO.GetData() is not Stage1BossVisualData data)
                    throw new InvalidOperationException("[Stage1BossVisualTable] Requires non-null Stage1BossVisualDataSO items.");
                if (Config != null)
                    throw new InvalidOperationException("[Stage1BossVisualTable] Exactly one item is required, but found more.");

                Config = data;
            }

            if (Config == null)
                throw new InvalidOperationException("[Stage1BossVisualTable] Exactly one item is required, but found none.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IStage1BossVisualTableQuery>(this);
        }
    }
}
