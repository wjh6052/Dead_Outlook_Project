using TMPro;
using UnityEngine;

// 손목시계 시간 — 시계를 보는 동안만 생성 (Mgr_UI/ShowWatch), 손목 옆을 따라가며 표시만
public class UI_Watch : MonoBehaviour
{
    [Tooltip("시간 글자 (예: 3일째 14:25)")]
    [SerializeField] private TextMeshProUGUI Time_TMP;
    [Tooltip("손목에서 떨어진 화면 위치 (픽셀, X 오른쪽 · Y 위)")]
    [SerializeField] private Vector2 ScreenOffset = new Vector2(0f, 80f);

    private Transform Target; // 따라갈 손목 (없으면 그 자리)
    private UnityEngine.UI.Graphic[] Graphics; // 배경 · 글자 — 카메라 뒤면 숨김


    private void LateUpdate()
    {
        if (Mgr_Time.Inst != null)
            Time_TMP.text = $"{Mgr_Time.Inst.Day}일째 {Mgr_Time.Inst.Hour:00}:{Mgr_Time.Inst.Minute:00}";

        // 손목 옆으로 이동 — 카메라 뒤면 숨김 (카메라가 움직인 뒤라 LateUpdate)
        Camera cam = Camera.main;
        if (Target == null || cam == null) return;

        Vector3 screen = cam.WorldToScreenPoint(Target.position);
        foreach (UnityEngine.UI.Graphic graphic in Graphics) graphic.enabled = screen.z > 0f;
        transform.position = (Vector2)screen + ScreenOffset;
    }

    // 표시 시작 — 따라갈 손목 기억 (Mgr_UI/ShowWatch)
    public void Init(Transform target)
    {
        Target   = target;
        Graphics = GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
    }
}
