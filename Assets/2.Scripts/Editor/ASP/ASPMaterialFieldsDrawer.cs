using UnityEditor;
using UnityEngine;

// ASP/Character 머티리얼의 주요 값을 한글 슬라이더로 그림 (ASP/Eye는 눈 전용 항목)
public static class ASPMaterialFieldsDrawer
{
    private static readonly string[] StyleNames = { "스타일라이즈 PBR", "셀 셰이딩", "얼굴" }; // _style 값 0 · 1 · 2
    private static readonly string[] StyleKeywords = { "_STYLE_STYLIZEPBR", "_STYLE_CELSHADING", "_STYLE_FACE" }; // _style에 맞는 키워드
    private static readonly string[] ShadowModeNames = { "명암 단계 끝 색", "지정 색", "지정 색으로 어둡게" }; // _ShadowColorMode 값 0 · 1 · 2
    private static readonly string[] EyeStyleNames = { "빛 각도대로 (램버트)", "평평하게" }; // 눈 _eyeStyle 값 0 · 1
    private static readonly string[] EyeStyleKeywords = { "_STYLE_LAMBERTLIGHTING", "_STYLE_FLATLIGHTING" }; // _eyeStyle에 맞는 키워드
    private static readonly string[] EyeShadowModeNames = { "가장 어두운 색", "지정 색" }; // 눈 _ShadowColorMode 값 0 · 1
    private static readonly string[] EyeLambertShadowModeNames = { "Unity 기본", "지정 색" }; // 눈 _LambertShadowColorMode 값 0 · 1
    private static readonly string[] GISourceNames = { "라이트 프로브", "라이트 프로브 (평평하게)", "지정 색" }; // _BakeGISource 값 0 · 1 · 2

    // 머티리얼 하나의 기본 · 명암 · 반사광 · 림라이트 값 그리기
    public static void Draw(Material material)
    {
        if (material == null || !material.shader.name.StartsWith("ASP/"))
        {
            EditorGUILayout.HelpBox("ASP 셰이더 머티리얼이 아닙니다.", MessageType.Info);
            return;
        }
        if (material.shader.name == "ASP/Eye")
        {
            DrawEye(material);
            return;
        }

        EditorGUILayout.LabelField("기본", EditorStyles.miniBoldLabel);
        DrawStyle(material);
        DrawColor(material, "_BaseColor", "기본색", false);
        DrawSlider(material, "_BumpScale", "노멀 세기", 0f, 1f);

        EditorGUILayout.LabelField("명암", EditorStyles.miniBoldLabel);
        DrawTexture(material, "_RampMap", "명암 단계 텍스처");
        DrawPopup(material, "_ShadowColorMode", "받은 그림자 방식", ShadowModeNames);
        if (material.GetFloat("_ShadowColorMode") != 0) DrawColor(material, "_ReceivedShadowColor", "그림자 색", false);

        EditorGUILayout.LabelField("반사광", EditorStyles.miniBoldLabel);
        if (DrawKeywordToggle(material, "_SpecularHighlights", "_SPECULAR_LIGHTING_ON", "반사광 켜기"))
        {
            DrawSlider(material, "_SpecularSize", "크기", 0f, 1f);
            DrawSlider(material, "_SpecularFalloff", "퍼짐", 0f, 1f);
            DrawColor(material, "_SpecularColor", "색", true);
        }

        EditorGUILayout.LabelField("림라이트", EditorStyles.miniBoldLabel);
        if (DrawKeywordToggle(material, "_RimLightOn", "_RIMLIGHTING_ON", "림라이트 켜기"))
        {
            DrawSlider(material, "_RimLightStrength", "세기", 0f, 1f);
            DrawSlider(material, "_RimLightSmoothness", "부드러움", 0f, 1f);
            DrawColor(material, "_RimLightColor", "색", false);
        }
    }

