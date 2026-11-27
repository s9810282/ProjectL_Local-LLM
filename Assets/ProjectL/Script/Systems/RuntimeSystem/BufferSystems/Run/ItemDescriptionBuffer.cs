using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Run
{
    /// <summary>DB가 이미 생성한 아이템 효과 문구만 읽는 표시 계약입니다.</summary>
    public interface IItemDescriptionReadSink : IServiceModule
    {
        string GetEffectText(int itemKey);
    }

    /// <summary>
    /// 초기화 때 규칙 DB의 효과 문구를 게시합니다. View는 이 읽기 계약만 받고 InGame DB를 읽지 않습니다.
    /// 원본 문구와 수치는 다시 계산하거나 별도로 작성하지 않으며 Run 재고의 수명과 독립적입니다.
    /// </summary>
    internal sealed class ItemDescriptionBuffer : IItemDescriptionReadSink,
        ISystemInitData<IDataBaseQueryContext>, IExportSystemServices
    {
        private Dictionary<int, string> _effects = new();

        public string GetEffectText(int itemKey)
        {
            if (itemKey < 1) throw new ArgumentOutOfRangeException(nameof(itemKey));
            return _effects.TryGetValue(itemKey, out string text)
                ? text
                : throw new KeyNotFoundException($"[ItemDescriptionBuffer] 아이템 효과 문구가 등록되지 않았습니다. Key: {itemKey}");
        }

        public void InitData(IDataBaseQueryContext data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var effects = new Dictionary<int, string>();
            // 아이템 테이블 계약이 없거나 표가 비어 있는(null) 정의는 아이템을 제공하지 않습니다.
            // Core의 아이템 재고·상점·전투 정의와 같은 규칙입니다(null = 아이템 없음).
            // 그 상태에서 실제 아이템 문구를 요청하면 GetEffectText가 누락된 키를 보고합니다.
            var table = (data.InGameQuery as IHasConsumableItemTable)?.ConsumableItems;
            if (table != null)
            {
                foreach (var item in table.GetAll())
                {
                    if (string.IsNullOrWhiteSpace(item.Description))
                        throw new InvalidOperationException($"[ItemDescriptionBuffer] 아이템 효과 문구가 비어 있습니다. Key: {item.Key}");
                    effects.Add(item.Key, item.Description);
                }
            }
            _effects = effects;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IItemDescriptionReadSink>(this);
            sink.AddModule<ISystemModule>(this);
        }
    }
}
