using UnityEditor;
using UnityEngine;

// NoiseWave 인스펙터 — 프리팹 · 씬 뷰에서 파동 1회 재생 버튼 제공
[CustomEditor(typeof(NoiseWave))]
public class NoiseWaveEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        NoiseWave wave = (NoiseWave)target;
        bool canPreview = !Application.isPlaying && wave.gameObject.scene.IsValid();

        using (new EditorGUI.DisabledScope(!canPreview))
        {
            if (GUILayout.Button("파동 재생", GUILayout.Height(30)))
                wave.PlayEditorPreviewOnce();
        }
    }
}
