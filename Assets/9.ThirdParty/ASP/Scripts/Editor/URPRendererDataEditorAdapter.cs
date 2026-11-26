using System.Collections.Generic;
using UnityEditor;
using UnityEngine.Rendering.Universal;

namespace ASP.Scripts.Editor
{
    internal static class URPRendererDataEditorAdapter
    {
        private const string RendererDataListProperty = "m_RendererDataList";
        private const string DefaultRendererIndexProperty = "m_DefaultRendererIndex";

        public static ScriptableRendererData GetDefaultRendererData(UniversalRenderPipelineAsset asset)
        {
            if (asset == null)
                return null;

            var serializedAsset = new SerializedObject(asset);
            var rendererDataList = serializedAsset.FindProperty(RendererDataListProperty);
            if (rendererDataList == null || !rendererDataList.isArray || rendererDataList.arraySize == 0)
                return null;

            var defaultIndexProperty = serializedAsset.FindProperty(DefaultRendererIndexProperty);
            var defaultIndex = defaultIndexProperty != null ? defaultIndexProperty.intValue : 0;
            if (defaultIndex < 0 || defaultIndex >= rendererDataList.arraySize)
                defaultIndex = 0;

            return rendererDataList.GetArrayElementAtIndex(defaultIndex).objectReferenceValue as
                ScriptableRendererData;
        }

        public static List<ScriptableRendererFeature> GetDefaultRendererFeatures(UniversalRenderPipelineAsset asset)
        {
            var rendererData = GetDefaultRendererData(asset);
            return rendererData != null
                ? new List<ScriptableRendererFeature>(rendererData.rendererFeatures)
                : new List<ScriptableRendererFeature>();
        }
    }
}
