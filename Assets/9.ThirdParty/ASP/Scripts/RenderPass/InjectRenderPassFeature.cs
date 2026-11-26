using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;
#if UNITY_6000_0_OR_NEWER
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.RenderGraphModule;
#endif

namespace ASP
{
    public class InjectRenderPassFeature : ScriptableRendererFeature
    {
        [FormerlySerializedAs("mask")]
        [FormerlySerializedAs("m_mask")]
        public LayerMask Mask;

        // [RenderingLayerMask]
        private int _renderingLayerMask;
        public RenderPassEvent Event;
        public RenderQueueRange Range = RenderQueueRange.opaque;
        public string InjectPassLightModeTag = "MyCustomLightModeTag";
        private InjectCustomPass _injectPass;

        public override void Create()
        {
            _injectPass = new InjectCustomPass(name, InjectPassLightModeTag, Event, Range, (uint)_renderingLayerMask,
                Mask, StencilState.defaultValue, 0);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            renderer.EnqueuePass(_injectPass);
        }

        public class InjectCustomPass : ScriptableRenderPass
        {
            private FilteringSettings _filteringSettings;
            private RenderStateBlock _renderStateBlock;
            private ShaderTagId _shaderTagId;

            public InjectCustomPass(string profilerTag, string shaderTagId, RenderPassEvent evt,
                RenderQueueRange renderQueueRange, uint renderingLayerMask, LayerMask layerMask,
                StencilState stencilState, int stencilReference)
            {
                profilingSampler = new ProfilingSampler(profilerTag);
                renderPassEvent = evt;
                _filteringSettings = new FilteringSettings(renderQueueRange);
                _filteringSettings.layerMask = layerMask.value;
                //_filteringSettings.renderingLayerMask = renderingLayerMask;
                _renderStateBlock = new RenderStateBlock(RenderStateMask.Nothing);
                _shaderTagId = new ShaderTagId(shaderTagId);
            }

#if !UNITY_6000_5_OR_NEWER
#if UNITY_6000_0_OR_NEWER
            [Obsolete("Compatible Mode only", false)]
#endif
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                CommandBuffer cmd = CommandBufferPool.Get();

                using (new ProfilingScope(cmd, profilingSampler))
                {
                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();

                    var sortFlags = SortingCriteria.CommonOpaque;
                    var sortingSettings = new SortingSettings(renderingData.cameraData.camera);
                    sortingSettings.criteria = sortFlags;
                    var drawSettings = new DrawingSettings(_shaderTagId, sortingSettings);
                    drawSettings.perObjectData = PerObjectData.None;

                    context.DrawRenderers(renderingData.cullResults, ref drawSettings,
                        ref _filteringSettings, ref _renderStateBlock);
                }

                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
                CommandBufferPool.Release(cmd);
            }
#endif

#if UNITY_6000_0_OR_NEWER
            private class InjectPassData
            {
                public RendererListHandle RendererList;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var renderingData = frameData.Get<UniversalRenderingData>();
                var cameraData = frameData.Get<UniversalCameraData>();

                var rendererListDescriptor = new RendererListDesc(_shaderTagId, renderingData.cullResults,
                    cameraData.camera)
                {
                    rendererConfiguration = PerObjectData.None,
                    renderQueueRange = _filteringSettings.renderQueueRange,
                    sortingCriteria = _filteringSettings.renderQueueRange == RenderQueueRange.transparent
                        ? SortingCriteria.CommonTransparent
                        : cameraData.defaultOpaqueSortFlags,
                    layerMask = _filteringSettings.layerMask,
                    renderingLayerMask = _filteringSettings.renderingLayerMask,
                    stateBlock = _renderStateBlock
                };

                using var builder = renderGraph.AddRasterRenderPass<InjectPassData>(passName, out var passData,
                    profilingSampler);
                passData.RendererList = renderGraph.CreateRendererList(rendererListDescriptor);
                builder.UseRendererList(passData.RendererList);
                builder.UseAllGlobalTextures(true);

                if (resources.activeColorTexture.IsValid())
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                if (resources.activeDepthTexture.IsValid())
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);

                builder.SetRenderFunc(static (InjectPassData data, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(data.RendererList);
                });
            }
#endif
        }
    }
}
