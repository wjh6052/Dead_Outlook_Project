using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways, DisallowMultipleComponent]
public sealed class PairedAnimationPreview : MonoBehaviour
{
    [Serializable]
    private sealed class Actor
    {
        [Tooltip("0프레임에서 캐릭터가 시작하는 기준점입니다.")] public Transform StartPoint;
        [Tooltip("씬에서 자세를 확인할 휴머노이드 모델입니다.")] public GameObject Model;
        [Tooltip("이 캐릭터가 재생할 애니메이션입니다.")] public AnimationClip Clip;

#if UNITY_EDITOR
        [NonSerialized] private GameObject Instance; // 미리보기 전용 모델
        [NonSerialized] private GameObject Source; // 현재 인스턴스의 원본

        public void Sample(float time, Vector3 localOffset = default, bool visible = true)
        {
            if (!StartPoint || !Model || !Clip)
            {
                Release();
                return;
            }

            if (!visible)
            {
                if (Instance && Instance.activeSelf)
                    Instance.SetActive(false);
                return;
            }

            if (!Instance || Source != Model || Instance.transform.parent != StartPoint)
            {
                Release();
                Instance = Instantiate(Model, StartPoint, false);
                Source = Model;
                foreach (Transform part in Instance.GetComponentsInChildren<Transform>(true))
                    part.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                var animator = Instance.GetComponent<Animator>();
                if (animator)
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                }
            }

            if (!Instance.activeSelf)
                Instance.SetActive(true);
            // 두 클립의 첫 루트 위치를 각 시작점에 맞추고 이후의 이동량을 살린다.
            Clip.SampleAnimation(Instance, 0f);
            Vector3 firstPosition = Instance.transform.localPosition;
            if (time > 0f)
                Clip.SampleAnimation(Instance, Mathf.Min(time, Clip.length));
            Instance.transform.localPosition += localOffset - firstPosition;
        }

        public void Release()
        {
            if (Instance)
                DestroyImmediate(Instance);
            Instance = null;
            Source = null;
        }
#endif
    }

    [SerializeField, InspectorName("피격자 (Receiver)"), Tooltip("피격자 모델, 시작점과 클립입니다.")]
    private Actor Attacker = new Actor();
    [SerializeField, InspectorName("공격자 (Attacker)"), Tooltip("공격자 모델, 시작점과 클립입니다.")]
    private Actor Receiver = new Actor();
    [SerializeField, Tooltip("공격자의 정면을 기준으로 잰 시작 간격(m)입니다. 값을 올리면 피격자가 더 멀리서 시작합니다.")]
    private float StartDistance = -1f; // 값을 지정하기 전에는 씬 시작점의 간격을 사용
    [SerializeField, InspectorName("피격자 표시 (Show Receiver)"), Tooltip("끄면 피격자 미리보기를 숨기고, 켜면 현재 프레임의 자세를 표시합니다.")]
    private bool ShowReceiver = true;
    [SerializeField, HideInInspector] private int Frame; // 저장할 미리보기 프레임

#if UNITY_EDITOR
    [NonSerialized] private bool Pending; // 검증 이후 메인 스레드에서 반영
    [NonSerialized] private Transform HiddenReceiverRoot; // 미리보기에서 비활성화한 피격자 루트
    public float FrameRate => Attacker.Clip && Attacker.Clip.frameRate > 0f ? Attacker.Clip.frameRate : 30f;
    public int LastFrame => Mathf.RoundToInt(FrameRate * Mathf.Max(
        Attacker.Clip ? Attacker.Clip.length : 0f, Receiver.Clip ? Receiver.Clip.length : 0f));
    internal float AnchorDistance => Attacker.StartPoint && Receiver.StartPoint
        ? Vector3.Dot(Receiver.StartPoint.position - Attacker.StartPoint.position, Attacker.StartPoint.forward)
        : 0f;

    private void OnEnable() => Pending = true;
    private void OnValidate() => Pending = true;

    private void Update()
    {
        if (Pending)
            ShowFrame(Frame);
    }

    private void OnDisable()
    {
        Attacker.Release();
        Receiver.Release();
        if (HiddenReceiverRoot)
            HiddenReceiverRoot.gameObject.SetActive(true);
        HiddenReceiverRoot = null;
    }

    public void ShowFrame(int frame)
    {
        Pending = false;
        if (!isActiveAndEnabled || !gameObject.scene.IsValid())
            return;
        Frame = Mathf.Clamp(frame, 0, LastFrame);
        var receiverRoot = Receiver.StartPoint;
        bool separateRoot = receiverRoot && !transform.IsChildOf(receiverRoot)
            && (!Attacker.StartPoint || !Attacker.StartPoint.IsChildOf(receiverRoot));
        var rootToHide = separateRoot && !ShowReceiver ? receiverRoot : null;
        if (HiddenReceiverRoot && HiddenReceiverRoot != rootToHide)
            HiddenReceiverRoot.gameObject.SetActive(true);
        HiddenReceiverRoot = rootToHide;
        if (separateRoot && receiverRoot.gameObject.activeSelf != ShowReceiver)
            receiverRoot.gameObject.SetActive(ShowReceiver);

        float time = Frame / FrameRate;
        Attacker.Sample(time);
        var receiverOffset = Vector3.zero;
        if (ShowReceiver && StartDistance >= 0f && Attacker.StartPoint && Receiver.StartPoint)
        {
            var worldOffset = Attacker.StartPoint.forward * (StartDistance - AnchorDistance);
            receiverOffset = Receiver.StartPoint.InverseTransformVector(worldOffset);
        }
        Receiver.Sample(time, receiverOffset, ShowReceiver);
        SceneView.RepaintAll();
    }
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(PairedAnimationPreview))]
internal sealed class PairedAnimationPreviewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var preview = (PairedAnimationPreview)target;
        var frame = serializedObject.FindProperty("Frame");
        int last = preview.LastFrame;
        frame.intValue = EditorGUILayout.IntSlider(new GUIContent("프레임 (Frame)", "두 클립을 같은 시점으로 이동합니다."),
            frame.intValue, 0, last);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(frame.intValue <= 0))
                if (GUILayout.Button("◀ 이전 프레임")) --frame.intValue;
            using (new EditorGUI.DisabledScope(frame.intValue >= last))
                if (GUILayout.Button("다음 프레임 ▶")) ++frame.intValue;
        }
        EditorGUILayout.LabelField($"{frame.intValue} / {last}    {frame.intValue / preview.FrameRate:F2}초    {preview.FrameRate:g} fps");
        var distance = serializedObject.FindProperty("StartDistance");
        using (var change = new EditorGUI.ChangeCheckScope())
        {
            float current = distance.floatValue >= 0f ? distance.floatValue : Mathf.Max(0f, preview.AnchorDistance);
            float value = EditorGUILayout.FloatField(new GUIContent("시작 거리 (Start Distance, m)", distance.tooltip), current);
            if (change.changed)
                distance.floatValue = Mathf.Max(0f, value);
        }
        EditorGUILayout.PropertyField(serializedObject.FindProperty("Attacker"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("ShowReceiver"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("Receiver"), true);
        if (serializedObject.ApplyModifiedProperties())
            preview.ShowFrame(frame.intValue);
    }
}
#endif
