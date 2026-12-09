using UnityEditor;
using UnityEngine;

// FMapSceneTable 인스펙터 — 목록 UI 없이 맵 종류마다 칸을 따로 그림
[CustomPropertyDrawer(typeof(FMapSceneTable))]
public class MapSceneTableDrawer : PropertyDrawer
{
    private static readonly string[] EditableFields = { "MainSceneAsset", "SubSceneAssets" }; // 직접 넣는 칸
    private static readonly string[] AutoFields     = { "MainSceneName", "SubSceneNames" };   // 자동 입력 칸 (읽기 전용)

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        SerializedProperty entries = property.FindPropertyRelative("Entries");
        float line = EditorGUIUtility.singleLineHeight;
        float gap  = EditorGUIUtility.standardVerticalSpacing;
        Rect rect  = new Rect(position.x, position.y, position.width, line);

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            SerializedProperty map   = entry.FindPropertyRelative("Map");
            string mapName = map.enumValueIndex >= 0 && map.enumValueIndex < map.enumDisplayNames.Length ? map.enumDisplayNames[map.enumValueIndex] : "(없음)";

            entry.isExpanded = EditorGUI.Foldout(rect, entry.isExpanded, mapName, true);
            rect.y += line + gap;
            if (!entry.isExpanded) continue;

            EditorGUI.indentLevel++;
            foreach (string field in EditableFields) rect = DrawField(rect, entry.FindPropertyRelative(field), gap);
            using (new EditorGUI.DisabledScope(true))
                foreach (string field in AutoFields) rect = DrawField(rect, entry.FindPropertyRelative(field), gap);
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        SerializedProperty entries = property.FindPropertyRelative("Entries");
        float gap    = EditorGUIUtility.standardVerticalSpacing;
        float height = 0f;

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            height += EditorGUIUtility.singleLineHeight + gap;
            if (!entry.isExpanded) continue;
            foreach (string field in EditableFields) height += EditorGUI.GetPropertyHeight(entry.FindPropertyRelative(field), true) + gap;
            foreach (string field in AutoFields)     height += EditorGUI.GetPropertyHeight(entry.FindPropertyRelative(field), true) + gap;
        }
        return Mathf.Max(height, EditorGUIUtility.singleLineHeight);
    }

    // 칸 하나 그리고 다음 위치 반환
    private Rect DrawField(Rect rect, SerializedProperty prop, float gap)
    {
        float h = EditorGUI.GetPropertyHeight(prop, true);
        EditorGUI.PropertyField(new Rect(rect.x, rect.y, rect.width, h), prop, true);
        rect.y += h + gap;
        return rect;
    }
}
