using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>표시와 입력이 공유하는 중심 기준 XZ 평면 좌표입니다.</summary>
    internal sealed class ArtifactBoardMapper
    {
        private readonly Transform _root;
        private readonly ArtifactPopupConfigData _config;

        internal ArtifactBoardMapper(Transform root, ArtifactPopupConfigData config)
        {
            _root = root != null ? root : throw new ArgumentNullException(nameof(root));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        internal bool TryMap(Ray ray, int width, int height, out CellCoord cell)
        {
            cell = default;
            if (!TryProject(ray, 0f, out Vector3 point)) return false;
            cell = CellAt(point, width, height);
            return true;
        }

        internal bool TryProjectModelPivot(Ray ray, out Vector3 point) =>
            TryProject(ray, _config.ModelHeight, out point);

        private bool TryProject(Ray ray, float heightOffset, out Vector3 point)
        {
            point = default;
            var localRay = new Ray(_root.InverseTransformPoint(ray.origin), _root.InverseTransformVector(ray.direction));
            var plane = new Plane(Vector3.up, _config.BoardCenter + Vector3.up * heightOffset);
            if (!plane.Raycast(localRay, out float distance)) return false;
            point = localRay.GetPoint(distance);
            return true;
        }

        internal CellCoord CellAt(Vector3 localPosition, int width, int height, Vector2 pivotOffset = default)
        {
            Vector3 point = localPosition - _config.BoardCenter;
            return new CellCoord(Mathf.FloorToInt(point.x / _config.CellSpacing + width * .5f - pivotOffset.x),
                Mathf.FloorToInt(point.z / _config.CellSpacing + height * .5f - pivotOffset.y));
        }

        /// <summary>회전한 점유 칸의 평균 중심을 앵커 기준의 칸 단위 값으로 구합니다.</summary>
        internal static Vector2 RotatedCellsCenter(IReadOnlyList<CellCoord> cells, Rotation4 rotation)
        {
            Vector2 min = new Vector2(cells[0].X, cells[0].Y);
            Vector2 max = min;
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < cells.Count; i++)
            {
                var point = new Vector2(cells[i].X, cells[i].Y);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
                sum += point;
            }

            // 실제 점유 칸은 Core의 응답을 그립니다. 여기서는 포인터를 앵커로 바꾸기 위해 평균 중심만 회전합니다.
            Vector2 center = sum / cells.Count;
            return rotation switch
            {
                Rotation4.R0 => center - min,
                Rotation4.R90 => new Vector2(center.y - min.y, max.x - center.x),
                Rotation4.R180 => max - center,
                Rotation4.R270 => new Vector2(max.y - center.y, center.x - min.x),
                _ => throw new ArgumentOutOfRangeException(nameof(rotation))
            };
        }

        internal Vector3 CellPosition(float x, float y, int width, int height, float heightOffset = 0)
        {
            return _config.BoardCenter + new Vector3((x - (width - 1) * .5f) * _config.CellSpacing,
                heightOffset, (y - (height - 1) * .5f) * _config.CellSpacing);
        }

        /// <summary>
        /// 아티팩트 모델의 판 로컬 자세를 정합니다. 위치 = 차지한 칸(<paramref name="offset"/> + 각 칸)의 평균 중심 + 모델 높이,
        /// 회전 = <see cref="BoardRotation.Yaw"/> × 프리팹 회전, 배율 = 프리팹 배율 × 모델 배율입니다. 배치 표시와 드래그 표시의 원본 하나입니다(M-09).
        /// </summary>
        internal void ApplyModelPose(Transform model, GameObject prefab, IReadOnlyList<CellCoord> cells, CellCoord offset,
            Rotation4 rotation, int width, int height)
            => ApplyModelPose(model, prefab, CellsCenter(cells, offset, width, height, _config.ModelHeight), rotation);

        internal static void ApplyModelPose(Transform model, GameObject prefab, Vector3 localPosition, Rotation4 rotation)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            model.localPosition = localPosition;
            model.localRotation = BoardRotation.Yaw(rotation) * prefab.transform.localRotation;
            model.localScale = prefab.transform.localScale;
        }

        /// <summary>
        /// 놓인 아티팩트의 판 위 확정 자세를 월드로 구합니다. 위치 = 차지한 칸 평균 중심(보드 평면 높이), 회전 = 판 루트 회전 × 놓은 방향.
        /// 모델 높이·배율·프리팹 회전은 넣지 않습니다. 드롭 이펙트의 기준 자리입니다(아티팩트 Drop·Idle 계획 TP-10).
        /// </summary>
        internal Pose PlacedWorldPose(IReadOnlyList<CellCoord> cells, Rotation4 rotation, int width, int height)
        {
            Vector3 local = CellsCenter(cells, default, width, height, 0f);
            return new Pose(_root.TransformPoint(local), _root.rotation * BoardRotation.Yaw(rotation));
        }

        // 차지한 칸(offset + 각 칸)의 평균 중심입니다. 모델 자세와 드롭 이펙트 자리가 함께 쓰는 식 하나입니다(M-09).
        private Vector3 CellsCenter(IReadOnlyList<CellCoord> cells, CellCoord offset, int width, int height, float heightOffset)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (cells.Count == 0) throw new ArgumentException("[ArtifactBoardMapper] 모델 자세에는 칸이 하나 이상 필요합니다.", nameof(cells));
            float x = 0f, y = 0f;
            for (int i = 0; i < cells.Count; i++)
            {
                x += offset.X + cells[i].X;
                y += offset.Y + cells[i].Y;
            }
            return CellPosition(x / cells.Count, y / cells.Count, width, height, heightOffset);
        }

        internal static bool Contains(CellCoord cell, int width, int height)
        {
            return cell.X >= 0 && cell.Y >= 0 && cell.X < width && cell.Y < height;
        }
    }
}
