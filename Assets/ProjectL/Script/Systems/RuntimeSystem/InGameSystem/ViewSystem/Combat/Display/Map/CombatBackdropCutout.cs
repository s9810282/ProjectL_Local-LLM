using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>CutOut 레이어의 배경 메시가 바닥 타일 전체를 가리는 픽셀만 잘라냅니다.</summary>
    internal sealed class CombatBackdropCutout
    {
        private static readonly int WorldToTiles = Shader.PropertyToID("_CombatWorldToTiles");
        private static readonly int TilesMin = Shader.PropertyToID("_CombatTilesMin");
        private static readonly int TilesMax = Shader.PropertyToID("_CombatTilesMax");
        private readonly Dictionary<Material, Material> _copies = new();
        private readonly List<RendererState> _rendererStates = new();

        private sealed class RendererState
        {
            private readonly MeshRenderer _renderer;
            private readonly Material[] _materials;
            private readonly MaterialPropertyBlock _block = new();
            private readonly MaterialPropertyBlock[] _slotBlocks;

            internal RendererState(MeshRenderer renderer, Material[] materials)
            {
                _renderer = renderer;
                _materials = materials;
                renderer.GetPropertyBlock(_block);
                _slotBlocks = new MaterialPropertyBlock[materials.Length];
                for (int i = 0; i < _slotBlocks.Length; i++)
                {
                    var slot = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(slot, i);
                    if (!slot.isEmpty) _slotBlocks[i] = slot;
                }
            }

            internal void Restore()
            {
                if (_renderer == null) return;
                _renderer.sharedMaterials = _materials;
                _renderer.SetPropertyBlock(_block.isEmpty ? null : _block);
                for (int i = 0; i < _slotBlocks.Length; i++)
                    _renderer.SetPropertyBlock(_slotBlocks[i], i);
            }
        }

        internal void Bind(Transform backdrop, Transform tileRoot, Bounds tileGrid, Bounds fieldBounds, Transform field)
        {
            Matrix4x4 worldToTiles = tileRoot.worldToLocalMatrix;
            Bounds bounds = tileGrid;
            Encapsulate(ref bounds, fieldBounds, worldToTiles * field.localToWorldMatrix);
            foreach (MeshFilter tile in tileRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (tile.sharedMesh != null)
                    Encapsulate(ref bounds, tile.sharedMesh.bounds, worldToTiles * tile.transform.localToWorldMatrix);
            }

            int cutoutLayer = LayerMask.NameToLayer("CutOut");
            if (cutoutLayer < 0)
                throw new InvalidOperationException("[CombatBackdropCutout] CutOut 레이어를 찾을 수 없습니다.");
            var block = new MaterialPropertyBlock();
            foreach (MeshRenderer renderer in backdrop.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.gameObject.layer != cutoutLayer || renderer.transform.IsChildOf(tileRoot)) continue;
                Material[] original = renderer.sharedMaterials;
                var slots = (Material[])original.Clone();
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material source = slots[i];
                    if (source == null) continue;
                    if (!_copies.TryGetValue(source, out Material copy))
                    {
                        copy = CreateCutoutMaterial(source);
                        _copies.Add(source, copy);
                    }
                    if (copy == null) continue;
                    slots[i] = copy;
                    changed = true;
                }
                if (!changed) continue;
                _rendererStates.Add(new RendererState(renderer, original));
                renderer.sharedMaterials = slots;
                renderer.GetPropertyBlock(block);
                SetBounds(block, worldToTiles, bounds);
                renderer.SetPropertyBlock(block);
                // 슬롯별 블록은 Renderer 전체의 블록보다 우선하므로 기존 값과 합칩니다.
                for (int i = 0; i < slots.Length; i++)
                {
                    renderer.GetPropertyBlock(block, i);
                    if (block.isEmpty) continue;
                    SetBounds(block, worldToTiles, bounds);
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }

        private static void Encapsulate(ref Bounds bounds, Bounds meshBounds, Matrix4x4 toTiles)
        {
            Vector3 center = toTiles.MultiplyPoint3x4(meshBounds.center);
            Vector3 extents = meshBounds.extents;
            Vector3 radius = new(
                Mathf.Abs(toTiles.m00) * extents.x + Mathf.Abs(toTiles.m01) * extents.y + Mathf.Abs(toTiles.m02) * extents.z,
                Mathf.Abs(toTiles.m10) * extents.x + Mathf.Abs(toTiles.m11) * extents.y + Mathf.Abs(toTiles.m12) * extents.z,
                Mathf.Abs(toTiles.m20) * extents.x + Mathf.Abs(toTiles.m21) * extents.y + Mathf.Abs(toTiles.m22) * extents.z);
            bounds.Encapsulate(center - radius);
            bounds.Encapsulate(center + radius);
        }

        private static void SetBounds(MaterialPropertyBlock block, Matrix4x4 worldToTiles, Bounds bounds)
        {
            block.SetMatrix(WorldToTiles, worldToTiles);
            block.SetVector(TilesMin, bounds.min);
            block.SetVector(TilesMax, bounds.max);
        }

        private static Material CreateCutoutMaterial(Material source)
        {
            switch (source.shader.name)
            {
                case "Universal Render Pipeline/Lit":
                    Shader lit = Resources.Load<Shader>("View/CombatBackdropLit");
                    if (lit == null)
                        throw new InvalidOperationException("[CombatBackdropCutout] 배경 Lit 셰이더를 찾을 수 없습니다.");
                    var copy = new Material(source) { shader = lit };
                    copy.CopyPropertiesFromMaterial(source);
                    return copy;
                case "ProjectL/BaseShader/Cartoon":
                    var cartoon = new Material(source);
                    cartoon.EnableKeyword("PROJECTL_COMBAT_BOARD_CUTOUT");
                    return cartoon;
                default:
                    return null;
            }
        }

        internal void Release()
        {
            foreach (RendererState state in _rendererStates)
                state.Restore();
            _rendererStates.Clear();

            foreach (Material copy in _copies.Values)
            {
                if (copy == null) continue;
                if (Application.isPlaying) Object.Destroy(copy);
                else Object.DestroyImmediate(copy);
            }
            _copies.Clear();
        }
    }
}
