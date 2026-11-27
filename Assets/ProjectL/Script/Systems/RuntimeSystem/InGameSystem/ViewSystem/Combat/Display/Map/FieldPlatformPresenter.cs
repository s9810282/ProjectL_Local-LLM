using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Platform.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 이동 플랫폼의 몸과 진행 방향 화살표입니다(기둥·플랫폼 View 설계 PP4). 원본 ID마다 인스턴스 하나이고, 플레이어에게 보이는 원본만 그립니다.
    /// 몸 = 칸 프리팹을 플랫폼 길이만큼 모양 축으로 늘어놓은 묶음, 화살표 = 진행 방향 앞 가장자리 너머에 하나입니다.
    /// 결과 끝·설치 때 <see cref="Render"/>가 최종 사실로 맞추고, 재생 중에는 플랫폼 처리기가 프레임(<see cref="ICombatPlatformField"/>)으로 옮깁니다.
    /// 플랫폼 예보(<see cref="ICombatPlatformForecastFeedback"/>)에서는 도착 예정 칸을 강조하고 그 가장자리에 첫 이동 방향 화살표를 놓습니다.
    /// </summary>
    /// <remarks>
    /// 위치·경로·방향은 모두 Core 사실(<see cref="MovingPlatformFact"/>·예보 경로)만 씁니다. 칸 높이는 바탕(바닥 타일 윗면) 기준이고,
    /// 플랫폼은 높이 표를 바꾸지 않습니다(밑의 낭떠러지·바닥이 바탕 0이라 탑승자도 같은 높이, 계획 b.4는 지금 필요 없음).
    /// 인스턴스는 원본이 사라질 때 지웁니다(전투 하나에 많지 않아 풀을 두지 않음).
    /// </remarks>
    internal sealed class FieldPlatformPresenter : ICombatPlatformField, ICombatPlatformForecastFeedback
    {
        private sealed class Instance
        {
            internal GameObject Root;
            internal Transform Arrow;
            internal readonly List<Transform> Cells = new();
            internal int Length;
            internal PlatformAxis ShapeAxis;
            internal PlatformAxis TravelAxis;
            internal MovingPlatformSpec Spec;
            // 지금 놓인 기준 칸·진행 부호입니다. 예보가 화살표를 옮겼다가 지울 때 이 자리로 되돌립니다.
            internal CellCoord Anchor;
            internal int Sign;
            // 화살표가 지금 예보 끝 자리를 가리키는지입니다.
            internal bool ArrowOnForecast;
        }

        private readonly Transform _parent;
        private readonly FieldView _field;
        private readonly Dictionary<long, Instance> _active = new();
        private readonly HashSet<long> _wanted = new();
        private readonly List<long> _removal = new();
        private readonly List<CellCoord> _forecastCells = new();
        private Transform _root;
        private bool _isReleased;

        // 진행 중 프레임입니다. 플랫폼 사건은 묶음 밖 장벽이라 한 번에 하나뿐입니다.
        private Instance _frame;
        private Vector3 _frameFrom;
        private Vector3 _frameTo;

        /// <param name="parent">필드 칸 루트입니다. 전용 루트를 이 아래에 만듭니다.</param>
        /// <param name="settings">플랫폼 표현 값입니다(View DB 설정 표).</param>
        /// <param name="field">예보 끝 자리 칸 강조를 둘 필드입니다.</param>
        internal FieldPlatformPresenter(Transform parent, PlatformVisualData settings, FieldView field)
        {
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
        }

        public PlatformVisualData Settings { get; }

        /// <summary>보이는 플랫폼을 최종 사실 자리·방향으로 맞추고, 빠진 원본의 인스턴스를 지웁니다.</summary>
        internal void Render(IReadOnlyList<MovingPlatformFact> platforms, FieldGridMapper mapper)
        {
            if (_isReleased) return;
            if (platforms == null) throw new ArgumentNullException(nameof(platforms));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            _frame = null;
            _wanted.Clear();
            for (int i = 0; i < platforms.Count; i++)
            {
                MovingPlatformFact platform = platforms[i];
                if (!CombatEnvironmentFacts.IsShown(platform)) continue;
                Place(Acquire(platform), platform.Cell, platform.TravelSign, platform.Spec, mapper);
                _wanted.Add(platform.Id);
            }
            _removal.Clear();
            foreach (long id in _active.Keys)
            {
                if (!_wanted.Contains(id))
                    _removal.Add(id);
            }
            for (int i = 0; i < _removal.Count; i++)
                Remove(_removal[i]);
            _removal.Clear();
            _wanted.Clear();
        }

        public bool BeginFrame(MovingPlatformFact from, MovingPlatformFact to, FieldGridMapper mapper)
        {
            if (from == null) throw new ArgumentNullException(nameof(from));
            if (to == null) throw new ArgumentNullException(nameof(to));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            _frame = null;
            if (_isReleased || !CombatEnvironmentFacts.IsShown(from) && !CombatEnvironmentFacts.IsShown(to)) return false;
            Instance instance = Acquire(from);
            // 출발 자리와 이동 중 방향으로 놓고, 도착 자리는 몸 가운데만 구합니다(모양은 같아 칸 배치는 그대로 따라감).
            Place(instance, from.Cell, from.TravelSign, from.Spec, mapper);
            _frame = instance;
            _frameFrom = instance.Root.transform.position;
            _frameTo = CenterOf(to.Spec.FootprintAt(to.Cell), mapper);
            return true;
        }

        public void TickFrame(float progress)
        {
            if (_frame == null || _frame.Root == null) return;
            _frame.Root.transform.position = Vector3.LerpUnclamped(_frameFrom, _frameTo, Mathf.Clamp01(progress));
        }

        public void Show(MovingPlatformFact fact, FieldGridMapper mapper)
        {
            if (fact == null) throw new ArgumentNullException(nameof(fact));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (_frame != null && _active.TryGetValue(fact.Id, out Instance framed) && framed == _frame)
                _frame = null;
            if (_isReleased) return;
            if (!CombatEnvironmentFacts.IsShown(fact))
            {
                Remove(fact.Id);
                return;
            }
            Place(Acquire(fact), fact.Cell, fact.TravelSign, fact.Spec, mapper);
        }

        void ICombatPlatformForecastFeedback.ShowPlatformForecast(IReadOnlyList<PlatformForecastPath> paths, bool conditional)
        {
            if (paths == null) throw new ArgumentNullException(nameof(paths));
            if (_isReleased) return;
            FieldGridMapper mapper = _field.Mapper;
            _forecastCells.Clear();
            if (mapper == null) return;
            RestoreArrows();
            // 조건부(공개 정보 기준) 예보도 지금은 같은 모양으로 그립니다. 다른 정보로 바뀔 수 있다는 뜻은 호버 설명이 맡습니다(계획 d.3 정정).
            for (int i = 0; i < paths.Count; i++)
            {
                PlatformForecastPath path = paths[i];
                // 움직이지 않는 플랫폼(막힘·탑승 불가)은 지금 자리와 같아 그리지 않습니다.
                if (path.Steps.Count == 0) continue;
                if (!_active.TryGetValue(path.PlatformSourceId, out Instance instance)) continue;
                if (!instance.Spec.ContainsAnchor(path.FinalAnchor)) continue;
                IReadOnlyList<CellCoord> cells = instance.Spec.FootprintAt(path.FinalAnchor);
                for (int c = 0; c < cells.Count; c++)
                {
                    if (mapper.IsInside(cells[c]))
                        _forecastCells.Add(cells[c]);
                }
                // 제자리 반전은 건너뛰고 처음 한 칸 움직이는 방향을 표시합니다.
                foreach (PlatformForecastStep step in path.Steps)
                {
                    if (step.Kind != PlatformStepKind.Translation) continue;
                    PlaceArrow(instance.Arrow, cells, instance, step.TravelSign, mapper);
                    instance.ArrowOnForecast = true;
                    break;
                }
            }
            if (_forecastCells.Count > 0) _field.SetLayerCells(FieldHighlightLayer.PlatformForecast, _forecastCells);
            else _field.ClearLayer(FieldHighlightLayer.PlatformForecast);
        }

        void ICombatPlatformForecastFeedback.ClearPlatformForecast()
        {
            if (_isReleased) return;
            RestoreArrows();
            _forecastCells.Clear();
            if (_field.Mapper != null) _field.ClearLayer(FieldHighlightLayer.PlatformForecast);
        }

        /// <summary>
        /// 진입 연출이 Object와 함께 감췄다가 보일 플랫폼 몸(칸·화살표를 품은 루트)을 모읍니다(2026-11-19 사용자 "Object처럼 나중에").
        /// 첫 사실 그리기 뒤 진입 준비가 부릅니다. 켜진 것만 담습니다.
        /// </summary>
        internal void CollectEntryPlatforms(List<Transform> targets)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (_isReleased) return;
            foreach (Instance instance in _active.Values)
                if (instance.Root != null && instance.Root.activeInHierarchy) targets.Add(instance.Root.transform);
        }

        /// <summary>모든 플랫폼 표시와 예보를 지웁니다. 전용 루트는 남깁니다.</summary>
        internal void Clear()
        {
            _frame = null;
            _removal.Clear();
            _removal.AddRange(_active.Keys);
            for (int i = 0; i < _removal.Count; i++)
                Remove(_removal[i]);
            _removal.Clear();
            _forecastCells.Clear();
        }

        /// <summary>Clear 뒤 전용 루트까지 없앱니다. 이후 호출은 무시합니다.</summary>
        internal void Release()
        {
            if (_isReleased) return;
            try
            {
                Clear();
            }
            finally
            {
                _isReleased = true;
                if (_root != null) Destroy(_root.gameObject);
                _root = null;
            }
        }

        private Instance Acquire(MovingPlatformFact fact)
        {
            if (_active.TryGetValue(fact.Id, out Instance existing) && existing.Root != null &&
                existing.Length == fact.Spec.Length && existing.ShapeAxis == fact.Spec.ShapeAxis && existing.TravelAxis == fact.Spec.TravelAxis)
                return existing;
            if (existing != null) Remove(fact.Id);
            if (_root == null)
            {
                _root = new GameObject("FieldPlatforms").transform;
                _root.SetParent(_parent, false);
            }
            var instance = new Instance
            {
                Root = new GameObject($"FieldPlatform_{fact.Id}"),
                Length = fact.Spec.Length,
                ShapeAxis = fact.Spec.ShapeAxis,
                TravelAxis = fact.Spec.TravelAxis,
                Spec = fact.Spec,
            };
            instance.Root.transform.SetParent(_root, false);
            for (int i = 0; i < fact.Spec.Length; i++)
            {
                GameObject cell = Object.Instantiate(Settings.CellPrefab, instance.Root.transform, false);
                cell.name = $"Cell_{i}";
                instance.Cells.Add(cell.transform);
            }
            instance.Arrow = Object.Instantiate(Settings.ArrowPrefab, instance.Root.transform, false).transform;
            instance.Arrow.name = "Arrow";
            _active.Add(fact.Id, instance);
            return instance;
        }

        // 몸 가운데를 루트에 두고 칸·화살표를 그 아래 놓습니다. 회전은 필드 기준이고 칸 크기는 지형 칸 배율(한 칸 = 2 기준)을 따릅니다.
        private void Place(Instance instance, CellCoord anchor, int sign, MovingPlatformSpec spec, FieldGridMapper mapper)
        {
            IReadOnlyList<CellCoord> cells = spec.FootprintAt(anchor);
            Transform root = instance.Root.transform;
            root.SetPositionAndRotation(CenterOf(cells, mapper), mapper.RotationToWorld(Rotation4.R0));
            float scale = mapper.TerrainCellScale;
            Vector3 prefabScale = Settings.CellPrefab.transform.localScale;
            for (int i = 0; i < instance.Cells.Count && i < cells.Count; i++)
            {
                Transform cell = instance.Cells[i];
                cell.position = BaseOf(cells[i], mapper) + root.rotation * Settings.CellLocalOffset;
                cell.rotation = root.rotation * Settings.CellPrefab.transform.localRotation;
                cell.localScale = prefabScale * scale;
            }
            instance.Anchor = anchor;
            instance.Sign = sign;
            instance.ArrowOnForecast = false;
            PlaceArrow(instance.Arrow, cells, instance, sign, mapper);
            if (!instance.Root.activeSelf) instance.Root.SetActive(true);
        }

        // 예보가 옮긴 화살표를 지금 자리·지금 방향으로 되돌립니다.
        private void RestoreArrows()
        {
            FieldGridMapper mapper = _field.Mapper;
            if (mapper == null) return;
            foreach (Instance instance in _active.Values)
            {
                if (!instance.ArrowOnForecast || instance.Root == null) continue;
                PlaceArrow(instance.Arrow, instance.Spec.FootprintAt(instance.Anchor), instance, instance.Sign, mapper);
                instance.ArrowOnForecast = false;
            }
        }

        // 화살표는 진행 방향 앞 가장자리에서 설정 거리만큼 더 나간 자리에, 진행 방향을 보게 둡니다.
        // 진행 축이 모양 축과 같으면 앞 칸 = 진행 방향 끝 칸, 다르면 칸들이 나란해 몸 가운데에서 한 칸 반쪽 앞입니다.
        private void PlaceArrow(Transform arrow, IReadOnlyList<CellCoord> cells, Instance instance, int sign, FieldGridMapper mapper)
        {
            if (arrow == null || cells.Count == 0) return;
            PlatformAxis travel = instance.TravelAxis;
            CellCoord step = travel == PlatformAxis.Horizontal ? new CellCoord(sign, 0) : new CellCoord(0, sign);
            Vector3 direction = mapper.CellOffsetToWorld(step);
            float cellWidth = direction.magnitude;
            direction = cellWidth > 0f ? direction / cellWidth : Vector3.forward;
            Vector3 front;
            if (travel == instance.ShapeAxis)
                front = BaseOf(sign > 0 ? cells[cells.Count - 1] : cells[0], mapper);
            else
                front = CenterOf(cells, mapper);
            Vector3 position = front + direction * (cellWidth * (0.5f + Settings.ArrowDistance)) + mapper.WorldUp * Settings.ArrowLift;
            Quaternion rotation = Quaternion.LookRotation(direction, mapper.WorldUp) * Settings.ArrowPrefab.transform.localRotation;
            arrow.SetPositionAndRotation(position, rotation);
            if (!arrow.gameObject.activeSelf) arrow.gameObject.SetActive(true);
        }

        private static Vector3 BaseOf(CellCoord cell, FieldGridMapper mapper) => mapper.LocalToWorld(mapper.CellBaseToLocal(cell));

        private static Vector3 CenterOf(IReadOnlyList<CellCoord> cells, FieldGridMapper mapper)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < cells.Count; i++) sum += BaseOf(cells[i], mapper);
            return cells.Count > 0 ? sum / cells.Count : Vector3.zero;
        }

        private void Remove(long id)
        {
            if (!_active.Remove(id, out Instance instance)) return;
            if (_frame == instance) _frame = null;
            Destroy(instance.Root);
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
