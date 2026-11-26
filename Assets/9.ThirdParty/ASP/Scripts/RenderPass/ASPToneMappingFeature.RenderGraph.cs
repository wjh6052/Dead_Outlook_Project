#if UNITY_6000_0_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

namespace ASP
{
    public partial class ASPToneMappingFeature
    {
        public partial class ASPToneMappingPass
        {
            private class ToneMapPassData
            {
                public TextureHandle Source;
                public Material Material;
                public int LutHeight;
                public int LutWidth;
                public int ToneMapPassIndex;
                public float ToneMapLowerBound;
                public float Exposure;
                public bool IgnoreCharacterPixels;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_toneMapMaterial == null)
                    return;

                if (_toneMapComponent == null || !_toneMapComponent.IsActive())
                    return;

                var postProcessingData = frameData.Get<UniversalPostProcessingData>();
                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                    return;
                bool ignoreCharacterPixels = _toneMapComponent.IgnoreCharacterPixels.value;
                if (ignoreCharacterPixels && !resourceData.cameraDepthTexture.IsValid())
                    return;

                var source = resourceData.activeColorTexture;
                var destinationDescriptor = renderGraph.GetTextureDesc(source);
                destinationDescriptor.name = "_ASPToneMapColor";
                destinationDescriptor.msaaSamples = MSAASamples.None;
                destinationDescriptor.depthBufferBits = DepthBits.None;
                destinationDescriptor.clearBuffer = false;
                var destination = renderGraph.CreateTexture(destinationDescriptor);

                using (var builder = renderGraph.AddRasterRenderPass<ToneMapPassData>(
                           "ASP ToneMap Pass Apply", out var passData, profilingSampler))
                {
                    passData.Source = source;
                    passData.Material = _toneMapMaterial;
                    passData.LutHeight = postProcessingData.lutSize;
                    passData.LutWidth = postProcessingData.lutSize * postProcessingData.lutSize;
                    passData.ToneMapPassIndex = (int)_toneMapComponent.ToneMapType.value;
                    passData.ToneMapLowerBound = _toneMapComponent.CharacterPixelsToneMapStrength.value;
                    passData.Exposure = _toneMapComponent.Exposure.value;
                    passData.IgnoreCharacterPixels = ignoreCharacterPixels;

                    builder.UseTexture(passData.Source, AccessFlags.Read);
                    if (passData.IgnoreCharacterPixels)
                    {
                        builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                        builder.UseGlobalTexture(ASPShaderIDs.ASPMaterialTexture, AccessFlags.Read);
                        builder.UseGlobalTexture(ASPShaderIDs.ASPMaterialDepthTexture, AccessFlags.Read);
                    }
                    builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);

                    builder.SetRenderFunc(static (ToneMapPassData data, RasterGraphContext rgContext) =>
                    {
                        data.Material.SetVector(ASPShaderIDs.BlitScaleBias, Vector2.one);
                        data.Material.SetTexture(ASPShaderIDs.BaseMap, data.Source);
                        SetToneMapParams(data.Material, data.LutWidth, data.LutHeight, data.ToneMapLowerBound,
                            data.Exposure, data.IgnoreCharacterPixels);
                        ASPRenderUtil.DrawFullScreen(rgContext.cmd, data.Material, data.ToneMapPassIndex);
                    });
                }

                resourceData.cameraColor = destination;
            }
        }
    }
}
#endif
