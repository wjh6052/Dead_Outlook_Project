using UnityEditor;
using UnityEngine;

// ASPMaterialPreview 인스펙터에 한글 라벨과 "프리팹에 적용" 버튼 표시
[CustomEditor(typeof(ASPMaterialPreview))]
public class ASPMaterialPreviewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        ASPMaterialPreviewGUI.Draw((ASPMaterialPreview)target);
    }
}
