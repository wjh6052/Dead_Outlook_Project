using TMPro;
using UnityEngine;

// 오브젝트 데모 배치 설정 — 버튼 · 배치 기능은 ObjDemoPlacerEditor
public class ObjDemoPlacer : MonoBehaviour
{
    [field: Header("배치")]
    [field: Tooltip("메쉬 오브젝트를 찾을 폴더")]
    [field: SerializeField] public string SourceFolder { get; private set; } = "Assets/1.Assets";
    [field: Tooltip("오브젝트 사이 간격 (m)")]
    [field: SerializeField] public float ObjectGap { get; private set; } = 0.3f;

    [field: Header("이름표")]
    [field: Tooltip("이름표 글자 크기 (m)")]
    [field: SerializeField] public float LabelSize { get; private set; } = 0.06f;
    [field: Tooltip("오브젝트 앞면과 이름표 사이 간격 (m)")]
    [field: SerializeField] public float LabelGap { get; private set; } = 0.03f;
    [field: Tooltip("겹칠 때 글자를 줄일 수 있는 최소 비율")]
    [field: SerializeField, Range(0.1f, 1f)] public float LabelMinScale { get; private set; } = 0.4f;
    [field: Tooltip("이름표 글자 색")]
    [field: SerializeField] public Color LabelColor { get; private set; } = Color.white;
    [field: Tooltip("이름표 폰트 (비어 있으면 TMP 기본 폰트)")]
    [field: SerializeField] public TMP_FontAsset LabelFont { get; private set; }
}
