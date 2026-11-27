using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Platform.Item;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface IPlatformVisualTableQuery : IServiceModule
    {
        PlatformVisualData Config { get; }
    }

    /// <summary>
    /// 설정형 테이블입니다. 아이템이 정확히 1개여야 합니다. 값이 잘못되면 플랫폼이 나오는 전투까지 기다리지 않고 DB를 만들 때 실패합니다(하붑 표와 같은 꼴).
    /// </summary>
    internal sealed class PlatformVisualTable : IPlatformVisualTableQuery, IExportSystemServices
    {
        public PlatformVisualData Config { get; }

        internal PlatformVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (item is not PlatformVisualDataSO dataSO || dataSO.GetData() is not PlatformVisualData data)
                    throw new InvalidOperationException("[PlatformVisualTable] PlatformVisualDataSO 항목이 필요합니다.");
                if (Config != null)
                    throw new InvalidOperationException("[PlatformVisualTable] 항목은 정확히 1개여야 하는데 더 있습니다.");

                Config = data;
            }

            if (Config == null)
                throw new InvalidOperationException("[PlatformVisualTable] 항목은 정확히 1개여야 하는데 없습니다.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IPlatformVisualTableQuery>(this);
        }
    }
}
