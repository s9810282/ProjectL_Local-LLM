using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 기둥이 만든 잔해 벽(그리고 기둥으로 메운 낭떠러지, 2026-11-22)의 전용 외형입니다(2026-11-19 사용자 "잔해 전용 프리팹 추가"). Core는 잔해를 보통 벽(<see cref="StaticTerrainKind.Wall"/>)으로 만들어
    /// 사실만으로는 일반 벽과 구별되지 않으므로, 기둥 지형 바뀜 사건(54)에서 새로 생긴 벽의 원본 ID를 이 전투 동안 기억하고 그 원본만 이 프리팹으로 그립니다.
    /// 지형 표시(<see cref="FieldTerrainPresenter"/>)가 갖고, 기억한 원본은 일반 벽 외형으로 그리지 않습니다(<see cref="IsDebris"/>).
    /// </summary>
    /// <remarks>
    /// 잔해 칸은 기둥에서 가까운 순서로 하단·중단·상단 프리팹을 씁니다(2026-11-22 사용자, <see cref="PartOf"/>). 방향은 낙하 방향(<see cref="FallFacing"/>) 기준이고, 처음 놓을 때 Y 각도를 설정 범위에서 한 번 골라
    /// 원본마다 기억하므로 결과 끝 다시 그리기에서도 각도가 바뀌지 않습니다. 위치 보정은 돌린 잔해 기준입니다.
    /// 그 자리 프리팹이 비어 있으면 그 잔해는 기억하지 않아 일반 벽 외형입니다. 칸 높이(벽의 표면 높이)는 지금처럼 벽 외형 값입니다.
    /// 기억은 표시 정리(<see cref="Clear"/>) 때 비웁니다 — 같은 전투 위 다시 세우기(에디터 실시간 반영)에서는 잔해가 일반 벽으로 돌아갑니다.
    /// </remarks>
    internal sealed class FieldPillarDebris
    {
        private readonly Transform _parent;
        private readonly CombatPillarDebrisSettings _settings;
        private readonly Dictionary<long, Look> _ids = new();
        private readonly Dictionary<long, GameObject> _shown = new();
        // 놓았지만 아직 보이지 않게 둔 잔해 원본입니다(붕괴 클립이 끝날 때 드러냄, 2026-11-22 사용자 "클립 조각과 잔해가 겹쳐 꼬여 보임").
        private readonly HashSet<long> _hidden = new();
        private readonly List<long> _removal = new();
        // 다시 그릴 때 사실에서 사라진(또는 잔해 종류가 아닌) 원본입니다. 기억에서 뺍니다(2026-11-22 검토 L10).
        private readonly List<long> _forget = new();
        private Transform _root;

        // 원본 하나의 고른 외형입니다(자리 프리팹·보정과 한 번 정한 방향 = 낙하 방향 × Y 각도).
        private readonly struct Look
        {
            internal Look(CombatPillarDebrisPiece piece, Quaternion facing, Vector3 offset)
            {
                Piece = piece;
                Facing = facing;
                Offset = offset;
            }

            internal CombatPillarDebrisPiece Piece { get; }
            internal Quaternion Facing { get; }
            // 그 칸에 쓰는 위치 보정입니다: 메운 낭떠러지면 낭떠러지용, 아니면 보통 보정입니다.
            internal Vector3 Offset { get; }
        }

        /// <summary>
        /// 잔해 칸이 기둥에서 몇 칸 떨어졌는지입니다(여덟 방향이라 가로·세로 중 큰 쪽, 기둥 옆 = 1). 잔해 자리(<see cref="PartOf"/>)와 붕괴 클립 착지 자리가 같은 규칙을 씁니다.
        /// </summary>
        internal static int DistanceOf(CombatPillarFallEvent fall, CellCoord cell)
        {
            if (fall == null) throw new ArgumentNullException(nameof(fall));
            return Math.Max(Math.Abs(cell.X - fall.PillarCell.X), Math.Abs(cell.Y - fall.PillarCell.Y));
        }

        /// <summary>
        /// 잔해가 놓이는 칸 바닥의 월드 자리입니다: 칸 가운데 + 그 칸 바닥 타일 윗면 높이. 메운 낭떠러지는 아직 구멍 높이(바닥 교체)가 남아 있을 수 있어 칸 바탕 대신 타일 바탕을 씁니다(벽 칸은 둘이 같음).
        /// 잔해 놓기와 붕괴 클립 착지 자리가 함께 씁니다.
        /// </summary>
        internal static Vector3 GroundOf(FieldGridMapper mapper, CellCoord cell)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            return mapper.LocalToWorld(mapper.CellCenterToLocal(cell) + Vector3.up * mapper.Surface.TileBaseHeightAt(cell));
        }

        /// <summary>
        /// 기둥이 쓰러지는 방향입니다: 앞(+Z)이 낙하 방향, 위가 필드 위쪽인 회전입니다. 붕괴 클립 모델과 잔해가 같은 규칙을 씁니다(2026-11-22 사용자 "잔해 회전을 클립에 맞춤").
        /// 낙하 방향 칸 차이는 필드 평면 위 월드 방향으로 바꿉니다. 방향이 없으면 필드 회전입니다.
        /// </summary>
        internal static Quaternion FallFacing(FieldGridMapper mapper, CellCoord direction)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            Quaternion field = mapper.RotationToWorld(Rotation4.R0);
            Vector3 up = field * Vector3.up;
            Vector3 fall = Vector3.ProjectOnPlane(mapper.CellOffsetToWorld(direction), up);
            return fall.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(fall, up) : field;
        }

        /// <param name="settings">잔해 외형 설정입니다(하단·중단·상단 프리팹·보정·Y 각도 범위). null이면 잔해도 모두 일반 벽 외형입니다.</param>
        internal FieldPillarDebris(Transform parent, CombatPillarDebrisSettings settings)
        {
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            _settings = settings;
        }

        /// <summary>그 원본이 이 외형으로 그리는 잔해인지입니다. 지형 표시는 참이면 일반 외형으로 그리지 않습니다.</summary>
        internal bool IsDebris(long sourceId) => _ids.ContainsKey(sourceId);

        /// <summary>
        /// 잔해 칸이 기둥의 어느 자리인지입니다. 기둥 칸에서 칸 거리(<see cref="DistanceOf"/>) 1이 하단, 낙하 길이와 같으면 상단(길이 2 이상일 때), 나머지는 중단입니다.
        /// 판 끝에서 잘린 낙하는 상단이 없을 수 있습니다. 붕괴 클립 조각의 착지 짝(<c>CombatPillarCollapsePlayer</c>)도 같은 규칙입니다.
        /// </summary>
        internal static CombatPillarDebrisPart PartOf(CombatPillarFallEvent fall, CellCoord cell)
        {
            int distance = DistanceOf(fall, cell);
            if (distance <= 1) return CombatPillarDebrisPart.Bottom;
            return distance >= fall.FallLength ? CombatPillarDebrisPart.Top : CombatPillarDebrisPart.Middle;
        }

        /// <summary>
        /// 기둥이 새로 만든 벽·메운 낭떠러지를 잔해로 기억하고 놓습니다. 프리팹이 없거나 잔해 종류가 아니면 false이고, 부르는 쪽이 일반 외형으로 그립니다.
        /// </summary>
        /// <param name="hidden">참이면 놓되 보이지 않게 두고, <see cref="Reveal"/>로 드러냅니다.</param>
        internal bool TryShowNew(CombatPillarTerrainEvent terrain, FieldGridMapper mapper, bool hidden = false)
        {
            if (terrain == null) throw new ArgumentNullException(nameof(terrain));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            StaticTerrainFact wall = terrain.Final;
            if (_settings == null || !IsDebrisKind(wall.Kind)) return false;
            CombatPillarDebrisPiece piece = _settings.PieceOf(PartOf(terrain.Fall, wall.Cell));
            if (piece.Prefab == null) return false;
            // 방향은 처음 놓을 때 한 번만 정합니다(다시 그려도 같은 방향). Y 각도는 낙하 방향 기준이고 범위 끝값을 포함합니다.
            Quaternion facing = FallFacing(mapper, terrain.Fall.Direction) * Quaternion.Euler(0f, UnityEngine.Random.Range(_settings.YawMin, _settings.YawMax), 0f);
            Vector3 offset = wall.Kind == StaticTerrainKind.FilledCliff ? piece.FilledCliffOffset : piece.Offset;
            _ids[wall.Id] = new Look(piece, facing, offset);
            if (hidden) _hidden.Add(wall.Id);
            else _hidden.Remove(wall.Id);
            if (CombatEnvironmentFacts.IsShown(wall)) Place(wall, mapper);
            return true;
        }

        // 잔해 외형을 쓰는 종류입니다: 기둥이 만든 새 벽과 기둥으로 메운 낭떠러지(2026-11-22 사용자 "낭떠러지에 생기는 타일도 잔해 모습").
        private static bool IsDebrisKind(StaticTerrainKind kind) => kind == StaticTerrainKind.Wall || kind == StaticTerrainKind.FilledCliff;

        /// <summary>
        /// 잔해로 그리는 메운 낭떠러지 칸마다 <paramref name="mark"/>를 부릅니다. 지형 표시가 그 칸의 바닥 타일을 계속 꺼 두는 데 씁니다(잔해가 구멍을 덮음).
        /// </summary>
        internal void VisitFilledCliffs(MovementEnvironmentFacts environment, Action<CellCoord> mark)
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (mark == null) throw new ArgumentNullException(nameof(mark));
            if (_ids.Count == 0) return;
            IReadOnlyList<MovementTileFact> tiles = environment.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i] is not StaticTerrainFact fact || fact.Kind != StaticTerrainKind.FilledCliff || !_ids.ContainsKey(fact.Id)) continue;
                if (CombatEnvironmentFacts.IsShown(fact)) mark(fact.Cell);
            }
        }

        /// <summary>숨겨 둔 잔해를 드러냅니다. 이미 지워졌거나 숨기지 않았으면 아무 일도 하지 않습니다.</summary>
        internal void Reveal(long sourceId)
        {
            if (!_hidden.Remove(sourceId)) return;
            if (_shown.TryGetValue(sourceId, out GameObject instance) && instance != null && !instance.activeSelf) instance.SetActive(true);
        }

        /// <summary>
        /// 기억한 잔해를 최종 사실로 맞춥니다: 켜진·보이는 원본은 놓고, 보이지 않는 원본은 지웁니다.
        /// 사실에서 사라졌거나 꺼졌거나 잔해 종류가 아니게 된 원본은 기억에서도 뺍니다(2026-11-22 검토 L10 — 기억이 전투 내내 쌓이지 않게).
        /// </summary>
        internal void Render(MovementEnvironmentFacts environment, FieldGridMapper mapper)
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (_ids.Count == 0) return;
            _removal.Clear();
            _removal.AddRange(_shown.Keys);
            _forget.Clear();
            _forget.AddRange(_ids.Keys);
            IReadOnlyList<MovementTileFact> tiles = environment.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i] is not StaticTerrainFact wall || !_ids.ContainsKey(wall.Id)) continue;
                if (!wall.Active || !IsDebrisKind(wall.Kind)) continue;
                _forget.Remove(wall.Id);
                if (!CombatEnvironmentFacts.IsShown(wall)) continue;
                Place(wall, mapper);
                _removal.Remove(wall.Id);
            }
            for (int i = 0; i < _removal.Count; i++) Remove(_removal[i]);
            _removal.Clear();
            for (int i = 0; i < _forget.Count; i++)
            {
                _ids.Remove(_forget[i]);
                _hidden.Remove(_forget[i]);
            }
            _forget.Clear();
        }

        /// <summary>놓은 잔해를 모두 지우고 기억도 비웁니다(전투가 바뀌면 원본 ID가 다시 쓰일 수 있음).</summary>
        internal void Clear()
        {
            _removal.Clear();
            _removal.AddRange(_shown.Keys);
            for (int i = 0; i < _removal.Count; i++) Remove(_removal[i]);
            _removal.Clear();
            _forget.Clear();
            _ids.Clear();
            _hidden.Clear();
        }

        /// <summary>Clear 뒤 전용 루트까지 없앱니다.</summary>
        internal void Release()
        {
            Clear();
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

        // 칸 바닥(GroundOf, 바닥 타일 윗면)에 놓습니다. 크기·보정은 지형 칸 배율을 곱하지 않고 프리팹 값 그대로입니다 — 무너진 기둥(유닛, 칸 배율 없음)과
        // 같은 단위라 기둥 프리팹과 같은 값이면 같은 크기입니다(2026-11-22 사용자 "칸 배율 빼기").
        // 회전 = 낙하 방향 × Y 각도 × 프리팹 자체 회전, 위치 = 칸 바탕 + (낙하 방향 × Y 각도) 기준 보정입니다.
        private void Place(StaticTerrainFact wall, FieldGridMapper mapper)
        {
            if (!mapper.IsInside(wall.Cell)) return;
            Look look = _ids[wall.Id];
            GameObject prefab = look.Piece.Prefab;
            if (!_shown.TryGetValue(wall.Id, out GameObject instance) || instance == null)
            {
                if (_root == null)
                {
                    _root = new GameObject("FieldPillarDebris").transform;
                    _root.SetParent(_parent, false);
                }
                instance = Object.Instantiate(prefab, _root, false);
                instance.name = $"PillarDebris_{wall.Id}";
                _shown[wall.Id] = instance;
            }
            Transform transform = instance.transform;
            Quaternion facing = look.Facing;
            Vector3 position = GroundOf(mapper, wall.Cell) + facing * look.Offset;
            transform.SetPositionAndRotation(position, facing * prefab.transform.localRotation);
            transform.localScale = prefab.transform.localScale;
            bool visible = !_hidden.Contains(wall.Id);
            if (instance.activeSelf != visible) instance.SetActive(visible);
        }

        private void Remove(long id)
        {
            if (_shown.Remove(id, out GameObject instance)) Destroy(instance);
        }

        private static void Destroy(GameObject gameObject)
        {
            if (gameObject == null) return;
            gameObject.SetActive(false);
            if (Application.isPlaying) Object.Destroy(gameObject);
            else Object.DestroyImmediate(gameObject);
        }
    }
}
