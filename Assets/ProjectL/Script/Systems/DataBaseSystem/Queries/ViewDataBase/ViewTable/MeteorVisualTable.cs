using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface IMeteorVisualTableQuery : IServiceModule
    {
        MeteorVisualData Config { get; }
    }

    /// <summary>
    /// 설정형 테이블입니다. 아이템이 정확히 1개여야 합니다. 값이 잘못되면 메테오가 나오는 전투까지 기다리지 않고 DB를 만들 때 실패합니다.
    /// </summary>
    internal sealed class MeteorVisualTable : IMeteorVisualTableQuery, IExportSystemServices
    {
        public MeteorVisualData Config { get; }

        internal MeteorVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (item is not MeteorVisualDataSO dataSO || dataSO.GetData() is not MeteorVisualData data)
                    throw new InvalidOperationException("[MeteorVisualTable] Requires non-null MeteorVisualDataSO items.");
                if (Config != null)
                    throw new InvalidOperationException("[MeteorVisualTable] Exactly one item is required, but found more.");

                Config = data;
            }

            if (Config == null)
                throw new InvalidOperationException("[MeteorVisualTable] Exactly one item is required, but found none.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IMeteorVisualTableQuery>(this);
        }
    }
}
