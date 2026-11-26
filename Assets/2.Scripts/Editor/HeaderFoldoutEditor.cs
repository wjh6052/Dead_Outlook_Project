using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// 인스펙터의 [Header]를 접기 제목으로 표시 — Assets/2.Scripts 안의 스크립트만 (외부 에셋 · 자기 인스펙터가 있는 스크립트는 그대로)
[CustomEditor(typeof(MonoBehaviour), true)]
[CanEditMultipleObjects]
public class HeaderFoldoutEditor : Editor
{
    private const string ScriptFolder = "Assets/2.Scripts/";        // 적용할 스크립트 폴더
    private const string PrefsKey     = "DeadOutlook_HeaderFoldout_"; // 접힌 상태 저장 키 (스크립트 · 제목별)
    private const string DecoratorClass = "unity-decorator-drawers-container"; // PropertyField의 Header 글자 영역


    public override VisualElement CreateInspectorGUI()
    {
        if (!IsProjectScript()) return null; // 외부 스크립트 — 기본 인스펙터

        VisualElement root   = new VisualElement();
        VisualElement parent = root; // 지금 변수를 넣을 곳 (Header를 만나면 그 접기 칸)
        Type type = target.GetType();

        SerializedProperty property = serializedObject.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            PropertyField field = new PropertyField(property.Copy());

            if (property.propertyPath == "m_Script") // 스크립트 칸은 맨 위 · 수정 불가
            {
                field.SetEnabled(false);
                root.Add(field);
                continue;
            }

            string header = GetHeader(type, property.name);
            if (header != null)
            {
                parent = CreateFoldout(type, header);
                root.Add(parent);
                field.RegisterCallback<GeometryChangedEvent>(_ => HideHeaderText(field)); // 접기 제목과 겹치지 않게 원래 Header 글자 숨김
            }

            parent.Add(field);
        }

        return root;
    }


    // Assets/2.Scripts 안의 스크립트인지
    private bool IsProjectScript()
    {
        if (!(target is MonoBehaviour behaviour)) return false;

        MonoScript script = MonoScript.FromMonoBehaviour(behaviour);
        return script != null && AssetDatabase.GetAssetPath(script).StartsWith(ScriptFolder);
    }

    // 변수에 달린 Header 글자 — 부모 클래스 변수 · [field: Header] 속성까지, 없으면 null
    private static string GetHeader(Type type, string fieldName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        for (Type current = type; current != null && current != typeof(MonoBehaviour); current = current.BaseType)
        {
            FieldInfo info = current.GetField(fieldName, flags);
            if (info == null) continue;

            object[] headers = info.GetCustomAttributes(typeof(HeaderAttribute), false); // Header가 여러 개면 마지막(변수에 가까운 것)
            if (headers.Length == 0 && fieldName.StartsWith("<")) // 자동 속성 — 속성 자체에 단 Header
            {
                PropertyInfo auto = current.GetProperty(fieldName.Substring(1, fieldName.IndexOf('>') - 1), flags);
                if (auto != null) headers = auto.GetCustomAttributes(typeof(HeaderAttribute), false);
            }
            return headers.Length > 0 ? ((HeaderAttribute)headers[headers.Length - 1]).header : null;
        }

        return null;
    }

    // 접기 칸 생성 — 접힌 상태는 스크립트 · 제목별로 기억
    private static Foldout CreateFoldout(Type type, string header)
    {
        string key = PrefsKey + type.FullName + "_" + header;

        Foldout foldout = new Foldout { text = header, value = EditorPrefs.GetBool(key, true) };
        foldout.style.marginTop = 4;
        foldout.Q<Toggle>().style.unityFontStyleAndWeight = FontStyle.Bold;
        foldout.RegisterValueChangedCallback(evt =>
        {
            if (evt.target == foldout) EditorPrefs.SetBool(key, evt.newValue); // 안쪽 체크박스 변경은 무시
        });

        return foldout;
    }

    // 변수 위에 그려지는 원래 Header 글자 숨김 (이 변수 것만, 안쪽 변수는 그대로)
    private static void HideHeaderText(PropertyField field)
    {
        foreach (VisualElement child in field.Children())
            if (child.ClassListContains(DecoratorClass)) child.style.display = DisplayStyle.None;
    }
}
