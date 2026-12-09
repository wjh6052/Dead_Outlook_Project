using UnityEditor;
using UnityEngine;

// ASPMaterialPreview 화면 (인스펙터 · Tools_ASPPreview 창 공용)
public static class ASPMaterialPreviewGUI
{
    // 원본 프리팹 · 머티리얼별 수치 · 적용 전/후 · 프리팹에 적용 그리기
    public static void Draw(ASPMaterialPreview preview)
    {
        ASPLightControlGUI.Draw();

        SerializedObject serializedObject = new SerializedObject(preview);
        serializedObject.Update();

        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("Source"), new GUIContent("원본 프리팹", "미리 볼 원본 모델 (프리팹 · FBX), 넣으면 (0,0,0)에 불러옴"));
        bool sourceChanged = EditorGUI.EndChangeCheck();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("미리보기 → 원본 머티리얼", EditorStyles.boldLabel);
        SerializedProperty pairs = serializedObject.FindProperty("Pairs");
        for (int i = 0; i < pairs.arraySize; i++)
        {
            SerializedProperty pair = pairs.GetArrayElementAtIndex(i);
            SerializedProperty previewProp = pair.FindPropertyRelative("Preview");
            Material previewMaterial = previewProp.objectReferenceValue as Material;
            string title = previewMaterial != null ? previewMaterial.name : "미리보기 " + (i + 1);

            // 보이기 체크박스 + 접는 제목
            EditorGUILayout.BeginHorizontal();
            if (i < preview.Pairs.Count && preview.Instance != null)
            {
                ASPMaterialPreview.MaterialPair pairData = preview.Pairs[i];
                bool visible = preview.IsPairVisible(pairData);
                bool newVisible = EditorGUILayout.Toggle(visible, GUILayout.Width(16));
                if (newVisible != visible)
                {
                    preview.SetPairVisible(pairData, newVisible);
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                }
            }
            pair.isExpanded = EditorGUILayout.Foldout(pair.isExpanded, title, true);
            EditorGUILayout.EndHorizontal();
            if (!pair.isExpanded) continue;

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(previewProp, new GUIContent("미리보기", "씬에서 미리 보며 수정하는 머티리얼"));
            EditorGUILayout.PropertyField(pair.FindPropertyRelative("Original"), new GUIContent("원본", "프리팹이 원래 쓰던 머티리얼 (적용하면 옆에 _ASP 머티리얼로 저장)"));
            EditorGUILayout.PropertyField(pair.FindPropertyRelative("Before"), new GUIContent("적용 전", "ASP 적용 전 머티리얼 (비교용)"));
            ASPMaterialFieldsDrawer.Draw(previewMaterial);
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        serializedObject.ApplyModifiedProperties();

        // 원본 모델이 바뀌면 다시 불러옴
        if (sourceChanged) preview.LoadSource();

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(preview.Instance == null))
        {
            if (GUILayout.Button(preview.ShowBefore ? "ASP 적용 후 보기" : "ASP 적용 전 보기", GUILayout.Height(26)))
                preview.SetShowBefore(!preview.ShowBefore);
        }

        bool isPrefab = preview.Source != null && AssetDatabase.GetAssetPath(preview.Source).EndsWith(".prefab");
        if (preview.Source != null && !isPrefab)
            EditorGUILayout.HelpBox("프리팹(.prefab)만 적용할 수 있습니다. FBX는 미리보기만 됩니다.", MessageType.Info);

        using (new EditorGUI.DisabledScope(!isPrefab || preview.Instance == null))
        {
            if (GUILayout.Button("프리팹에 적용", GUILayout.Height(30)))
            {
                if (EditorUtility.DisplayDialog("프리팹에 적용", "미리보기 값을 _ASP 머티리얼로 저장하고 프리팹의 머티리얼 · 캐릭터 패널을 바꿉니다.\n프리팹 저장은 되돌리기(Ctrl+Z)가 안 됩니다.", "적용", "취소"))
                    preview.ApplyToPrefab();
            }
        }
    }
}
