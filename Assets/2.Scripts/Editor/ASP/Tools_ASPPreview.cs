using UnityEditor;
using UnityEngine;

// 열린 씬의 ASPMaterialPreview를 골라 창에서 미리보기 · 수치 조정 · 프리팹 적용
public class Tools_ASPPreview : EditorWindow
{
    private ASPMaterialPreview Target; // 창에서 다루는 미리보기 오브젝트
    private Vector2 Scroll; // 창 스크롤 위치

    [MenuItem("Tools/Dead Outlook/ASP/ASP 미리보기")]
    private static void Open()
    {
        GetWindow<Tools_ASPPreview>("ASP 미리보기");
    }

    private void OnHierarchyChange()
    {
        Repaint();
    }

    private void OnGUI()
    {
        ASPMaterialPreview[] previews = FindObjectsByType<ASPMaterialPreview>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // 지워졌거나 씬이 바뀌면 첫 번째 것으로
        if (Target == null && previews.Length > 0) Target = previews[0];

        EditorGUILayout.BeginHorizontal();
        if (previews.Length > 0)
        {
            string[] names = new string[previews.Length];
            int index = 0;
            for (int i = 0; i < previews.Length; i++)
            {
                names[i] = previews[i].name;
                if (previews[i] == Target) index = i;
            }
            Target = previews[EditorGUILayout.Popup("미리보기 오브젝트", index, names)];
        }
        else
        {
            EditorGUILayout.LabelField("열린 씬에 미리보기 오브젝트가 없습니다.");
        }

        if (GUILayout.Button("새로 만들기", GUILayout.Width(80))) Target = CreatePreview();
        EditorGUILayout.EndHorizontal();

        if (Target == null) return;

        EditorGUILayout.Space();
        Scroll = EditorGUILayout.BeginScrollView(Scroll);
        ASPMaterialPreviewGUI.Draw(Target);
        EditorGUILayout.EndScrollView();
    }

    // (0,0,0)에 빈 오브젝트 ASP_Preview를 만들고 ASPMaterialPreview를 붙임
    private static ASPMaterialPreview CreatePreview()
    {
        GameObject go = new GameObject("ASP_Preview");
        Undo.RegisterCreatedObjectUndo(go, "ASP 미리보기 만들기");
        go.transform.position = Vector3.zero;
        Selection.activeGameObject = go;
        return Undo.AddComponent<ASPMaterialPreview>(go);
    }
}