    // 눈 머티리얼의 조명 · 눈동자 깊이 · 맷캡 반사 · 하이라이트 · 발광 값 그리기
    private static void DrawEye(Material material)
    {
        EditorGUILayout.LabelField("조명", EditorStyles.miniBoldLabel);
        DrawKeywordPopup(material, "_eyeStyle", "눈 조명 방식", EyeStyleNames, EyeStyleKeywords);
        if (material.GetFloat("_eyeStyle") == 1)
        {
            DrawColor(material, "_SelfUnlitAreaColor", "가장 어두운 색", false);
            DrawPopup(material, "_ShadowColorMode", "받은 그림자 색", EyeShadowModeNames);
            if (material.GetFloat("_ShadowColorMode") == 1) DrawColor(material, "_ReceivedShadowColor", "지정 그림자 색", false);
        }
        else
        {
            DrawPopup(material, "_LambertShadowColorMode", "받은 그림자 색", EyeLambertShadowModeNames);
            if (material.GetFloat("_LambertShadowColorMode") == 1) DrawColor(material, "_LambertReceivedShadowColor", "지정 그림자 색", false);
        }
        DrawPopup(material, "_BakeGISource", "간접광 방식", GISourceNames);
        if (material.GetFloat("_BakeGISource") == 2) DrawColor(material, "_OverrideGIColor", "간접광 색", false);
        DrawFloatToggle(material, "_FlattenAdditionalLighting", "추가 조명 평탄화");

        EditorGUILayout.LabelField("기본", EditorStyles.miniBoldLabel);
        DrawColor(material, "_BaseColor", "기본색", false);

        EditorGUILayout.LabelField("눈동자 깊이", EditorStyles.miniBoldLabel);
        if (DrawKeywordToggle(material, "_EnableParallaxEffect", "_PARALLAX", "시차 효과 켜기"))
        {
            DrawTexture(material, "_PupilMask", "눈동자 마스크");
            DrawSlider(material, "_ParallaxHeight", "깊이", -1f, 1f);
        }

        EditorGUILayout.LabelField("맷캡 반사", EditorStyles.miniBoldLabel);
        if (DrawTextureKeyword(material, "_MatCapReflectionMap", "반사 텍스처", "_MATCAP_HIGHLIGHT_MAP", "_IsUsingMatcapReflectMap"))
        {
            DrawSlider(material, "_MatCapReflectionStrength", "세기", 0f, 2f);
            DrawFloatToggle(material, "_UsePupilMask", "눈동자 마스크로 가리기");
            DrawSlider(material, "_MatCapRollStabilize", "카메라 기울기 보정", 0f, 1f);
        }

        EditorGUILayout.LabelField("하이라이트", EditorStyles.miniBoldLabel);
        if (DrawTextureKeyword(material, "_EyeHighlightMap1", "하이라이트 텍스처", "_EYE_HIGHLIGHT_MAP", null))
        {
            DrawColor(material, "_EyeHighlightColor", "색", true);
            DrawSlider(material, "_EyeHighlightRotateDegree", "회전", 0f, 90f);
            DrawFloatToggle(material, "_HighlightDarken", "빛 반대쪽 어둡게");
            DrawFloatToggle(material, "_HighLightAlphaClip", "알파로 자르기");
        }

        EditorGUILayout.LabelField("발광", EditorStyles.miniBoldLabel);
        if (DrawKeywordToggle(material, "_EmissionToggle", "_EMISSION", "발광 켜기"))
        {
            DrawTexture(material, "_EmissionMap", "발광 텍스처");
            DrawColor(material, "_EmissionColor", "발광 색", true);
        }
    }

    // 툰 스타일 (값과 키워드를 함께 바꿈)
    private static void DrawStyle(Material material)
    {
        DrawKeywordPopup(material, "_style", "툰 스타일", StyleNames, StyleKeywords);
    }

    // 선택지마다 키워드가 있는 값 (값과 키워드를 함께 바꿈)
    private static void DrawKeywordPopup(Material material, string property, string label, string[] names, string[] keywords)
    {
        if (!material.HasProperty(property)) return;
        int current = Mathf.Clamp((int)material.GetFloat(property), 0, names.Length - 1);
        EditorGUI.BeginChangeCheck();
        int value = EditorGUILayout.Popup(label, current, names);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(material, "ASP 수치 조정");
        material.SetFloat(property, value);
        for (int i = 0; i < keywords.Length; i++)
        {
            if (i == value) material.EnableKeyword(keywords[i]);
            else material.DisableKeyword(keywords[i]);
        }
        MarkChanged(material);
    }

