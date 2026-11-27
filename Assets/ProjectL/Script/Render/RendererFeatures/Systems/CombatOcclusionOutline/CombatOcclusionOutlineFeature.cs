using ProjectL.Render.Shader.PostProcessing;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace ProjectL.Render.RendererFeatures.Systems.CombatOcclusionOutline
{
    [DisallowMultipleRendererFeature("Combat Occlusion Outline")]
    public sealed class CombatOcclusionOutlineFeature : ScriptableRendererFeature
    {
        private static readonly int BaseOutlineColorId = UnityEngine.Shader.PropertyToID("_OutlineColor");
        private static readonly int EnemyOutlineColorId = UnityEngine.Shader.PropertyToID("_EnemyOutlineColor");

        [SerializeField] private UnityEngine.Shader outlineShader;
        [SerializeField] private Material enemyOutlineStyle;
        [SerializeField] private uint chainRenderingLayers;
        [SerializeField] private uint enemyRenderingLayers;
        [SerializeField] private uint pillarRenderingLayers;

        private Material _material;
        private OutlinePass _pass;

        public override void Create()
        {
            CoreUtils.Destroy(_material);
            _material = outlineShader != null ? CoreUtils.CreateEngineMaterial(outlineShader) : null;
            if (_material != null && enemyOutlineStyle != null && enemyOutlineStyle.HasProperty(BaseOutlineColorId))
                _material.SetColor(EnemyOutlineColorId, enemyOutlineStyle.GetColor(BaseOutlineColorId));

            _pass = _material != null
                ? new OutlinePass(_material, chainRenderingLayers, enemyRenderingLayers, pillarRenderingLayers)
                : null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
            if (_pass != null && renderingData.cameraData.renderType == CameraRenderType.Base &&
                camera != null && camera.cameraType == CameraType.Game && RenderFeatureCameraFilter.ShouldRender(camera))
            {
                renderer.EnqueuePass(_pass);
            }
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
            _pass = null;
        }

        private sealed class OutlinePass : ScriptableRenderPass
        {
            private static readonly ShaderTagId DepthOnly = new("DepthOnly");
            private static readonly int SceneDepthId = UnityEngine.Shader.PropertyToID("_CombatOutlineSceneDepth");
            private static readonly int ChainMaskId = UnityEngine.Shader.PropertyToID("_CombatOutlineChainMask");
            private static readonly int EnemyDepthId = UnityEngine.Shader.PropertyToID("_CombatOutlineEnemyDepth");
            private static readonly int PillarDepthId = UnityEngine.Shader.PropertyToID("_CombatOutlinePillarDepth");

            private readonly Material _material;
            private readonly MaterialPropertyBlock _properties = new();
            private readonly uint _chainRenderingLayers;
            private readonly uint _enemyRenderingLayers;
            private readonly uint _pillarRenderingLayers;

            internal OutlinePass(Material material, uint chainRenderingLayers, uint enemyRenderingLayers, uint pillarRenderingLayers)
            {
                _material = material;
                _chainRenderingLayers = chainRenderingLayers;
                _enemyRenderingLayers = enemyRenderingLayers;
                _pillarRenderingLayers = pillarRenderingLayers;
                renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.AfterRenderingTransparents + 3);
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                TextureHandle color = resources.activeColorTexture;
                TextureHandle activeDepth = resources.activeDepthTexture;
                if (resources.isActiveTargetBackBuffer || !color.IsValid() || !activeDepth.IsValid())
                    return;

                MSAASamples depthSamples = graph.GetTextureDesc(activeDepth).msaaSamples;
                TextureHandle sceneDepth = depthSamples == MSAASamples.None ? activeDepth : resources.cameraDepthTexture;
                if (!sceneDepth.IsValid())
                    return;

                TextureDesc descriptor = graph.GetTextureDesc(color);
                descriptor.depthBufferBits = DepthBits.Depth32;
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.bindTextureMS = false;
                descriptor.enableRandomWrite = false;
                descriptor.useMipMap = false;
                descriptor.autoGenerateMips = false;
                descriptor.memoryless = RenderTextureMemoryless.None;
                descriptor.clearBuffer = true;
                descriptor.filterMode = FilterMode.Point;

                UniversalRenderingData rendering = frameData.Get<UniversalRenderingData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(DepthOnly, rendering,
                    camera, frameData.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
                drawing.perObjectData = PerObjectData.None;

                TextureHandle chainMask = DrawChainMask(graph, descriptor, activeDepth, depthSamples, rendering.cullResults, camera.camera);
                TextureHandle enemyDepth = DrawDepth(graph, rendering.cullResults, drawing, descriptor, _enemyRenderingLayers, "Enemy Outline Depth");
                TextureHandle pillarDepth = DrawDepth(graph, rendering.cullResults, drawing, descriptor, _pillarRenderingLayers, "Pillar Outline Depth");

                using (var builder = graph.AddRasterRenderPass<OutlineData>("Combat Occlusion Outline", out var data))
                {
                    data.SceneDepth = sceneDepth;
                    data.ChainMask = chainMask;
                    data.EnemyDepth = enemyDepth;
                    data.PillarDepth = pillarDepth;
                    data.Material = _material;
                    data.Properties = _properties;
                    builder.UseTexture(sceneDepth, AccessFlags.Read);
                    builder.UseTexture(chainMask, AccessFlags.Read);
                    builder.UseTexture(enemyDepth, AccessFlags.Read);
                    builder.UseTexture(pillarDepth, AccessFlags.Read);
                    builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (OutlineData pass, RasterGraphContext context) =>
                    {
                        pass.Properties.SetTexture(SceneDepthId, pass.SceneDepth);
                        pass.Properties.SetTexture(ChainMaskId, pass.ChainMask);
                        pass.Properties.SetTexture(EnemyDepthId, pass.EnemyDepth);
                        pass.Properties.SetTexture(PillarDepthId, pass.PillarDepth);
                        context.cmd.DrawProcedural(Matrix4x4.identity, pass.Material, 0, MeshTopology.Triangles, 3, 1, pass.Properties);
                    });
                }
            }

            private TextureHandle DrawChainMask(RenderGraph graph, TextureDesc descriptor, TextureHandle activeDepth,
                MSAASamples depthSamples, CullingResults culling, Camera camera)
            {
                const string passName = "Occluded Lava Chain Mask";
                descriptor.name = passName;
                descriptor.colorFormat = GraphicsFormat.R16_SFloat;
                descriptor.msaaSamples = depthSamples;
                // 원본 DepthOnly 패스가 출력하는 0~1 깊이와 배경을 구별한다.
                descriptor.clearColor = new Color(-1f, 0f, 0f, 0f);
                TextureHandle mask = graph.CreateTexture(descriptor);

                var listDescriptor = new RendererListDesc(DepthOnly, culling, camera)
                {
                    renderQueueRange = RenderQueueRange.opaque,
                    renderingLayerMask = _chainRenderingLayers,
                    sortingCriteria = SortingCriteria.CommonOpaque,
                    stateBlock = new RenderStateBlock(RenderStateMask.Depth)
                    {
                        depthState = new DepthState(false, CompareFunction.Greater)
                    }
                };
                RendererListHandle list = graph.CreateRendererList(listDescriptor);
                using (var builder = graph.AddRasterRenderPass<DepthData>(passName, out var data))
                {
                    data.Renderers = list;
                    builder.UseRendererList(list);
                    builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(activeDepth, AccessFlags.Read);
                    builder.SetRenderFunc(static (DepthData pass, RasterGraphContext context) =>
                        context.cmd.DrawRendererList(pass.Renderers));
                }
                return mask;
            }

            private static TextureHandle DrawDepth(RenderGraph graph, CullingResults culling, DrawingSettings drawing,
                TextureDesc descriptor, uint renderingLayers, string passName)
            {
                descriptor.name = passName;
                TextureHandle depth = graph.CreateTexture(descriptor);
                var filtering = new FilteringSettings(RenderQueueRange.opaque, renderingLayerMask: renderingLayers);
                var parameters = new RendererListParams(culling, drawing, filtering);
                RendererListHandle list = graph.CreateRendererList(parameters);

                using (var builder = graph.AddRasterRenderPass<DepthData>(passName, out var data))
                {
                    data.Renderers = list;
                    builder.UseRendererList(list);
                    builder.SetRenderAttachmentDepth(depth, AccessFlags.Write);
                    builder.SetRenderFunc(static (DepthData pass, RasterGraphContext context) =>
                        context.cmd.DrawRendererList(pass.Renderers));
                }
                return depth;
            }

            private sealed class DepthData
            {
                public RendererListHandle Renderers;
            }

            private sealed class OutlineData
            {
                public TextureHandle SceneDepth;
                public TextureHandle ChainMask;
                public TextureHandle EnemyDepth;
                public TextureHandle PillarDepth;
                public Material Material;
                public MaterialPropertyBlock Properties;
            }
        }
    }
}
