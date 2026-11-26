#if UNITY_6000_0_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

namespace ASP
{
    public partial class ASPDepthOffsetShadowFeature
    {
        public partial class ASPDepthOffsetShadowPass
        {
            private class DepthOffsetShadowPassData
            {
                public TextureHandle DestinationDepth;
                public RendererListHandle RendererListHandle;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                using (var builder =
                    renderGraph.AddRasterRenderPass<DepthOffsetShadowPassData>(passName, out var passData,
                        profilingSampler))
                {
                    UniversalRenderingData universalRenderingData = frameData.Get<UniversalRenderingData>();
                    UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                    UniversalLightData lightData = frameData.Get<UniversalLightData>();
                    var sortFlags = SortingCriteria.CommonOpaque;
                    DrawingSettings drawSettings =
                        RenderingUtils.CreateDrawingSettings(_shaderTagId, universalRenderingData, cameraData, lightData, sortFlags);

                    var param =
                        new RendererListParams(universalRenderingData.cullResults, drawSettings, _filteringSettings);
                    passData.RendererListHandle = renderGraph.CreateRendererList(param);

                    RenderTextureDescriptor desc = new RenderTextureDescriptor(
                        cameraData.cameraTargetDescriptor.width,
                        cameraData.cameraTargetDescriptor.height);
                    desc.colorFormat = RenderTextureFormat.Depth;
                    desc.depthBufferBits = cameraData.cameraTargetDescriptor.depthBufferBits;
                    TextureHandle destinationDepth =
                        UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_ASPDepthOffsetShadowTexture", false);
                    passData.DestinationDepth = destinationDepth;

                    builder.UseRendererList(passData.RendererListHandle);
                    builder.SetRenderAttachmentDepth(passData.DestinationDepth, AccessFlags.WriteAll);
                    builder.AllowPassCulling(true);

                    builder.SetRenderFunc(static (DepthOffsetShadowPassData data, RasterGraphContext context) =>
                    {
                        context.cmd.ClearRenderTarget(RTClearFlags.Depth, Color.clear, 1, 0);
                        context.cmd.DrawRendererList(data.RendererListHandle);
                    });
                    builder.SetGlobalTextureAfterPass(destinationDepth, ASPShaderIDs.ASPDepthOffsetShadowTexture);
                }
            }
        }
    }
}
#endif
