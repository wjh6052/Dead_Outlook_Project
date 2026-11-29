using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.Animations;
using UnityEngine.Playables;
#endif

[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Animator))]
public sealed class GPTPoseSwitch : MonoBehaviour
{
    [SerializeField, Tooltip("씬에서 프레임별로 확인할 애니메이션 클립입니다.")]
    private AnimationClip Clip;

#if UNITY_EDITOR
    private AnimationModeDriver Driver; // 이 미리보기의 편집 모드 소유자
    private PlayableGraph Graph; // 수동으로 평가할 그래프
    private AnimationClip SampledClip; // 그래프에 연결된 클립
    public int Frame { get; private set; } // 현재 선택한 미리보기 프레임

    private void OnDisable() => StopPreview();

    public void SyncPreview()
    {
        if (SampledClip != Clip || (Clip != null && !Graph.IsValid()))
            ShowFrame(0);
    }

    public void ShowFrame(int frame)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !isActiveAndEnabled ||
            !gameObject.scene.IsValid() || EditorUtility.IsPersistent(this))
            return;

        if (SampledClip != Clip)
            StopPreview();
        if (Clip == null || Clip.frameRate <= 0f)
            return;

        if (!Graph.IsValid())
        {
            Driver = ScriptableObject.CreateInstance<AnimationModeDriver>();
            Driver.hideFlags = HideFlags.HideAndDontSave;
            AnimationMode.StartAnimationMode(Driver);
            Graph = PlayableGraph.Create("Mannequin clip preview");
            Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(Graph, "Pose", GetComponent<Animator>());
            var motion = AnimationClipPlayable.Create(Graph, Clip);
            motion.SetApplyFootIK(false);
            output.SetSourcePlayable(motion);
            SampledClip = Clip;
            AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        Frame = Mathf.Clamp(frame, 0, Mathf.RoundToInt(Clip.length * Clip.frameRate));
        float time = Mathf.Min(Frame / Clip.frameRate, Clip.length);
        AnimationMode.BeginSampling();
        try
        {
            AnimationMode.SamplePlayableGraph(Graph, 0, time);
        }
        finally
        {
            AnimationMode.EndSampling();
        }
        SceneView.RepaintAll();
    }

    public void StopPreview()
    {
        AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        if (Driver != null)
        {
            if (AnimationMode.InAnimationMode(Driver))
                AnimationMode.StopAnimationMode(Driver);
            DestroyImmediate(Driver);
        }
        if (Graph.IsValid())
            Graph.Destroy();
        SampledClip = null;
        Frame = 0;
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
            StopPreview();
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(GPTPoseSwitch))]
internal sealed class GPTPoseSwitchEditor : Editor
{
    private SerializedProperty ClipProperty; // 인스펙터의 클립 참조

    private void OnEnable()
    {
        ClipProperty = serializedObject.FindProperty("Clip");
        Undo.undoRedoPerformed += SyncPreview;
        SyncPreview();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= SyncPreview;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(ClipProperty, new GUIContent("클립 (Clip)", ClipProperty.tooltip));
        if (serializedObject.ApplyModifiedProperties())
            SyncPreview();

        var clip = (AnimationClip)ClipProperty.objectReferenceValue;
        int last = clip == null ? 0 : Mathf.RoundToInt(clip.length * clip.frameRate);
        using (new EditorGUI.DisabledScope(last == 0 || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUI.BeginChangeCheck();
            var preview = (GPTPoseSwitch)target;
            int frame = EditorGUILayout.IntSlider("프레임 (Frame)", preview.Frame, 0, last);
            if (EditorGUI.EndChangeCheck())
                preview.ShowFrame(frame);
        }
    }

    private void SyncPreview()
    {
        ((GPTPoseSwitch)target).SyncPreview();
        Repaint();
    }
}
#endif
