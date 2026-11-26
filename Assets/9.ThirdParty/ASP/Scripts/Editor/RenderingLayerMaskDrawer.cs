using UnityEditor;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace ASP.Scripts.Editor
{
    [CustomPropertyDrawer(typeof(RenderingLayerMaskAttribute))]
    public class RenderingLayerMaskDrawer : PropertyDrawer
    {
        public static string[] GetRenderingLayerMaskNames(RenderPipelineAsset renderPipelineAsset)
        {
#if UNITY_6000_0_OR_NEWER
            return UnityEngine.RenderingLayerMask.GetDefinedRenderingLayerNames();
#else
            return renderPipelineAsset != null ? renderPipelineAsset.renderingLayerMaskNames : new string[0];
#endif
        }

        public static string[] EnsureNamesCoverMask(string[] names, uint mask)
        {
            var requiredCount = 0;
            for (var bit = 31; bit >= 0; --bit)
            {
                if ((mask & (1u << bit)) == 0)
                    continue;

                requiredCount = bit + 1;
                break;
            }

            names ??= new string[0];
            if (requiredCount <= names.Length)
                return names;

            var expandedNames = new string[requiredCount];
            for (var i = 0; i < requiredCount; ++i)
                expandedNames[i] = i < names.Length ? names[i] : $"Unused Layer {i}";
            return expandedNames;
        }

        public static string FormatMask(string[] names, uint mask)
        {
            if (mask == 0)
                return "Nothing";

            names = EnsureNamesCoverMask(names, mask);
            var selectedNames = new List<string>(names.Length);
            for (var bit = 0; bit < 32; ++bit)
            {
                if ((mask & (1u << bit)) != 0)
                    selectedNames.Add(bit < names.Length ? names[bit] : $"Unused Layer {bit}");
            }

            return string.Join(", ", selectedNames);
        }

        public static void DrawRenderingLayerMask(SerializedProperty property)
        {
            int renderingLayer = property.intValue;
            RenderPipelineAsset renderPipelineAsset = null;
#if UNITY_6000_0_OR_NEWER
            if (GraphicsSettings.defaultRenderPipeline != null)
            {
                renderPipelineAsset = GraphicsSettings.defaultRenderPipeline;
            }
#else
            if (GraphicsSettings.renderPipelineAsset != null)
            {
                renderPipelineAsset = GraphicsSettings.renderPipelineAsset;
            }
#endif
            else if (QualitySettings.renderPipeline != null)
            {
                renderPipelineAsset = QualitySettings.renderPipeline;
            }
            else
            {
                return;
            }

            string[] renderingLayerMaskNames = GetRenderingLayerMaskNames(renderPipelineAsset);
            var definedNameCount = renderingLayerMaskNames.Length;
            renderingLayerMaskNames = EnsureNamesCoverMask(renderingLayerMaskNames,
                unchecked((uint)renderingLayer));
            if (renderingLayerMaskNames.Length > definedNameCount)
            {
                EditorGUILayout.HelpBox(
                    $"One or more of the Rendering Layers is not defined in the Universal Global Settings asset.",
                    MessageType.Warning);
            }

            EditorGUI.BeginChangeCheck();
            renderingLayer = EditorGUILayout.MaskField("RenderingLayerMask", renderingLayer, renderingLayerMaskNames);
            if (EditorGUI.EndChangeCheck())
            {
#if UNITY_2022_1_OR_NEWER
                property.uintValue = (uint)renderingLayer;
#else
            property.intValue = (int)renderingLayer;
#endif
            }
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
      
            DrawRenderingLayerMask(property);
        }
    }
}
