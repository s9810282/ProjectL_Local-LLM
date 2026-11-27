using System;
using System.Collections.Generic;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Queries.InGameDataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.LobbyView
{
    internal interface ILobbyMainStatsReadSink : IServiceModule
    {
        OwnedCharacterStatsSnapshot GetStartingPreview(EntityKey candidate);
    }

    /// <summary>새 여정과 같은 정의에서 후보의 불변 시작 수치를 읽어 DB 수명 동안 재사용합니다.</summary>
    internal sealed class LobbyMainStatsBuffer : ILobbyMainStatsReadSink,
        ISystemInitData<IDataBaseQueryContext>, IExportSystemServices
    {
        private readonly Dictionary<EntityKey, OwnedCharacterStatsSnapshot> _previews = new();
        private IInGameQuery _definitions;

        public void InitData(IDataBaseQueryContext data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            _definitions = data.InGameQuery;
            _previews.Clear();
        }

        public OwnedCharacterStatsSnapshot GetStartingPreview(EntityKey candidate)
        {
            if (_previews.TryGetValue(candidate, out var preview)) return preview;
            if (_definitions == null)
                throw new InvalidOperationException("[LobbyMainStatsBuffer] 후보 능력치를 읽으려면 InGame DB 초기화가 필요합니다.");

            var main = CharacterDefinitionAdapter.Read(_definitions.UnitTableQuery, candidate)?.InitialMain
                ?? throw new InvalidOperationException($"[LobbyMainStatsBuffer] 후보 {candidate}의 시작 능력치가 없습니다. 유닛 테이블의 키와 메인 역할을 확인하세요.");
            // 한 명의 시작 상태를 계산하는 동안만 쓰는 식별자입니다. 실제 보유 ID를 발급하거나 로스터에 게시하지 않습니다.
            var id = new CharacterInstanceId(1);
            var record = new OwnedCharacterRecord(id, candidate, CharacterOwnershipRole.Main, CharacterRosterRules.MainAcquisitionLevel);
            preview = OwnedStatsProjection.Calculate(_definitions, new[] { record },
                new Dictionary<CharacterInstanceId, MainCharacterPersistentState> { [id] = main },
                new Dictionary<CharacterInstanceId, int> { [id] = 0 })[0];
            _previews.Add(candidate, preview);
            return preview;
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<ILobbyMainStatsReadSink>(this);
            sink.AddModule<ISystemModule>(this);
        }
    }
}
