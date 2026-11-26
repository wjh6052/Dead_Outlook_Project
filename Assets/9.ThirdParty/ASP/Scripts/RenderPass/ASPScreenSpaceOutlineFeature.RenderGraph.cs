#if UNITY_6000_0_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

namespace ASP
{
    public partial class ASPScreenSpaceOutlineFeature
    {
        public partial class ASPScreenSpaceOutlinePass
        {
            private class OutlinePassData
            {
                public Material Material;
                public bool EnableDebugMode;
                public Color DebugBackground;
                public float DebugEdgeType;
                public float OutlineWidth;
                public float MaterialThreshold;
                public float LumaThreshold;
                public float DepthThreshold;
                public float NormalsThreshold;
                public bool EnableMaterialEdge;
                public bool EnableAlbedoEdge;
                public bool EnableNormalsEdge;
                public bool EnableDepthEdge;
                public bool EnableSceneObjectOutline;
                public bool EnableDistanceFalloff;
                public Vector2 DistanceFalloffStartEnd;
                public Color OutlineColor;
            }

            private static void SetupOutlinePass(OutlinePassData data)
            {
                SetKeyword(data.Material, "_IS_DEBUG_MODE", data.EnableDebugMode);
                data.Material.SetColor(ASPShaderIDs.DebugBackgroundColor, data.DebugBackground);
                data.Material.SetFloat(ASPShaderIDs.DebugEdgeType, data.DebugEdgeType);
                data.Material.SetFloat(ASPShaderIDs.OutlineWidth, data.OutlineWidth);
                data.Material.SetFloat(ASPShaderIDs.MaterialThreshold, data.MaterialThreshold);
                data.Material.SetFloat(ASPShaderIDs.LumaThreshold, data.LumaThreshold);
                data.Material.SetFloat(ASPShaderIDs.DepthThreshold, data.DepthThreshold);
                data.Material.SetFloat(ASPShaderIDs.NormalsThreshold, data.NormalsThreshold);
                CoreUtils.SetKeyword(data.Material, "MATERIAL_EDGE", data.EnableMaterialEdge);
                CoreUtils.SetKeyword(data.Material, "LUMA_EDGE", data.EnableAlbedoEdge);
                CoreUtils.SetKeyword(data.Material, "NORMAL_EDGE", data.EnableNormalsEdge);
                CoreUtils.SetKeyword(data.Material, "DEPTH_EDGE", data.EnableDepthEdge);
                CoreUtils.SetKeyword(data.Material, "SCENE_OBJECT_OUTLINE", data.EnableSceneObjectOutline);
                data.Material.SetFloat(ASPShaderIDs.EnableDistanceFalloff, data.EnableDistanceFalloff ? 1.0f : 0);
                data.Material.SetVector(ASPShaderIDs.DistanceFalloffStartEnd, data.DistanceFalloffStartEnd);
                data.Material.SetColor(ASPShaderIDs.OutlineColor, data.OutlineColor);
                data.Material.SetVector(ASPShaderIDs.BlitScaleBias, Vector2.one);
            }

            private static void PopulateOutlinePassData(OutlinePassData passData,
                ASP.ASPSreenSpaceOutline outlineSetting)
            {
                passData.EnableDebugMode = outlineSetting.EnableDebugMode.value;
                passData.DebugBackground = outlineSetting.DebugBackground.value;
                passData.DebugEdgeType = (int)outlineSetting.ScreenSpaceOutlineDebugMode.value;
                passData.OutlineWidth = outlineSetting.OutlineWidth.value;
                passData.MaterialThreshold = outlineSetting.MaterialEdgeThreshold.value;
                passData.LumaThreshold = outlineSetting.AlbedoEdgeThreshold.value;
                passData.DepthThreshold = outlineSetting.DepthEdgeThreshold.value;
                passData.NormalsThreshold = outlineSetting.NormalsEdgeThreshold.value;
                passData.EnableMaterialEdge = outlineSetting.EnableMaterialEdge.value;
                passData.EnableAlbedoEdge = outlineSetting.EnableAlbedoEdge.value;
                passData.EnableNormalsEdge = UsesNormals(outlineSetting);
                passData.EnableDepthEdge = outlineSetting.EnableDepthEdge.value;
                passData.EnableSceneObjectOutline = UsesSceneObjectOutline(outlineSetting);
                passData.EnableDistanceFalloff = outlineSetting.EnableDistanceFalloff.value;
                passData.DistanceFalloffStartEnd = outlineSetting.DistanceFalloffStartEnd.value;
                passData.OutlineColor = outlineSetting.OutlineColor.value;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_outlineEffectMaterial == null)
                    return;
                if (_screenSpaceOutlineSetting == null)
                    return;
                if (!_screenSpaceOutlineSetting.IsActive())
                    return;

                bool requiresNormals = UsesNormals(_screenSpaceOutlineSetting);
                var resourceData = frameData.Get<UniversalResourceData>();
                if (!resourceData.cameraDepthTexture.IsValid())
                    return;
                if (requiresNormals && !resourceData.cameraNormalsTexture.IsValid())
                    return;

                using (var builder =
                    renderGraph.AddRasterRenderPass<OutlinePassData>("ASP Screen Space Outline Overlay Pass",
                        out var passData, profilingSampler))
                {
                    passData.Material = _outlineEffectMaterial;
                    PopulateOutlinePassData(passData, _screenSpaceOutlineSetting);

                    builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                    if (requiresNormals)
                        builder.UseTexture(resourceData.cameraNormalsTexture, AccessFlags.Read);
                    builder.UseGlobalTexture(ASPShaderIDs.ASPMaterialTexture, AccessFlags.Read);
                    builder.UseGlobalTexture(ASPShaderIDs.ASPMaterialDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (OutlinePassData data, RasterGraphContext rgContext) =>
                    {
                        SetupOutlinePass(data);
                        ASPRenderUtil.DrawFullScreen(rgContext.cmd, data.Material, 0);
                    });
                }
            }
        }
    }
}
#endif
