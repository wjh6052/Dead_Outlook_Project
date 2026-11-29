using UnityEngine;

// 카메라 벽 뚫림 방지 — 중심점에서 원래 카메라 자리까지 막히면 오프셋을 줄임 (CameraController와 같은 오브젝트)
[DefaultExecutionOrder(50)] // CameraController가 중심점을 옮긴 뒤, CameraEffect가 덮어쓰기 전
public class CameraCollision : MonoBehaviour
{
    [Tooltip("카메라를 막는 레이어 (벽 · 바닥) — 캐릭터 · 아이템은 빼기")]
    [SerializeField] private LayerMask CollisionMask = 1; // Default
    [Tooltip("카메라 두께 (m) — 화면 가장자리가 벽에 걸치지 않게")]
    [SerializeField] private float     Radius        = 0.2f;
    [Tooltip("벽에서 벗어났을 때 원래 거리로 돌아오는 빠르기 (m/초)")]
    [SerializeField] private float     ReturnSpeed   = 5f;

    private CameraController Controller; // 오프셋 적용
    private float            Distance = -1f; // 지금 카메라 거리 (중심점 기준, -1 = 아직 없음)


    private void Awake()
    {
        Controller = GetComponent<CameraController>();
    }

    // 히트 스톱(게임 시간 정지) 중에도 움직이도록 실제 시간 사용
    private void LateUpdate()
    {
        if (Controller.MainCamera == null || Mgr_Camera.Inst.Target == null) return; // 카메라 준비 전

        Vector3 baseOffset = Controller.BaseOffset;
        float   maxDistance = baseOffset.magnitude;
        if (maxDistance <= 0.001f) return;

        // 중심점 → 원래 카메라 자리, 막히면 맞은 거리까지
        Vector3 direction = transform.rotation * (baseOffset / maxDistance);
        float   target    = maxDistance;
        if (Physics.SphereCast(transform.position, Radius, direction, out RaycastHit hit, maxDistance, CollisionMask, QueryTriggerInteraction.Ignore))
            target = hit.distance;

        // 다가갈 때는 바로, 돌아올 때는 천천히
        Distance = Distance < 0f || target < Distance ? target : Mathf.MoveTowards(Distance, target, ReturnSpeed * Time.unscaledDeltaTime);
        Controller.SetOffset(baseOffset / maxDistance * Distance);
    }
}
