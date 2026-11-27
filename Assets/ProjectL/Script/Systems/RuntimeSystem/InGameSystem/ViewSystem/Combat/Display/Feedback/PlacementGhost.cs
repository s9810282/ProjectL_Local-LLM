using System;
using System.Collections.Generic;
using ProjectL.Framework.Utility;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Feedback
{
    /// <summary>
    /// Drag 중인 유닛의 고스트 모형을 띄웁니다(옛 PlacementGhostPresenter·Pool·Instance 이식, 계획 E.2).
    /// Core 상태를 만지지 않는 표시 전용입니다.
    /// </summary>
    /// <remarks>
    /// 고스트 재질·색·크기·높이는 View DB(StageFieldView)에서 읽습니다. 색은 Renderer마다 받은 색 손잡이(<see cref="IColorHandle"/>)로 바꿉니다(설계 §13.3).
    /// 배치 Drag는 Core 배치 응답으로 유효·무효 색을(<see cref="SetPlaceable"/>), 이동 고스트는 응답 전 중립 색과 유효·무효 색을(<see cref="SetMovementTint"/>) 씁니다.
    /// 이동 드래그는 커서를 따라가는 목적지 고스트와 출발지(원래 칸) 고스트 둘을 함께 띄웁니다(이동 고스트 설계 D9, 2026-11-27).
    /// 목적지 고스트만 반투명 사본 재질(<see cref="TransparentMaterials"/>)을 써서 필드 설정의 목적지 고스트 알파가 실제 투명도가 됩니다(잔상, 2026-11-27 호진 "이동 고스트만").
    /// 출발지 고스트와 배치 고스트는 원래 재질 그대로라 색의 알파가 보이지 않습니다(호진 "출발지 고스트는 건들리지 말지").
    /// </remarks>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display")]
    [DisallowMultipleComponent]
    public sealed class PlacementGhost : MonoBehaviour
    {
        // 이동 드래그가 한 번에 띄우는 고스트 수(목적지 + 출발지)입니다. 미리 만들 수입니다.
        private const int MovementGhostCount = 2;

        [Tooltip("고스트 인스턴스를 둘 루트입니다.")]
        [SerializeField] private Transform ghostRoot;

        private readonly Dictionary<GameObject, CustomPool<GhostInstance>> _pools = new();
        private IUnitVisualTableQuery _visuals;
        private StageFieldViewData _config;
        private IColorSystemService _colors;
        private GhostInstance _active;
        // 이동 드래그 동안 출발지(원래 칸)에 서 있는 고스트입니다. 목적지 고스트(_active)와 같은 프리팹 풀에서 빌리고, 숨길 때 함께 돌려줍니다.
        private GhostInstance _origin;
        private readonly List<GhostInstance> _instances = new List<GhostInstance>();
        // 이동 고스트가 쓰는 반투명 사본 재질입니다. 원본 재질마다 하나를 만들어 모든 고스트 인스턴스가 함께 쓰고 Release에서 지웁니다(이동 고스트 설계 D9).
        private readonly TransparentMaterials _transparentMaterials = new TransparentMaterials();

        internal void Configure(IUnitVisualTableQuery visuals, StageFieldViewData config, IColorSystemService colors)
        {
            Release();
            _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _colors = colors ?? throw new ArgumentNullException(nameof(colors));
        }

        /// <summary>배치 Drag 고스트를 띄웁니다(원래 재질 그대로). 같은 종류가 이미 떠 있으면 그대로 둡니다.</summary>
        internal void Show(EntityKey entityKey)
        {
            ShowActive(entityKey);
            _active.SetTransparent(false);
        }

        // 커서를 따라가는 고스트(배치 고스트·이동 목적지 고스트)를 그 종류로 띄웁니다. 같은 종류가 이미 떠 있으면 그대로 둡니다.
        private void ShowActive(EntityKey entityKey)
        {
            if (_visuals == null)
                throw new InvalidOperationException("[PlacementGhost] Configure가 먼저 필요합니다.");

            GameObject prefab = _visuals.GetUnitVisual(entityKey).Prefab;
            if (_active != null && _active.Prefab == prefab)
                return;

            Hide();
            _active = Rent(prefab);
            _active.SetVisible(true);
        }

        /// <summary>
        /// 그 종류의 고스트를 처음 띄울 때 만들던 인스턴스를 전투 설치 때 만들어 숨긴 채 풀에 넣습니다(GC 끊김 설계 GH6, 계획 TP-6).
        /// 이동 드래그가 목적지·출발지 고스트 둘을 한 번에 띄우므로 프리팹마다 둘을 만듭니다(배치 드래그는 하나만 씀, 이동 고스트 설계 D9).
        /// 이미 그 프리팹의 풀이 있으면(쓴 적 있음) 그대로 둡니다.
        /// </summary>
        internal void Prewarm(EntityKey entityKey)
        {
            if (_visuals == null)
                throw new InvalidOperationException("[PlacementGhost] Configure가 먼저 필요합니다.");

            GameObject prefab = _visuals.GetUnitVisual(entityKey).Prefab;
            if (_pools.ContainsKey(prefab))
                return;
            CustomPool<GhostInstance> pool = PoolOf(prefab);
            for (int i = 0; i < MovementGhostCount; i++)
                pool.Return(Create(prefab));
        }

        internal void MoveTo(Vector3 worldPosition)
        {
            _active?.SetPosition(worldPosition + _config.GhostWorldOffset);
        }

        /// <summary>배치 가능·불가 색입니다(DB의 유효·무효 색). Core 배치 응답으로 정합니다(설계 §21.1).</summary>
        internal void SetPlaceable(bool placeable)
        {
            _active?.SetTint(placeable ? _config.ValidGhostTint : _config.InvalidGhostTint);
        }

        /// <summary>
        /// 이동 드래그 고스트를 띄웁니다. 목적지 고스트는 중립 색으로 숨긴 채 두고(첫 포인터 갱신 때 보임), 출발지 고스트는 <paramref name="originPosition"/>(칸 표면)에
        /// 출발지 고스트 색으로 바로 보입니다. 둘은 같은 회전입니다. 목적지 고스트만 반투명 사본 재질을 써서 알파가 실제 투명도가 되고(잔상), 출발지 고스트는 원래 재질입니다.
        /// </summary>
        internal void ShowMovement(EntityKey key, Quaternion rotation, Vector3 originPosition)
        {
            ShowActive(key);
            _active.SetTransparent(true);
            _active.SetRotation(rotation);
            _active.SetTint(MovementTint(CombatHoverState.Neutral));
            _active.SetVisible(false);

            ReturnToPool(ref _origin);
            // 출발지 고스트는 원래 재질 그대로입니다(빌릴 때 원래 재질, 2026-11-27 호진 "출발지 고스트는 건들리지 말지").
            _origin = Rent(_active.Prefab);
            _origin.SetRotation(rotation);
            _origin.SetPosition(originPosition + _config.GhostWorldOffset);
            _origin.SetTint(_config.OriginGhostTint);
            _origin.SetVisible(true);
        }

        internal void SetMovementTint(CombatHoverState state)
        {
            _active?.SetTint(MovementTint(state));
        }

        // 목적지 고스트 색입니다. 유효·무효·중립 색의 RGB에 목적지 고스트 알파를 씁니다(배치 고스트의 알파와 따로, 이동 고스트 설계 D9).
        private Color MovementTint(CombatHoverState state)
        {
            Color tint = state == CombatHoverState.Valid ? _config.ValidGhostTint
                : state == CombatHoverState.Invalid ? _config.InvalidGhostTint : _config.NeutralGhostTint;
            tint.a = _config.MovementGhostAlpha;
            return tint;
        }

        internal void SetMovementVisible(bool visible) => _active?.SetVisible(visible);

        internal void Release()
        {
            List<Exception> errors = null;
            try
            {
                Hide();
            }
            catch (Exception error)
            {
                (errors ??= new List<Exception>()).Add(error);
            }
            foreach (GhostInstance instance in _instances)
            {
                try
                {
                    instance.Dispose();
                }
                catch (Exception error)
                {
                    (errors ??= new List<Exception>()).Add(error);
                }
            }
            _instances.Clear();
            _pools.Clear();
            // 사본 재질은 그것을 쓰던 인스턴스를 모두 지운 뒤에 지웁니다.
            try
            {
                _transparentMaterials.Release();
            }
            catch (Exception error)
            {
                (errors ??= new List<Exception>()).Add(error);
            }
            if (errors != null) throw new AggregateException("[PlacementGhost] 고스트 자원 정리에 실패했습니다.", errors);
        }

        private void OnDestroy() => Release();

        /// <summary>떠 있는 고스트(이동 드래그면 출발지 고스트까지)를 돌려줍니다. 여러 번 불려도 안전합니다.</summary>
        internal void Hide()
        {
            try
            {
                ReturnToPool(ref _active);
            }
            finally
            {
                ReturnToPool(ref _origin);
            }
        }

        // 그 칸의 고스트를 비우고 풀에 돌려줍니다. 비어 있으면 아무것도 하지 않습니다.
        private void ReturnToPool(ref GhostInstance slot)
        {
            if (slot == null)
                return;

            GhostInstance instance = slot;
            slot = null;
            if (instance.IsAlive)
                _pools[instance.Prefab].Return(instance);
        }

        internal string FindMissingReference()
        {
            return ghostRoot == null ? $"{nameof(PlacementGhost)}.{nameof(ghostRoot)}" : null;
        }

        private GhostInstance Rent(GameObject prefab) => PoolOf(prefab).Get();

        // 그 프리팹의 풀입니다. 처음 부를 때 만듭니다.
        private CustomPool<GhostInstance> PoolOf(GameObject prefab)
        {
            if (!_pools.TryGetValue(prefab, out CustomPool<GhostInstance> pool))
            {
                pool = new CustomPool<GhostInstance>(
                    new PoolContext<GhostInstance>(() => Create(prefab), 0, null, new GhostLifecycle()));
                _pools.Add(prefab, pool);
            }

            return pool;
        }

        private GhostInstance Create(GameObject prefab)
        {
            GameObject instance = Instantiate(prefab, ghostRoot, false);
            instance.name = "PlacementGhost_" + prefab.name;
            instance.transform.localScale = prefab.transform.localScale * _config.GhostScale;
            try
            {
                var ghost = new GhostInstance(prefab, instance, _config.GhostMaterial, _colors, _config.ValidGhostTint, _transparentMaterials);
                _instances.Add(ghost);
                ghost.SetVisible(false);
                return ghost;
            }
            catch
            {
                UnitModelAppearance.DestroyOwned(instance);
                throw;
            }
        }

        /// <summary>
        /// 고스트 인스턴스 하나입니다. 생성 때 재질·색·그림자·충돌을 고스트용으로 바꿔 둡니다.
        /// 원래 재질 묶음(배치·출발지 고스트)과 반투명 사본 묶음(이동 목적지 고스트)을 Renderer마다 들고 <see cref="SetTransparent"/>로 바꿔 끼웁니다. 빌릴 때는 원래 재질입니다.
        /// </summary>
        private sealed class GhostInstance : IDisposable
        {
            private readonly GameObject _gameObject;
            private readonly List<IColorHandle> _scopes = new();
            private readonly List<int> _slotCounts = new();
            // 반투명일 동안 고스트를 둘 레이어입니다(Unity 기본 레이어 TransparentFX).
            // URP 렌더러(PC_Renderer)의 투명 레이어 마스크에 유닛 레이어(Entity)가 빠져 있어, 투명 큐 재질을 Entity에 두면 아예 그려지지 않습니다.
            private const int TransparentLayer = 1;

            private readonly List<Renderer> _renderers = new();
            private readonly List<int> _layers = new();
            private readonly List<Material[]> _opaqueSets = new();
            private readonly List<Material[]> _transparentSets = new();
            // Renderer마다 깊이만 쓰는 복제 Renderer입니다(자식, 반투명일 때만 켬). 만들 수 없는 Renderer는 null이고 그 부위는 안쪽이 비칠 수 있습니다.
            private readonly List<Renderer> _depthShells = new();
            private bool _transparent;
            private Color _tint;
            private readonly Color _defaultTint;

            internal GhostInstance(GameObject prefab, GameObject gameObject, Material ghostMaterial, IColorSystemService colors, Color tint,
                TransparentMaterials transparentMaterials)
            {
                Prefab = prefab;
                _gameObject = gameObject;
                _defaultTint = tint;

                try
                {
                    Renderer[] renderers = gameObject.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        Renderer renderer = renderers[i];
                        if (!UnitModelParts.Is(renderer))
                            continue;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;

                        int slotCount = renderer.sharedMaterials.Length;
                        if (ghostMaterial != null)
                        {
                            var materials = new Material[slotCount];
                            for (int m = 0; m < slotCount; m++)
                                materials[m] = ghostMaterial;
                            renderer.sharedMaterials = materials;
                        }
                        // 두 재질 묶음은 생성 때 한 번만 만든다(이동 드래그 중 새 재질·배열 없음).
                        Material[] opaque = renderer.sharedMaterials;
                        _renderers.Add(renderer);
                        _layers.Add(renderer.gameObject.layer);
                        _opaqueSets.Add(opaque);
                        _transparentSets.Add(transparentMaterials.VariantsOf(opaque));
                        Material[] depth = transparentMaterials.DepthVariantsOf(opaque);
                        _depthShells.Add(depth != null ? CreateDepthShell(renderer, depth) : null);

                        // 색은 Renderer마다 받은 손잡이로만 바꾸고 최종 Release에서 반환한다.
                        // 손잡이는 슬롯별 속성 블록이라 재질을 바꿔 끼워도 색이 남는다.
                        IColorHandle scope = colors.CreateColorHandle(renderer)
                            ?? throw new InvalidOperationException("ColorSystem이 고스트 Renderer의 색 손잡이를 만들지 못했습니다.");
                        _scopes.Add(scope);
                        _slotCounts.Add(slotCount);
                    }

                    // 생성 직후에는 유효 색으로 칠한다(같은 색 판정을 건너뛰도록 처음은 반드시 칠함).
                    ApplyTint(tint);

                    // 고스트가 집기·충돌에 걸리지 않게 한다.
                    Collider[] colliders = gameObject.GetComponentsInChildren<Collider>(true);
                    for (int i = 0; i < colliders.Length; i++)
                        colliders[i].enabled = false;
                    foreach (Canvas canvas in gameObject.GetComponentsInChildren<Canvas>(true)) canvas.gameObject.SetActive(false);
                    foreach (TMPro.TMP_Text label in gameObject.GetComponentsInChildren<TMPro.TMP_Text>(true)) label.gameObject.SetActive(false);
                }
                catch (Exception error)
                {
                    try
                    {
                        Dispose();
                    }
                    catch (Exception cleanup)
                    {
                        throw new AggregateException(error, cleanup);
                    }
                    throw;
                }
            }

            internal void ResetForRent()
            {
                if (_gameObject == null) return;
                _gameObject.transform.localPosition = Vector3.zero;
                _gameObject.transform.localRotation = Quaternion.identity;
                SetTransparent(false);
                SetTint(_defaultTint);
                SetVisible(false);
            }

            /// <summary>
            /// 반투명 사본 재질(true)과 원래 재질(false)을 바꿔 끼웁니다. 바뀔 때만 합니다.
            /// 반투명일 동안은 모델 Renderer를 투명 레이어(<see cref="TransparentLayer"/>)로 옮기고, 원래 재질로 돌아오면 원래 레이어로 되돌립니다.
            /// </summary>
            internal void SetTransparent(bool transparent)
            {
                if (_gameObject == null || _transparent == transparent)
                    return;

                List<Material[]> materials = transparent ? _transparentSets : _opaqueSets;
                for (int i = 0; i < _renderers.Count; i++)
                {
                    Renderer renderer = _renderers[i];
                    if (renderer == null)
                        continue;
                    renderer.sharedMaterials = materials[i];
                    renderer.gameObject.layer = transparent ? TransparentLayer : _layers[i];
                    if (_depthShells[i] != null)
                        _depthShells[i].enabled = transparent;
                }
                _transparent = transparent;
            }

            /// <summary>
            /// 원래 Renderer와 같은 메시·뼈대를 깊이 사본으로 그리는 자식 Renderer를 만들어 꺼 둡니다(반투명일 때만 켬).
            /// 반투명 몸은 깊이를 쓰지 않아 안쪽 면(뒤통수·몸통)이 비쳐 보이므로, 이 복제가 먼저 앞면 깊이를 깔아 앞면만 섞이게 합니다.
            /// SkinnedMeshRenderer·MeshRenderer(+MeshFilter)만 만들고, 그 밖은 null입니다.
            /// </summary>
            private static Renderer CreateDepthShell(Renderer source, Material[] materials)
            {
                var shellObject = new GameObject(source.name + "_GhostDepth") { layer = TransparentLayer };
                shellObject.transform.SetParent(source.transform, false);
                Renderer shell;
                switch (source)
                {
                    case SkinnedMeshRenderer skinned:
                        var copy = shellObject.AddComponent<SkinnedMeshRenderer>();
                        copy.sharedMesh = skinned.sharedMesh;
                        copy.rootBone = skinned.rootBone;
                        copy.bones = skinned.bones;
                        copy.localBounds = skinned.localBounds;
                        copy.quality = skinned.quality;
                        copy.updateWhenOffscreen = skinned.updateWhenOffscreen;
                        Mesh mesh = skinned.sharedMesh;
                        if (mesh != null)
                            for (int i = 0; i < mesh.blendShapeCount; i++)
                                copy.SetBlendShapeWeight(i, skinned.GetBlendShapeWeight(i));
                        shell = copy;
                        break;
                    case MeshRenderer _ when source.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null:
                        shellObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                        shell = shellObject.AddComponent<MeshRenderer>();
                        break;
                    default:
                        UnitModelAppearance.DestroyOwned(shellObject);
                        return null;
                }
                shell.sharedMaterials = materials;
                shell.shadowCastingMode = ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shell.renderingLayerMask = source.renderingLayerMask;
                shell.enabled = false;
                return shell;
            }

            public void Dispose()
            {
                List<Exception> errors = null;
                foreach (IColorHandle scope in _scopes)
                {
                    try
                    {
                        scope.Dispose();
                    }
                    catch (Exception error)
                    {
                        (errors ??= new List<Exception>()).Add(error);
                    }
                }
                _scopes.Clear();
                UnitModelAppearance.DestroyOwned(_gameObject);
                if (errors != null) throw new AggregateException("[PlacementGhost] 고스트 색 자원 반환에 실패했습니다.", errors);
            }

            /// <summary>색이 바뀔 때만 칠합니다.</summary>
            internal void SetTint(Color tint)
            {
                if (_gameObject == null || _tint == tint)
                    return;

                ApplyTint(tint);
            }

            private void ApplyTint(Color tint)
            {
                for (int i = 0; i < _scopes.Count; i++)
                {
                    for (int m = 0; m < _slotCounts[i]; m++)
                        _scopes[i].SetOverrideData(m, MaterialBaseTypeKey.MainColor, tint);
                }
                _tint = tint;
            }

            internal GameObject Prefab { get; }

            internal void SetRotation(Quaternion rotation)
            {
                if (_gameObject != null) _gameObject.transform.rotation = rotation;
            }

            /// <summary>씬과 함께 파괴되지 않았는지입니다.</summary>
            internal bool IsAlive => _gameObject != null;

            internal void SetVisible(bool visible)
            {
                if (_gameObject != null && _gameObject.activeSelf != visible)
                    _gameObject.SetActive(visible);
            }

            internal void SetPosition(Vector3 worldPosition)
            {
                if (_gameObject != null && _gameObject.transform.position != worldPosition)
                    _gameObject.transform.position = worldPosition;
            }
        }

        /// <summary>
        /// 이동 고스트용 반투명 사본 재질을 원본 재질마다 하나 만들어 보관하고 <see cref="Release"/>에서 지웁니다(이동 고스트 설계 D9).
        /// 사본은 알파 섞기·깊이 안 씀·투명 큐로 바꾸고, 외곽선(늘 불투명하게 그려짐)·그림자·깊이 패스를 꺼 잔상처럼 보이게 합니다.
        /// 깊이만 쓰는 사본(<see cref="DepthVariantsOf"/>)도 같이 만들어, 고스트의 깊이 복제 Renderer가 앞면 깊이를 먼저 깔게 합니다(안쪽 면이 비치지 않음).
        /// 원본 재질은 바꾸지 않습니다.
        /// </summary>
        /// <remarks>
        /// 반투명 모드를 모르는 셰이더 재질은 사본 대신 원래 재질을 그대로 씁니다(그 부위만 진하게 남음). 표시만 덜 연해지는 것이라 전투를 멈추지 않고
        /// 셰이더마다 경고를 한 번 남깁니다. 지원하는 셰이더: 반투명 칸 표지가 있는 프로젝트 셰이더(Cartoon 등)·URP Lit/Simple Lit/Unlit·Standard.
        /// </remarks>
        private sealed class TransparentMaterials
        {
            // 프로젝트 셰이더가 반투명 사본을 만들 수 있다고 알리는 SubShader 표지입니다(Cartoon·BaseShader·EntityBaseShader).
            private const string TransparencyTag = "ProjectLMovementTransparency";
            // 사본에서 끄는 패스(LightMode)입니다. 외곽선은 알파 없이 그려지고, 깊이·노멀·그림자·효과 가림 패스는 투명 몸에 맞지 않습니다.
            private static readonly string[] DisabledPasses =
            {
                "ShadowCaster", "DepthOnly", "DepthNormals", "DepthNormalsOnly", "NormalOnly", "ProjectLCartoonOutline", "ProjectLEffectOcclusion",
            };

            private readonly Dictionary<Material, Material> _variants = new();
            // 원본 재질 → 깊이만 쓰는 사본입니다. 반투명 사본보다 먼저 그려 앞면 깊이를 깔아, 몸 안쪽(뒤통수·몸통)이 비쳐 보이지 않게 합니다.
            private readonly Dictionary<Material, Material> _depthVariants = new();
            private readonly HashSet<Shader> _warned = new();

            /// <summary>재질 묶음과 같은 길이의 사본 묶음을 새로 만들어 돌려줍니다. 같은 원본은 같은 사본을 씁니다.</summary>
            internal Material[] VariantsOf(Material[] sources)
            {
                var result = new Material[sources.Length];
                for (int i = 0; i < sources.Length; i++)
                    result[i] = VariantOf(sources[i]);
                return result;
            }

            /// <summary>
            /// 재질 묶음과 같은 길이의 깊이 사본 묶음을 새로 만들어 돌려줍니다. 한 슬롯이라도 반투명 사본을 못 만들면(빈 슬롯 포함) null입니다.
            /// 깊이 사본은 반투명 사본과 같은 셰이더에 색 섞기만 "아무것도 안 그림"(Zero, One)·깊이 씀·투명 큐 바로 앞이라 앞면 깊이만 남깁니다.
            /// </summary>
            internal Material[] DepthVariantsOf(Material[] sources)
            {
                var result = new Material[sources.Length];
                for (int i = 0; i < sources.Length; i++)
                {
                    Material source = sources[i];
                    if (source == null)
                        return null;
                    Material variant = VariantOf(source);
                    if (variant == source)
                        return null;
                    if (!_depthVariants.TryGetValue(source, out Material depth))
                    {
                        depth = CreateDepth(variant);
                        _depthVariants.Add(source, depth);
                    }
                    result[i] = depth;
                }
                return result;
            }

            internal void Release()
            {
                List<Exception> errors = null;
                foreach (KeyValuePair<Material, Material> pair in _variants)
                {
                    if (pair.Value != pair.Key)
                        DestroyCopy(pair.Value, ref errors);
                }
                foreach (Material depth in _depthVariants.Values)
                    DestroyCopy(depth, ref errors);
                _variants.Clear();
                _depthVariants.Clear();
                _warned.Clear();
                if (errors != null) throw new AggregateException("[PlacementGhost] 고스트 반투명 재질 정리에 실패했습니다.", errors);
            }

            private static void DestroyCopy(Material material, ref List<Exception> errors)
            {
                try
                {
                    UnitModelAppearance.DestroyOwned(material);
                }
                catch (Exception error)
                {
                    (errors ??= new List<Exception>()).Add(error);
                }
            }

            // 반투명 사본에서 깊이 사본을 만듭니다. 색은 그대로 두고(Zero, One) 깊이만 쓰며, 같은 투명 패스에서 반투명 사본(큐 3000)보다 먼저 그려집니다(큐 2999).
            private static Material CreateDepth(Material transparent)
            {
                var material = new Material(transparent) { name = transparent.name + "Depth", hideFlags = HideFlags.DontSave };
                SetIfPresent(material, "_SrcBlend", (float)BlendMode.Zero);
                SetIfPresent(material, "_DstBlend", (float)BlendMode.One);
                SetIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.Zero);
                SetIfPresent(material, "_DstBlendAlpha", (float)BlendMode.One);
                SetIfPresent(material, "_ZWrite", 1f);
                material.renderQueue = (int)RenderQueue.Transparent - 1;
                return material;
            }

            private Material VariantOf(Material source)
            {
                if (source == null)
                    return null;
                if (_variants.TryGetValue(source, out Material variant))
                    return variant;

                variant = TryCreate(source);
                if (variant == null)
                {
                    // 모르는 셰이더는 원래 재질을 그대로 쓴다(같은 원본은 다시 시도하지 않음).
                    variant = source;
                    if (_warned.Add(source.shader))
                        Debug.LogWarning($"[PlacementGhost] 이동 고스트를 반투명으로 만들 수 없는 셰이더입니다: {(source.shader != null ? source.shader.name : "없음")}" +
                            $"(재질 {source.name}). 그 부위는 진하게 보입니다(이동 고스트 설계 D9).");
                }
                _variants.Add(source, variant);
                return variant;
            }

            // 지원하는 셰이더면 반투명 사본을 만들고, 아니면 null입니다.
            private static Material TryCreate(Material source)
            {
                Shader shader = source.shader;
                if (shader == null)
                    return null;
                string name = shader.name;
                bool standard = name == "Standard";
                bool urp = name == "Universal Render Pipeline/Lit" || name == "Universal Render Pipeline/Simple Lit" ||
                    name == "Universal Render Pipeline/Unlit";
                bool custom = string.Equals(source.GetTag(TransparencyTag, false, string.Empty), "True", StringComparison.OrdinalIgnoreCase) &&
                    (source.HasProperty("_BaseColor") || source.HasProperty("_Color")) &&
                    source.HasProperty("_SrcBlend") && source.HasProperty("_DstBlend") &&
                    source.HasProperty("_SrcBlendAlpha") && source.HasProperty("_DstBlendAlpha") && source.HasProperty("_ZWrite");
                if (!standard && !urp && !custom)
                    return null;

                var material = new Material(source) { name = source.name + "_MovementGhost", hideFlags = HideFlags.DontSave };
                material.SetOverrideTag("RenderType", "Transparent");
                SetIfPresent(material, "_Surface", 1f);
                SetIfPresent(material, "_Mode", 2f);
                SetIfPresent(material, "_Blend", 0f);
                SetIfPresent(material, "_AlphaClip", 0f);
                SetIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetIfPresent(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                SetIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.One);
                SetIfPresent(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                SetIfPresent(material, "_ZWrite", 0f);
                SetIfPresent(material, "_BlendModePreserveSpecular", 0f);
                // 외곽선 패스를 끄지 못하는 경로가 있어도 폭 0이면 외곽선 조각을 버린다(Cartoon 외곽선 셰이더).
                SetIfPresent(material, "_OutlineWidth", 0f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.DisableKeyword("_ALPHAMODULATE_ON");
                if (standard) material.EnableKeyword("_ALPHABLEND_ON");
                else if (urp) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                foreach (string pass in DisabledPasses)
                    material.SetShaderPassEnabled(pass, false);
                material.renderQueue = (int)RenderQueue.Transparent;
                return material;
            }

            private static void SetIfPresent(Material material, string name, float value)
            {
                if (material.HasProperty(name)) material.SetFloat(name, value);
            }
        }

        private sealed class GhostLifecycle : IPoolLifecycle<GhostInstance>
        {
            public void OnGet(GhostInstance item)
            {
                item.ResetForRent();
            }

            public void OnBeforeReturn(GhostInstance item)
            {
                item.SetVisible(false);
            }

            public void OnReturn(GhostInstance item)
            {
            }
        }
    }
}
