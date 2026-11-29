using UnityEditor;
using UnityEngine;

// [SceneCameraButton] 그리기 — 버튼 + 원래 변수 칸, 누르면 씬 카메라 아래 바닥 위치 · 카메라 수평 방향을 넣음
[CustomPropertyDrawer(typeof(SceneCameraButtonAttribute))]
public class SceneCameraButtonDrawer : PropertyDrawer
{
    private const float GroundRayDistance = 100f; // 카메라에서 아래로 바닥을 찾는 거리 (m)


    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing + EditorGUI.GetPropertyHeight(property, label, true);
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect buttonRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        Rect fieldRect  = new Rect(position.x, buttonRect.yMax + EditorGUIUtility.standardVerticalSpacing, position.width, position.height - buttonRect.height - EditorGUIUtility.standardVerticalSpacing);

        SceneView view = SceneView.lastActiveSceneView;
        using (new EditorGUI.DisabledScope(view == null || property.propertyType != SerializedPropertyType.Vector3))
        {
            if (GUI.Button(buttonRect, new GUIContent("지금 씬 카메라 위치로", "씬 카메라 아래 바닥 위치 · 카메라가 보는 수평 방향을 넣음 (바닥이 없으면 카메라 위치)")))
                ApplyCamera(view, property);
        }

        EditorGUI.PropertyField(fieldRect, property, label, true);
    }

    // 씬 카메라 → 위치 (바닥에 붙임) · 방향 (Y 회전만)
    private void ApplyCamera(SceneView view, SerializedProperty property)
    {
        Transform cam = view.camera.transform;

        Vector3 spawn = cam.position;
        if (Physics.Raycast(cam.position, Vector3.down, out RaycastHit hit, GroundRayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            spawn = hit.point;
        property.vector3Value = spawn;

        string rotationField = ((SceneCameraButtonAttribute)attribute).RotationField;
        SerializedProperty rotation = string.IsNullOrEmpty(rotationField) ? null : property.serializedObject.FindProperty(rotationField);
        if (rotation != null && rotation.propertyType == SerializedPropertyType.Vector3)
            rotation.vector3Value = new Vector3(0f, cam.eulerAngles.y, 0f);

        property.serializedObject.ApplyModifiedProperties(); // 실행 취소 · 씬 변경 표시 포함
    }
}
