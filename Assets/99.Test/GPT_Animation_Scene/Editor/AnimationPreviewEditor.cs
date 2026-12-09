using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AnimationPreview))]
public class AnimationPreviewEditor : Editor
{
    private Animator Mannequin; // 클립을 적용할 마네킹
    private SerializedObject Body; // 메시 변경과 실행 취소를 처리할 렌더러
    private SerializedProperty MeshSlot; // 렌더러가 실제로 사용하는 메시
    private SerializedProperty ClipSlot; // 미리보기 클립
    private AnimationModeDriver Driver; // 이 인스펙터가 시작한 미리보기
    private AnimationClip CurrentClip; // 마지막으로 표시한 클립
    private int Frame; // 현재 미리보기 프레임

    private void OnEnable()
    {
        var preview = (AnimationPreview)target;
        Mannequin = preview.GetComponentInChildren<Animator>(true);
        var renderer = preview.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (renderer != null)
        {
            Body = new SerializedObject(renderer);
            MeshSlot = Body.FindProperty("m_Mesh");
        }
        ClipSlot = serializedObject.FindProperty(nameof(AnimationPreview.Clip));
        Driver = CreateInstance<AnimationModeDriver>();
        Driver.hideFlags = HideFlags.HideAndDontSave;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        StopPreview();
        if (Driver != null)
            DestroyImmediate(Driver);
        Body?.Dispose();
    }

    public override void OnInspectorGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("편집 모드에서 미리 볼 수 있습니다.", MessageType.Info);
            return;
        }
        if (Mannequin == null || Body == null || Body.targetObject == null)
        {
            EditorGUILayout.HelpBox("자식 마네킹에 Animator와 Skinned Mesh Renderer가 필요합니다.", MessageType.Warning);
            return;
        }

        Body.Update();
        EditorGUILayout.PropertyField(MeshSlot, new GUIContent("메시 (Mesh)", "마네킹과 뼈 순서 및 바인드 포즈가 호환되는 메시"));
        bool meshChanged = Body.ApplyModifiedProperties();
        serializedObject.Update();
        EditorGUILayout.PropertyField(ClipSlot, new GUIContent("애니메이션 클립 (Animation Clip)", ClipSlot.tooltip));
        serializedObject.ApplyModifiedProperties();

        var clip = (AnimationClip)ClipSlot.objectReferenceValue;
        if (clip != CurrentClip)
        {
            StopPreview();
            CurrentClip = clip;
            Frame = 0;
        }
        if (clip == null)
            return;

        int lastFrame = Mathf.CeilToInt(clip.length * clip.frameRate);
        int frame = EditorGUILayout.IntSlider("프레임 (Frame)", Frame, 0, lastFrame);
        if (frame != Frame || meshChanged || !AnimationMode.InAnimationMode(Driver))
        {
            Frame = frame;
            SampleFrame(clip);
        }
    }

    private void SampleFrame(AnimationClip clip)
    {
        if (!AnimationMode.InAnimationMode(Driver))
            AnimationMode.StartAnimationMode(Driver);
        AnimationMode.BeginSampling();
        try
        {
            float time = Mathf.Min(Frame / clip.frameRate, clip.length);
            AnimationMode.SampleAnimationClip(Mannequin.gameObject, clip, time);
        }
        finally
        {
            AnimationMode.EndSampling();
        }
        SceneView.RepaintAll();
    }

    private void StopPreview()
    {
        if (Driver != null && AnimationMode.InAnimationMode(Driver))
            AnimationMode.StopAnimationMode(Driver);
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
            StopPreview();
    }
}
