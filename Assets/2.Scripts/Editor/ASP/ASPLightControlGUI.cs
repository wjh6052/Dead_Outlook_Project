using UnityEditor;
using UnityEngine;

// 조명을 (0,0,0) 기준으로 돌리고 세기 · 색 · 그림자를 조절하는 화면 (ASPMaterialPreviewGUI 상단)
public static class ASPLightControlGUI
{
    private static readonly string[] ShadowNames = { "없음", "하드", "소프트" }; // LightShadows 순서
    private const float DefaultDistance = 5f; // 조명이 원점에 붙어 있을 때 쓸 거리
    private const string PointLightName = "Point Light (형광등)"; // 형광등 기본 대상 이름

    private static Light SunTarget; // 조절할 하늘 (주 조명)
    private static Light PointTarget; // 조절할 형광등 (점광원)

    // 하늘 · 형광등 조명 칸 그리기
    public static void Draw()
    {
        if (SunTarget == null) SunTarget = FindMainLight();
        if (PointTarget == null) PointTarget = FindPointLight();

        SunTarget = DrawLight(SunTarget, "하늘 (주 조명)");
        PointTarget = DrawLight(PointTarget, "형광등 (점광원)");
    }

    // 대상 조명 · 켜기 · 높이 각도 · 방위 각도 · 거리 · 세기 · 색 · 범위 · 그림자 그리기, 바뀐 대상을 돌려줌
    private static Light DrawLight(Light target, string title)
    {
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        target = (Light)EditorGUILayout.ObjectField("대상 조명", target, typeof(Light), true);
        if (target == null)
        {
            EditorGUILayout.HelpBox("씬에 조명이 없습니다.", MessageType.Info);
            EditorGUILayout.Space();
            return null;
        }

        EditorGUI.BeginChangeCheck();
        bool active = EditorGUILayout.Toggle("켜기", target.gameObject.activeSelf);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(target.gameObject, "ASP 조명 조절");
            target.gameObject.SetActive(active);
            EditorUtility.SetDirty(target.gameObject);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        Transform lightTransform = target.transform;

        // 지금 위치 · 방향에서 각도와 거리를 읽음 (조명은 원점을 바라봄)
        Vector3 dir = -lightTransform.forward;
        float height = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
        float azimuth = Mathf.Repeat(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 360f);
        float distance = lightTransform.position.magnitude;
        if (distance < 0.1f) distance = DefaultDistance;

        EditorGUI.BeginChangeCheck();
        height = EditorGUILayout.Slider("높이 각도", height, -89.9f, 89.9f);
        azimuth = EditorGUILayout.Slider("방위 각도", azimuth, 0f, 360f);
        distance = EditorGUILayout.Slider("거리", distance, 0.5f, 30f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(lightTransform, "ASP 조명 조절");
            Quaternion orbit = Quaternion.Euler(-height, azimuth, 0f);
            Vector3 newDir = orbit * Vector3.forward;
            lightTransform.position = newDir * distance;
            lightTransform.rotation = Quaternion.LookRotation(-newDir);
            EditorUtility.SetDirty(lightTransform);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        EditorGUI.BeginChangeCheck();
        float maxIntensity = target.type == LightType.Directional ? 3f : 20f;
        float intensity = EditorGUILayout.Slider("세기", target.intensity, 0f, maxIntensity);
        Color color = EditorGUILayout.ColorField("색", target.color);
        float range = target.range;
        if (target.type == LightType.Point || target.type == LightType.Spot)
            range = EditorGUILayout.Slider("범위", target.range, 0.1f, 30f);
        int shadow = EditorGUILayout.Popup("그림자", (int)target.shadows, ShadowNames);
        float shadowStrength = target.shadowStrength;
        if (shadow != 0) shadowStrength = EditorGUILayout.Slider("그림자 세기", target.shadowStrength, 0f, 1f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(target, "ASP 조명 조절");
            target.intensity = intensity;
            target.color = color;
            target.range = range;
            target.shadows = (LightShadows)shadow;
            target.shadowStrength = shadowStrength;
            EditorUtility.SetDirty(target);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        EditorGUILayout.Space();
        return target;
    }

    // Sun Source, 없으면 씬의 첫 번째 방향광
    private static Light FindMainLight()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional) return light;
        return null;
    }

    // Point Light (형광등), 없으면 첫 번째 점광원 · 스포트 (꺼진 것 포함)
    private static Light FindPointLight()
    {
        Light first = null;
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light.type != LightType.Point && light.type != LightType.Spot) continue;
            if (light.name == PointLightName) return light;
            if (first == null) first = light;
        }
        return first;
    }
}
