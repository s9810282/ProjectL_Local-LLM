using System;
using ProjectL.Framework.Composition;
using ProjectL.Framework.DataBase;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.SoulField.Item;

namespace ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable
{
    internal interface ISoulFieldVisualTableQuery : IServiceModule
    {
        SoulFieldVisualData Config { get; }
    }

    internal sealed class SoulFieldVisualTable : ISoulFieldVisualTableQuery, IExportSystemServices
    {
        public SoulFieldVisualData Config { get; }

        internal SoulFieldVisualTable(IDataProvider<IDatabaseItem> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            foreach (IDatabaseItem item in source.GetAllData())
            {
                if (Config != null || item is not SoulFieldVisualDataSO settings)
                    throw new InvalidOperationException("SoulFieldVisual 표에는 전장 영혼 설정 하나가 필요합니다.");
                Config = (SoulFieldVisualData)settings.GetData();
            }
            if (Config == null) throw new InvalidOperationException("SoulFieldVisual 표가 비어 있습니다.");
        }

        public void ExportServices(ISystemWriteSink sink) => sink.AddService<ISoulFieldVisualTableQuery>(this);
    }
}
