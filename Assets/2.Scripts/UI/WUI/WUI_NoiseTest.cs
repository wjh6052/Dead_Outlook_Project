using TMPro;
using UnityEngine;

// 소음 테스트 표시 — 받은 세기 · 거리, 좀비 청력(Mgr_Noise.HearThreshold) 이상이면 초록 · 미만이면 빨강, 시간이 지나면 삭제 (NoiseTestTarget이 생성)
public class WUI_NoiseTest : MonoBehaviour
{
    [Tooltip("세기 · 거리 글자")]
    [SerializeField] private TextMeshProUGUI Info_TMP;
    [Tooltip("마지막 소리 뒤 표시 시간 (초)")]
    [SerializeField] private float ShowTime = 3f;

    [Tooltip("이 거리(m)보다 멀면 거리만큼 키워서 화면에서 같은 크기로 보임")]
    [SerializeField] private float ReferenceDistance = 4f;

    private float   Timer;     // 남은 표시 시간
    private Vector3 BaseScale; // 프리팹 크기 — 거리 보정 기준


    private void Awake()
    {
        BaseScale = transform.localScale;
    }

    private void LateUpdate()
    {
        Camera cam = Mgr_Camera.Inst != null ? Mgr_Camera.Inst.CameraController.MainCamera : null;
        if (cam != null)
        {
            transform.rotation = cam.transform.rotation; // 카메라 쪽을 봄
            float distance = Vector3.Distance(cam.transform.position, transform.position);
            transform.localScale = BaseScale * Mathf.Max(1f, distance / ReferenceDistance); // 멀어도 글자가 작아지지 않게
        }

        Timer -= Time.deltaTime;
        if (Timer <= 0f) Destroy(gameObject);
    }

    // 표시 갱신 — 받은 세기 · 거리 (NoiseTestTarget/OnNoiseDetected)
    public void Show(float intensity, float distance)
    {
        Timer = ShowTime;
        Info_TMP.color = intensity >= Mgr_Noise.Inst.HearThreshold ? Color.green : Color.red; // 좀비가 반응하는 세기면 초록
        Info_TMP.text  = $"세기 {intensity:0.0}\n거리 {distance:0.0}m";
    }
}
