using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase.InGameTable;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.ShopView
{
    internal interface IShopUnitStatsReadSink : IServiceModule
    {
        (OwnedCharacterStatsSnapshot Stats, PlayerSkillKey Skill) GetPreview(EntityKey key, int level);
    }

    /// <summary>상품의 획득 직후 능력치를 공용 계산기로 읽어 DB 수명 동안 재사용합니다.</summary>
    internal sealed class ShopUnitStatsBuffer : IShopUnitStatsReadSink,
        ISystemInitData<IDataBaseQueryContext>, IExportSystemServices
    {
        private readonly Dictionary<(EntityKey, int), (OwnedCharacterStatsSnapshot, PlayerSkillKey)> _previews = new();
        private IInGameQuery _definitions;

        public void InitData(IDataBaseQueryContext data)
        {
            _definitions = data?.InGameQuery ?? throw new ArgumentNullException(nameof(data));
            _previews.Clear();
        }

        public (OwnedCharacterStatsSnapshot Stats, PlayerSkillKey Skill) GetPreview(EntityKey key, int level)
        {
            if (_previews.TryGetValue((key, level), out var preview)) return preview;
            if (_definitions == null)
                throw new InvalidOperationException("[ShopUnitStatsBuffer] 상품 능력치를 읽으려면 InGame DB 초기화가 필요합니다.");

            var definition = CharacterDefinitionAdapter.Read(_definitions.UnitTableQuery, key)
                ?? throw new InvalidOperationException($"[ShopUnitStatsBuffer] 상점 유닛 {key}의 정의가 필요합니다.");
            // 상품 목록은 보유 제한 판정을 마친 상태입니다. 여기서는 해당 유닛 한 명의 획득 초기값만 읽습니다.
            var plan = CharacterRosterRules.PlanAcquire(definition, Array.Empty<CharacterDefinitionFacts>(), level);
            if (!plan.Succeeded)
                throw new InvalidOperationException($"[ShopUnitStatsBuffer] 상점 유닛 {key}, 레벨 {level}의 획득 초기값이 없습니다: {plan.FailureReason}.");

            var request = plan.Requests[0];
            // 계산용 지역 ID입니다. 실제 보유 ID를 발급하거나 로스터에 추가하지 않습니다.
            var id = new CharacterInstanceId(1);
            var record = new OwnedCharacterRecord(id, request.CharacterKey, request.Role, request.InitialLevel);
            var mains = new Dictionary<CharacterInstanceId, MainCharacterPersistentState>();
            if (request.InitialMain != null) mains.Add(id, request.InitialMain);
            var stats = OwnedStatsProjection.Calculate(_definitions, new[] { record }, mains,
                new Dictionary<CharacterInstanceId, int> { [id] = 0 })[0];
            var skill = request.Role == CharacterOwnershipRole.Main
                ? PlayerActiveSkillTable.FindForMain(_definitions, key)?.Key ?? PlayerSkillKey.None
                : PlayerSkillKey.None;
            preview = (stats, skill);
            _previews.Add((key, level), preview);
            return preview;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IShopUnitStatsReadSink>(this);
            sink.AddModule<ISystemModule>(this);
        }
    }
}