    // 텍스처를 넣고 빼면 키워드 · 사용 표시 값도 같이 바꿈, 텍스처가 있으면 true
    private static bool DrawTextureKeyword(Material material, string property, string label, string keyword, string flagProperty)
    {
        if (!material.HasProperty(property)) return false;
        EditorGUI.BeginChangeCheck();
        Texture value = (Texture)EditorGUILayout.ObjectField(label, material.GetTexture(property), typeof(Texture), false);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(material, "ASP 수치 조정");
            material.SetTexture(property, value);
            if (value != null) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
            if (flagProperty != null && material.HasProperty(flagProperty)) material.SetFloat(flagProperty, value != null ? 1f : 0f);
            MarkChanged(material);
        }
        return value != null;
    }

    // 키워드 없이 값(0 · 1)만 바꾸는 토글, 켜져 있으면 true
    private static bool DrawFloatToggle(Material material, string property, string label)
    {
        if (!material.HasProperty(property)) return false;
        bool on = material.GetFloat(property) > 0.5f;
        EditorGUI.BeginChangeCheck();
        bool value = EditorGUILayout.Toggle(label, on);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(material, "ASP 수치 조정");
            material.SetFloat(property, value ? 1f : 0f);
            MarkChanged(material);
        }
        return value;
    }

    private static void DrawSlider(Material material, string property, string label, float min, float max)
    {
        if (!material.HasProperty(property)) return;
        EditorGUI.BeginChangeCheck();
        float value = EditorGUILayout.Slider(label, material.GetFloat(property), min, max);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(material, "ASP 수치 조정");
        material.SetFloat(property, value);
        MarkChanged(material);
    }

    private static void DrawColor(Material material, string property, string label, bool hdr)
    {
        if (!material.HasProperty(property)) return;
        EditorGUI.BeginChangeCheck();
        Color value = EditorGUILayout.ColorField(new GUIContent(label), material.GetColor(property), true, true, hdr);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(material, "ASP 수치 조정");
        material.SetColor(property, value);
        MarkChanged(material);
    }

    private static void DrawTexture(Material material, string property, string label)
    {
        if (!material.HasProperty(property)) return;
        EditorGUI.BeginChangeCheck();
        Texture value = (Texture)EditorGUILayout.ObjectField(label, material.GetTexture(property), typeof(Texture), false);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(material, "ASP 수치 조정");
        material.SetTexture(property, value);
        MarkChanged(material);
    }

    private static void DrawPopup(Material material, string property, string label, string[] names)
    {
        if (!material.HasProperty(property)) return;
        int current = Mathf.Clamp((int)material.GetFloat(property), 0, names.Length - 1);
        EditorGUI.BeginChangeCheck();
        int value = EditorGUILayout.Popup(label, current, names);
        if (!EditorGUI.EndChangeCheck()) return;

        Undo.RecordObject(material, "ASP 수치 조정");
        material.SetFloat(property, value);
        MarkChanged(material);
    }

    // 켜기 토글 (값과 키워드를 함께 바꿈), 켜져 있으면 true
    private static bool DrawKeywordToggle(Material material, string property, string keyword, string label)
    {
        if (!material.HasProperty(property)) return false;
        bool on = material.GetFloat(property) > 0.5f;
        EditorGUI.BeginChangeCheck();
        bool value = EditorGUILayout.Toggle(label, on);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(material, "ASP 수치 조정");
            material.SetFloat(property, value ? 1f : 0f);
            if (value) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
            MarkChanged(material);
        }
        return value;
    }

    // 변경 표시 후 인스펙터 · 씬 뷰 등 다른 창도 바로 다시 그림
    private static void MarkChanged(Material material)
    {
        EditorUtility.SetDirty(material);
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }
}
