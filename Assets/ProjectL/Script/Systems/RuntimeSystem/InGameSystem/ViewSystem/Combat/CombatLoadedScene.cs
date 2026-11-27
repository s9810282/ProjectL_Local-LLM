using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageViewProp.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat
{
    /// <summary>
    /// Combat 씬 바인딩에서 루트와 미리 배치한 배경을 연결하고, 씬을 떠날 때 참조를 놓습니다.
    /// </summary>
    /// <remarks>
    /// 씬 오브젝트를 찾는 유일한 자리입니다. Tick·입력 경로에서는 찾지 않습니다.
    /// 수명은 씬 수명이라, 전투 중간의 표시 분리(<c>Detach</c>)는 배경을 남깁니다(배경 설계 Q-B2 A). 조정자 한 곳만 씁니다.
    /// </remarks>
    internal sealed class CombatLoadedScene
    {
        private readonly ICombatSceneFactory _factory;
        private StageViewPropPresenter _backdrop;

        internal CombatLoadedScene(ICombatSceneFactory factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <summary>씬 로드 때 찾은 루트입니다. 로드 전·해제 뒤에는 null입니다.</summary>
        internal CombatSceneRoot Root { get; private set; }

        /// <summary>
        /// 앞 씬 참조를 놓은 뒤, 현재 챕터 씬에 배치된 배경과 스테이지의 타일을 연결합니다.
        /// </summary>
        /// <param name="tables">스테이지별 타일 배치와 연출 설정을 읽는 곳입니다.</param>
        /// <param name="values">현재 스테이지 키와 타일을 맞출 보드 크기를 읽는 곳입니다.</param>
        internal void BindScene(CombatDisplayTables tables, CombatDisplayValueReader values)
        {
            if (tables == null)
                throw new ArgumentNullException(nameof(tables));
            if (values == null)
                throw new ArgumentNullException(nameof(values));
            Release();

            Scene scene = SceneManager.GetActiveScene();
            var root = ViewSceneReferences.RequireSingle<CombatSceneRoot>(scene);
            root.ValidateCameraReferences();
            if (root.Field == null || root.Field.CellsRoot == null)
                throw new InvalidOperationException("[Combat] 씬에 배경을 배치한 필드가 연결되어야 합니다.");
            Transform background = root.BackdropRoot;
            if (background == null || background.parent != root.Field.CellsRoot || background.gameObject.scene != scene)
                throw new InvalidOperationException($"[{scene.name}] 필드 칸 루트 바로 아래의 배경 그룹을 연결해야 합니다.");
            int mapKey = values.CurrentMapKey;
            int stageKey = values.GetFieldStageKey(mapKey);
            StageViewPropData data = null;
            if (stageKey > 0)
                tables.StageProps.TryGetStageViewProp(stageKey, out data);

            CombatBackdropCameras.Suppress(background);
            StageViewPropPresenter backdrop = _factory.CreateBackdrop(root, tables);
            backdrop.BindScene(background.gameObject, stageKey, data?.MapTiles, data?.RockfallTunnelExplosionEnabled ?? true,
                mapKey, values.TryReadBoardSize(out Vector2Int board) ? (Vector2Int?)board : null);
            Root = root;
            _backdrop = backdrop;
        }

        /// <summary>
        /// 그 루트에 세운 배경입니다. 씬 로드 때 찾은 루트가 아니면 다른 씬의 배경을 쓰지 않게 null입니다(운영 연결은 늘 씬 로드 때 찾은 루트로 붙어 이 갈래를 타지 않습니다).
        /// </summary>
        internal StageViewPropPresenter BackdropFor(CombatSceneRoot root) => ReferenceEquals(root, Root) ? _backdrop : null;

        /// <summary>배경에 연결한 타일을 정리하고 씬 참조를 놓습니다. 여러 번 불려도 안전합니다.</summary>
        internal void Release()
        {
            StageViewPropPresenter backdrop = _backdrop;
            _backdrop = null;
            Root = null;
            backdrop?.Release();
        }
    }
}
