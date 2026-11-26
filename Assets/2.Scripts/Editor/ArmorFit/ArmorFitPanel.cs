using UnityEditor;
using UnityEngine;

// 옷 맞춤 추가 기능 연결 — 이 폴더를 지우면 기능만 사라지고 Equip Item Setting은 그대로 동작
[InitializeOnLoad]
public static class ArmorFitPanel
{
    private const string UseFixKey    = "DeadOutlook_ArmorFit_UseClippingFix"; // 뚫림 수정 사용 저장 키
    private const string GapKey       = "DeadOutlook_ArmorFit_GapMillimeter";  // 간격 저장 키
    private const float  DefaultGap   = 3f;  // 기본 간격 (mm)
    private const float  MaxGap       = 15f; // 최대 간격 (mm)

    private static bool HasResult; // 이번 실행에 수정 결과가 있는지


    static ArmorFitPanel()
    {
        Tools_EquipItemSetting.ArmorFitGUI = DrawGUI;
        ArmorWeightBuilder.VertexFixer     = FixVertices;
    }

    // 옷 맞춤 화면의 뚫림 수정 설정
    private static void DrawGUI()
    {
        EditorGUILayout.Space(4);
        GUILayout.Label("뚫림 수정", EditorStyles.boldLabel);

        bool useFix = EditorGUILayout.Toggle("사용", EditorPrefs.GetBool(UseFixKey, false));
        EditorPrefs.SetBool(UseFixKey, useFix);

        using (new EditorGUI.DisabledScope(!useFix))
        {
            float gap = EditorGUILayout.Slider("몸과 간격 (mm)", EditorPrefs.GetFloat(GapKey, DefaultGap), 0f, MaxGap);
            EditorPrefs.SetFloat(GapKey, gap);
        }

        if (HasResult)
        {
            string result = $"최근 결과: 정점 {ArmorClippingFixer.FixedCount:N0}개 수정";
            if (ArmorClippingFixer.DeepCount > 0) result += $"\n{ArmorClippingFixer.DeepCount:N0}개는 너무 깊이 들어가 있어요. 위치나 크기를 먼저 맞춰 주세요.";
            EditorGUILayout.HelpBox(result, ArmorClippingFixer.DeepCount > 0 ? MessageType.Warning : MessageType.None);
        }
        EditorGUILayout.HelpBox("동작 미리보기와 저장 때 입는 메쉬에만 적용됩니다.", MessageType.None);
    }

    // 웨이트 복사 전 정점 보정 — 취소하면 false
    private static bool FixVertices(Vector3[] vertices, Mesh bodyMesh)
    {
        if (!EditorPrefs.GetBool(UseFixKey, false))
        {
            HasResult = false;
            return true;
        }

        float gap = EditorPrefs.GetFloat(GapKey, DefaultGap) * 0.001f; // mm → m
        bool  isDone = ArmorClippingFixer.Fix(vertices, bodyMesh, gap);
        HasResult = isDone;
        return isDone;
    }
}
