#if UNITY_6000_0_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ASP
{
    public partial class ASPBlitRendererFeature
    {
        public partial class FullScreenRenderPass
        {
            private class CopyPassData
            {
                public TextureHandle Source;
            }

            private class BlitPassData
            {
                public TextureHandle Source;
                public Material Material;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_material == null)
                    return;

                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid())
                    return;

                var source = TextureHandle.nullHandle;
                if (_copyActiveColor)
                    source = RecordColorCopy(renderGraph, resources.activeColorTexture);

                var writesGlobalTexture = !string.IsNullOrEmpty(_outputTextureName);
                var destination = writesGlobalTexture
                    ? CreateOutputTexture(renderGraph, resources.activeColorTexture)
                    : resources.activeColorTexture;

                using var builder = renderGraph.AddRasterRenderPass<BlitPassData>(passName, out var passData,
                    profilingSampler);
                passData.Source = source;
                passData.Material = _material;

                if (source.IsValid())
                    builder.UseTexture(source, AccessFlags.Read);

                // Custom materials can consume URP or ASP globals that cannot be inferred from Material state.
                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(destination, 0,
                    writesGlobalTexture ? AccessFlags.WriteAll : AccessFlags.Write);

                if (_bindDepthStencilAttachment && !_useHalfScale && resources.activeDepthTexture.IsValid())
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);

                if (writesGlobalTexture)
                {
                    builder.AllowPassCulling(false);
                    builder.SetGlobalTextureAfterPass(destination, Shader.PropertyToID(_outputTextureName));
                }

                builder.SetRenderFunc(static (BlitPassData data, RasterGraphContext context) =>
                {
                    data.Material.SetVector(ASPShaderIDs.BlitScaleBias, new Vector4(1, 1, 0, 0));
                    if (data.Source.IsValid())
                    {
                        data.Material.SetTexture(ASPShaderIDs.BaseMap, data.Source);
                        data.Material.SetTexture(ASPShaderIDs.BlitTexture, data.Source);
                    }

                    ASPRenderUtil.DrawFullScreen(context.cmd, data.Material, 0);
                });
            }

            private TextureHandle RecordColorCopy(RenderGraph renderGraph, TextureHandle activeColor)
            {
                var descriptor = renderGraph.GetTextureDesc(activeColor);
                descriptor.name = "_ASPBlitColorCopy";
                descriptor.clearBuffer = false;
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.depthBufferBits = DepthBits.None;
                var copy = renderGraph.CreateTexture(descriptor);

                using var builder = renderGraph.AddRasterRenderPass<CopyPassData>("ASP Blit Color Copy",
                    out var passData, profilingSampler);
                passData.Source = activeColor;
                builder.UseTexture(activeColor, AccessFlags.Read);
                builder.SetRenderAttachment(copy, 0, AccessFlags.WriteAll);
                builder.SetRenderFunc(static (CopyPassData data, RasterGraphContext context) =>
                {
                    Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1, 1, 0, 0), 0, false);
                });

                return copy;
            }

            private TextureHandle CreateOutputTexture(RenderGraph renderGraph, TextureHandle activeColor)
            {
                var descriptor = renderGraph.GetTextureDesc(activeColor);
                descriptor.name = _outputTextureName;
                descriptor.clearBuffer = true;
                descriptor.clearColor = Color.white;
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.depthBufferBits = DepthBits.None;
                if (_useHalfScale)
                {
                    descriptor.width = Mathf.Max(1, descriptor.width / 2);
                    descriptor.height = Mathf.Max(1, descriptor.height / 2);
                }

                return renderGraph.CreateTexture(descriptor);
            }
        }
    }
}
#endif
