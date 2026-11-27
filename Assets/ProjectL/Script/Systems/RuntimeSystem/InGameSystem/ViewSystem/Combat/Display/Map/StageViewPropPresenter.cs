using System;
using System.Collections.Generic;
using ProjectL.Tool.Runtime;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageViewProp.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Entry;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 전달받은 전투 배경과 스테이지 데이터를 필드에 맞춥니다.
    /// </summary>
    /// <remarks>
    /// 타일 배치가 있으면 타일 루트를 배경 그룹 아래 데이터의 Offset 자리에 세우고(<see cref="StageMapTiles"/>),
    /// 배경을 돌리고 옮겨(타일은 자식이라 따라옴) 게임 (0,0) 칸을 데이터의 기준 타일 칸에 둡니다(<see cref="CombatMapTileAlignment"/>, 타일 맞춤 설계 TA3 2026-10-28 개정 5). 필드는 움직이지 않습니다.
    /// 필드 칸 집기는 평면 계산이라 프랍의 콜라이더가 입력을 가리지 않습니다.
    /// 주인은 전투 표시가 아니라 조정자의 씬 수명이고, 카메라 다시 연결(Combat Enter <c>SceneNodeOrder.BindCameras</c>)보다 먼저 세웁니다(배경 설계 BD1·BD3).
    /// 배경 인스턴스의 옛 가상 카메라는 비활성화하며, 전투 시점은 씬의 공용 카메라가 맡습니다.
    /// 카메라 참조·조작 설정·기준 자세는 보관하지 않습니다(씬 공용 카메라 설계 SC6).
    /// </remarks>
    internal sealed class StageViewPropPresenter
    {
        // 맵 프리팹 안에서 낙석 터널 폭발 자리를 나타내는 오브젝트 이름입니다. 이름 규칙의 원본은 여기 한 곳입니다.
        internal const string RockfallTunnelObjectName = "RockfallTunnelBoom";
        // 맵 프리팹 안에서 낙석 돌이 출발하는 능선의 두 끝점을 나타내는 오브젝트 이름입니다(낙석 View 설계 RG2).
        internal const string RockfallRidgeStartObjectName = "RockfallRidgeStart";
        internal const string RockfallRidgeEndObjectName = "RockfallRidgeEnd";

        private readonly Transform _parent;
        // 바닥 타일을 칸 경계에 맞출 때 칸 간격을 읽는 필드 표시 설정입니다(필드는 씬 로드 뒤에 만들어져 Mapper를 쓸 수 없음).
        private readonly StageFieldViewData _field;
        private CombatMapTileSurface _tileSurface;
        private IReadOnlyList<Transform> _placedTiles = Array.Empty<Transform>();
        internal IReadOnlyList<Transform> PlacedTiles => _placedTiles;
        private IReadOnlyList<CombatBoardRevealTarget> _backdropRevealTargets = Array.Empty<CombatBoardRevealTarget>();
        internal IReadOnlyList<CombatBoardRevealTarget> BackdropRevealTargets => _backdropRevealTargets;
        private Transform _rockfallTunnel;
        private Transform _rockfallRidgeStart;
        private Transform _rockfallRidgeEnd;
        private bool _rockfallTunnelExplosionEnabled = true;
        private GameObject _instance;
        private Vector3 _authoredPosition;
        private Quaternion _authoredRotation;
        private GameObject _tileRoot;
        private readonly CombatBackdropCutout _cutout = new();

        internal StageViewPropPresenter(Transform parent, StageFieldViewData field)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            _parent = parent;
            _field = field ?? throw new ArgumentNullException(nameof(field));
        }
        /// <summary>
        /// 세운 바닥 타일의 필드 칸별 윗면 높이 표입니다(타일 높이 설계 TH2). 타일 방식이 아니거나 프랍이 없으면 null입니다.
        /// 타일 맞춤을 끝낸 직후 한 번 만들고, 배경을 치우면 비웁니다.
        /// </summary>
        internal CombatMapTileSurface TileSurface => _tileSurface;

        /// <summary>
        /// 세운 프랍 안의 낙석 터널 폭발 자리입니다(낙석 View 계획 RP-1). 맵 프리팹의 <c>RockfallTunnelBoom</c> 오브젝트이고, 배경을 옮기면 함께 움직입니다.
        /// 프랍에 없으면 null이고, 그 스테이지는 폭발 없이 경고 칸만 켭니다.
        /// </summary>
        internal Transform RockfallTunnel => _rockfallTunnel;

        /// <summary>이 스테이지의 터널 폭발 사용 여부입니다. 배경이 없으면 기존 기본값인 켜짐입니다(편집 설계 RTE).</summary>
        internal bool RockfallTunnelExplosionEnabled => _rockfallTunnelExplosionEnabled;

        /// <summary>세운 프랍 안의 낙석 능선 한쪽 끝입니다(낙석 View 설계 RG2). 배경을 옮기면 함께 움직입니다. 프랍에 없으면 null입니다.</summary>
        internal Transform RockfallRidgeStart => _rockfallRidgeStart;

        /// <summary>세운 프랍 안의 낙석 능선 다른 쪽 끝입니다(낙석 View 설계 RG2). 배경을 옮기면 함께 움직입니다. 프랍에 없으면 null입니다.</summary>
        internal Transform RockfallRidgeEnd => _rockfallRidgeEnd;

        /// <summary>씬 바인딩에서 받은 배경을 표시하고 타일과 연출 위치를 연결합니다.</summary>
        /// <param name="chapterKey">
        /// 이 전투의 챕터(맵 키)입니다. 바닥 타일 세트의 챕터와 다르면 예외입니다(타일 맞춤 설계 TA6).
        /// 1 미만이면 챕터를 모르는 것(맵 없이 세우는 개발 미리보기)이라 대조하지 않습니다.
        /// </param>
        /// <param name="boardSize">이 전투의 보드 크기입니다. 바닥 타일 방식이면 필요하고, 없으면(전투 없음) 그 방식은 예외입니다(계획 P5).</param>
        internal void BindScene(GameObject backdrop, int stageKey, CombatMapTilesData tiles, bool rockfallTunnelExplosionEnabled,
            int chapterKey, Vector2Int? boardSize)
        {
            if (backdrop == null) throw new ArgumentNullException(nameof(backdrop));
            if (backdrop.transform.parent != _parent || backdrop.scene != _parent.gameObject.scene)
                throw new InvalidOperationException("[Combat] 배경은 같은 씬의 필드 칸 루트 바로 아래에 있어야 합니다.");
            if (_instance != null)
                throw new InvalidOperationException("[Combat] 이전 배경 연결을 해제한 뒤 다시 연결해야 합니다.");
            if (tiles != null && chapterKey >= 1 && tiles.ChapterKey != chapterKey)
            {
                throw new InvalidOperationException(
                    $"[StageViewPropPresenter] 바닥 타일 세트가 챕터 {tiles.ChapterKey}용인데 이 전투는 챕터 {chapterKey}입니다. " +
                    $"스테이지 맵 프랍(mapTiles.tileSet)에 챕터 {chapterKey}의 타일 세트를 고르세요. StageKey: {stageKey}");
            }

            try
            {
                _instance = backdrop;
                Transform instance = backdrop.transform;
                _authoredPosition = instance.localPosition;
                _authoredRotation = instance.localRotation;
                if (tiles != null)
                    ShowTiles(tiles, boardSize, stageKey);
                _backdropRevealTargets = CombatBackdropRevealTargets.Read(instance, _parent, _placedTiles);
                _rockfallTunnelExplosionEnabled = rockfallTunnelExplosionEnabled;
                _rockfallTunnel = FindUniqueByName(_instance.transform, RockfallTunnelObjectName, stageKey);
                _rockfallRidgeStart = FindUniqueByName(_instance.transform, RockfallRidgeStartObjectName, stageKey);
                _rockfallRidgeEnd = FindUniqueByName(_instance.transform, RockfallRidgeEndObjectName, stageKey);
                backdrop.SetActive(true);
            }
            catch
            {
                Release();
                throw;
            }
        }

        /// <summary>
        /// 배경을 숨기고 이 연결에서 생성한 타일만 제거합니다.
        /// 여러 번 불려도 안전합니다.
        /// </summary>
        internal void Release()
        {
            GameObject instance = _instance;
            GameObject tileRoot = _tileRoot;
            _instance = null;
            _tileRoot = null;
            _tileSurface = null;
            _placedTiles = Array.Empty<Transform>();
            _backdropRevealTargets = Array.Empty<CombatBoardRevealTarget>();
            _rockfallTunnel = null;
            _rockfallRidgeStart = null;
            _rockfallRidgeEnd = null;
            _rockfallTunnelExplosionEnabled = true;
            if (instance != null)
            {
                instance.SetActive(false);
                instance.transform.SetLocalPositionAndRotation(_authoredPosition, _authoredRotation);
            }
            _cutout.Release();
            if (tileRoot != null)
            {
                tileRoot.SetActive(false);
                tileRoot.transform.SetParent(null, false);
                DestroyObject(tileRoot);
            }
        }

        // 프랍 아래(비활성 포함)에서 그 이름의 오브젝트를 찾습니다. 없으면 null이고, 둘이면 어느 자리인지 정할 수 없어 예외입니다.
        private static Transform FindUniqueByName(Transform root, string name, int stageKey)
        {
            Transform found = null;
            foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name != name)
                    continue;
                if (found != null)
                    throw new InvalidOperationException($"[StageViewPropPresenter] 맵 프리팹에 {name} 오브젝트가 둘 이상입니다. StageKey: {stageKey}");
                found = candidate;
            }
            return found;
        }

        // 바닥 타일 루트를 배경 아래 Offset 자리에 세우고, 배경(안의 카메라·타일 포함)을 돌리고 옮겨 게임 (0,0) 칸을 기준 타일 칸에 둔 뒤
        // 필드 칸별 타일 높이 표를 만듭니다(타일 맞춤 설계 TA3 2026-10-28 개정 5, 타일 높이 설계 TH2). 배경 높이는 데이터 값 그대로입니다(계획 P8).
        private void ShowTiles(CombatMapTilesData tiles, Vector2Int? boardSize, int stageKey)
        {
            if (boardSize == null)
            {
                throw new InvalidOperationException(
                    $"[StageViewPropPresenter] 바닥 타일을 필드에 맞추려면 전투(보드 크기)가 있어야 합니다. StageKey: {stageKey}");
            }
            FieldCellSpacing spacing = FieldCellSpacing.FromGridOutline(_field);
            Transform backdrop = _instance.transform;
            _tileRoot = new GameObject("MapTileRoot");
            Transform tileRoot = _tileRoot.transform;
            tileRoot.SetParent(backdrop, false);
            Transform[,] placed = StageMapTiles.Populate(tileRoot, tiles);
            Vector3 columnLocal = new(tiles.TileSize.x, 0f, 0f);
            Vector3 rowLocal = new(0f, 0f, tiles.TileSize.y);

            // 공통 계산의 필드 좌표 보정을 적용합니다. 타일은 배경 자식이라 같은 보정을 받습니다.
            Vector3 center = _parent.InverseTransformPoint(tileRoot.TransformPoint(tiles.GridCenter));
            CombatMapPlacementLayout placement = CombatMapPlacementLayout.Align(center,
                ToField(tileRoot, columnLocal), ToField(tileRoot, rowLocal), _parent.InverseTransformDirection(tileRoot.up),
                tiles.Columns, tiles.Rows, tiles.AnchorTile, boardSize.Value, spacing.Width, spacing.Length);
            backdrop.localPosition = placement.TransformPoint(backdrop.localPosition);
            backdrop.localRotation = placement.Rotation * backdrop.localRotation;
            bool fieldExceedsTiles = placement.FieldExceedsTiles;

            var bounds = new Bounds(tiles.GridCenter, new Vector3(tiles.Columns * tiles.TileSize.x, 0f, tiles.Rows * tiles.TileSize.y));
            var fieldBounds = new Bounds(Vector3.zero, new Vector3(boardSize.Value.x * spacing.Width, 0f, boardSize.Value.y * spacing.Length));
            _cutout.Bind(backdrop, tileRoot, bounds, fieldBounds, _parent);

            // 3) 맞춘 자리로 필드 칸마다 타일 윗면 높이와 타일을 적습니다(타일 높이 설계 TH2, 타일 교체 설계 TR2). 배경은 이 뒤로 움직이지 않습니다.
            _tileSurface = CombatMapTileSurface.Build(_parent, tileRoot, tiles, placed, boardSize.Value, spacing, out bool sharesTiles);
            var placedList = new List<Transform>(placed.Length);
            foreach (Transform tile in placed) placedList.Add(tile);
            _placedTiles = placedList.AsReadOnly();

            if (fieldExceedsTiles)
            {
                Debug.LogWarning(
                    $"[StageViewPropPresenter] 필드({boardSize.Value.x} × {boardSize.Value.y})가 기준 타일 {tiles.AnchorTile}에서 바닥 타일 맵({tiles.Columns} × {tiles.Rows}) 밖으로 넘쳐, 넘친 칸은 배경 위에 놓입니다. StageKey: {stageKey}",
                    tileRoot);
            }

            // 타일이 칸보다 커서 한 타일에 칸이 여럿 놓이면, 한 칸의 바닥 교체가 그 타일 전체를 비웁니다(타일 교체 설계 Q-TR3 A — 경고만).
            if (sharesTiles)
            {
                Debug.LogWarning(
                    $"[StageViewPropPresenter] 바닥 타일 한 장에 필드 칸이 둘 이상 놓입니다(타일 크기 {tiles.TileSize}). 바닥 교체(약한 지반·낭떠러지) 칸은 그 타일 전체를 비웁니다. StageKey: {stageKey}",
                    tileRoot);
            }
        }

        // 타일 루트 기준 벡터를 필드 칸 루트 기준으로 바꿉니다(위치·회전·배율 보정 반영).
        private Vector3 ToField(Transform tileRoot, Vector3 tileLocal) => _parent.InverseTransformVector(tileRoot.TransformVector(tileLocal));

        // EditMode 테스트에서는 Destroy를 쓸 수 없다.
        private static void DestroyObject(GameObject target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
