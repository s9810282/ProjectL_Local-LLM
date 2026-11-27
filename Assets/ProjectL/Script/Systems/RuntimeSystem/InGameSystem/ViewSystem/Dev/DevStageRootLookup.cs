#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Combat;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Enhancement;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Event;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Shop;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Dev
{
    /// <summary>
    /// 개발 진입 전용입니다. 전투 상세 SO의 루트 조회와 비전투 루트 SO의 등록 검사를 맡고 순수 Data를 돌려줍니다.
    /// </summary>
    /// <remarks>
    /// 전투 스테이지 SO에는 키가 없고 키·맵·역할은 그것을 참조하는 루트가 가집니다. GetData는 매번 새 Data를 만들므로
    /// 어떤 SO인지는 SO 참조로만 맞출 수 있습니다(개발 진입 지정 스테이지 배치 설계 DS2).
    /// 보스 등 역할 검사는 하지 않습니다. 놓을 수 있는 스테이지인지는 Core 그래프 생성이 판정합니다(설계 DS4).
    /// </remarks>
    internal static class DevStageRootLookup
    {
        /// <summary>비전투 직행은 상세 SO를 공유하는 챕터를 구분하도록 등록된 루트 SO를 직접 받습니다.</summary>
        internal static StageRootData FindNoncombat(DatabaseCatalogSO catalog, StageRootDataSO stage)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (stage == null)
                throw new InvalidOperationException("[DevStageRootLookup] Dev Noncombat Stage에 비전투 스테이지 루트 SO를 지정하세요.");

            int count = 0;
            foreach (DatabaseGroup group in catalog.GetAllData().OfType<DatabaseGroup>())
                foreach (StageRootDataTableSO table in group.GetAllData().OfType<StageRootDataTableSO>())
                    foreach (StageRootDataSO root in table.GetAllData().OfType<StageRootDataSO>())
                        if (ReferenceEquals(root, stage)) count++;
            if (count != 1)
                throw new InvalidOperationException(
                    $"[DevStageRootLookup] Dev Noncombat Stage '{stage.name}'는 DB 카탈로그의 루트 표에 정확히 한 번 등록돼야 합니다. 현재 {count}개입니다.");

            var data = (StageRootData)stage.GetData();
            data.Validate();
            if (data.MapRole != StageMapRole.Regular ||
                !(data.StageData is EventStageDetail || data.StageData is ShopStageDetail ||
                  data.StageData is EnhancementStageDetail))
                throw new InvalidOperationException(
                    $"[DevStageRootLookup] Dev Noncombat Stage '{stage.name}'는 일반 회복·상점·강화 스테이지여야 합니다.");
            return data;
        }

        /// <summary>
        /// <paramref name="stage"/>를 참조하는 스테이지 루트를 찾습니다. 없거나 둘 이상이면 예외로 시작을 멈춥니다.
        /// </summary>
        internal static StageRootData Find(DatabaseCatalogSO catalog, CombatStageData stage)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (stage == null) throw new ArgumentNullException(nameof(stage));

            var matches = new List<StageRootDataSO>();
            foreach (DatabaseGroup group in catalog.GetAllData().OfType<DatabaseGroup>())
                foreach (StageRootDataTableSO table in group.GetAllData().OfType<StageRootDataTableSO>())
                    foreach (StageRootDataSO root in table.GetAllData().OfType<StageRootDataSO>())
                        if (ReferenceEquals(root.StageDataInput, stage))
                            matches.Add(root);

            if (matches.Count == 0)
                throw new InvalidOperationException(
                    $"[DevStageRootLookup] DB 카탈로그의 스테이지 루트 표에 등록되지 않은 CombatStageData입니다: {stage.name}");
            if (matches.Count > 1)
                throw new InvalidOperationException(
                    $"[DevStageRootLookup] 여러 스테이지 루트가 같은 CombatStageData({stage.name})를 참조합니다: " +
                    string.Join(", ", matches.Select(root => $"{root.name}({((StageRootData)root.GetData()).StageKey})")));
            return (StageRootData)matches[0].GetData();
        }
    }
}
#endif
