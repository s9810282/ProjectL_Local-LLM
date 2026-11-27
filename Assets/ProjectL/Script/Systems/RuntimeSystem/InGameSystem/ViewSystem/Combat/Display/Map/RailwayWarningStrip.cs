using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Railway.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.MeshSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>실제 선로 한 줄을 덮는 반투명 면과 테두리, 중앙 느낌표입니다. 판 밖 장식용 레일은 경고에 포함하지 않습니다.</summary>
    internal sealed class RailwayWarningStrip : IDisposable
    {
        private static readonly Vector2Int[] Box = { Vector2Int.zero };
        private readonly IReadOnlyList<CellCoord> _cells;
        private readonly GameObject _root;
        private readonly IMeshRenderHandle _outline;
        private readonly IMeshRenderHandle _fill;

        internal RailwayWarningStrip(Transform installation, IReadOnlyList<CellCoord> cells, FieldGridMapper mapper,
            RailwayVisualData config, StageFieldViewData style, IMeshSystemService meshes)
        {
            if (config.WarningOutlineMaterial == null || config.WarningMarkPrefab == null)
                throw new InvalidOperationException("[RailwayWarningStrip] 열차 경고 테두리 재질과 느낌표 프리팹이 필요합니다.");
            _cells = cells;
            _root = new GameObject("RailwayWarning");
            _root.SetActive(false);
            _root.transform.SetParent(installation, false);
            try
            {
                CellCoord first = cells[0];
                CellCoord last = cells[cells.Count - 1];
                float width = mapper.TotalWidth / mapper.ColumnCount;
                float length = mapper.TotalLength / mapper.RowCount;
                var size = new Vector2((last.X - first.X + 1) * width, (last.Y - first.Y + 1) * length);
                _root.transform.localPosition = (mapper.CellCenterToLocal(first) + mapper.CellCenterToLocal(last)) * 0.5f;

                var filter = _root.AddComponent<MeshFilter>();
                var renderer = _root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = config.WarningOutlineMaterial;
                ConfigureRenderer(renderer, FieldSortingOrders.RailwayWarningMark - 1);
                _outline = meshes.Register(filter);
                float cellSize = Mathf.Min(width, length);
                _outline.Update(new GridOutlineCreateData("RailwayWarning", Box, Vector3.zero, size,
                    0f, style.OutlineThickness, Color.white, dashLength: style.OutlineDashLength,
                    cornerRadius: style.OutlineCornerRadius * cellSize * 0.5f));

                var fill = new GameObject("RailwayWarningFill");
                fill.transform.SetParent(_root.transform, false);
                var fillRenderer = fill.AddComponent<MeshRenderer>();
                fillRenderer.sharedMaterial = config.WarningOutlineMaterial;
                ConfigureRenderer(fillRenderer, renderer.sortingOrder - 1);
                // 같은 붉은색을 쓰되 채움 농도는 다른 필드 경고와 같이 정하고, 면에는 점선을 넣지 않습니다.
                string colorKey = MaterialBaseTypeKey.MainColor.Name;
                Color tint = config.WarningOutlineMaterial.GetColor(colorKey);
                tint.a *= style.Colors.FillAlpha;
                var properties = new MaterialPropertyBlock();
                properties.SetColor(colorKey, tint);
                properties.SetFloat(ColorShaderPropertyKey.AreaOutlineDashEnabled.Name, 0f);
                fillRenderer.SetPropertyBlock(properties);
                _fill = meshes.Register(fill.AddComponent<MeshFilter>());
                Vector3 halfSpan = Vector3.right * (size.x * 0.5f);
                _fill.Update(new SingleLineCreateData(fill.name, -halfSpan, halfSpan, size.y, Color.white));

                Transform mark = Object.Instantiate(config.WarningMarkPrefab, _root.transform, false).transform;
                mark.localPosition = Vector3.up * 0.01f;
                mark.localScale *= cellSize;
                foreach (Renderer part in mark.GetComponentsInChildren<Renderer>(true))
                    ConfigureRenderer(part, FieldSortingOrders.RailwayWarningMark);
                mark.gameObject.SetActive(true);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Show(FieldGridMapper mapper)
        {
            // 경고 중 지형이 바뀌어도 박스 전체가 레일·타일 위로 보이게 합니다.
            float top = float.NegativeInfinity;
            foreach (CellCoord cell in _cells)
                top = Mathf.Max(top, mapper.CellWarningToWorld(cell).y);
            Vector3 center = _root.transform.position;
            center.y = top + 0.01f;
            _root.transform.position = center;
            _root.SetActive(true);
        }

        internal void Hide() => _root.SetActive(false);

        public void Dispose()
        {
            try
            {
                try { _fill?.Dispose(); }
                finally { _outline?.Dispose(); }
            }
            finally
            {
                _root.SetActive(false);
                if (Application.isPlaying) Object.Destroy(_root);
                else Object.DestroyImmediate(_root);
            }
        }

        private static void ConfigureRenderer(Renderer renderer, int order)
        {
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
