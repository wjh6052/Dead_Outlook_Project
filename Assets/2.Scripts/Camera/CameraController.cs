using KINEMATION.CharacterAnimationSystem.Scripts.Runtime.Camera;
using UnityEngine;

// 카메라 리그 — 플레이어 발 위치를 따라가고, 입력 각도 · 조준 · 앉기를 CAS 카메라(CharacterCamera, Camera_Main)에 넘김
// 카메라 위치 · 자세 전환 · 벽 충돌은 CAS 카메라가 계산
[SelectionBase]
[DefaultExecutionOrder(-10)] // CAS 카메라(0)가 계산하기 전에 리그를 옮김
public class CameraController : MonoBehaviour
{
    [Header("수직 각도 제한")]
    public float MinPitch = -30f;
    public float MaxPitch = 60f;

    public Camera MainCamera { get; private set; }
    public Camera WorldUICamera { get; private set; }
    public float Distance { get; private set; } = float.MaxValue; // 지금 카메라 거리 (중심점 기준, 벽에 줄어든 값) — CameraEffect가 연출 전 값으로 갱신
    public void SetDistance(float distance) { Distance = distance; }

    private CharacterCamera CasCamera; // Camera_Main의 CAS 카메라
    private float Yaw;
    private float Pitch;

    // 카메라 준비 — 찾은 카메라 저장 (SceneController_Camera가 호출)
    public void Init(Camera mainCamera, Camera worldUICamera)
    {
        MainCamera    = mainCamera;
        WorldUICamera = worldUICamera;
        CasCamera     = mainCamera.GetComponent<CharacterCamera>();
        if (CasCamera == null) Debug.LogError("[CameraController] Camera_Main에 CharacterCamera 없음");
    }

    private void LateUpdate()
    {
        Transform target = Mgr_Camera.Inst.Target;
        if (target == null) return;

        // 리그는 대상의 발 위치 (CameraTarget의 부모 = 플레이어) — 높이는 CAS 카메라 자세가 가짐
        transform.SetPositionAndRotation(target.parent != null ? target.parent.position : target.position, Quaternion.identity);

        if (CasCamera == null || Character_Player.Inst == null) return;
        CasCamera.isAiming    = Character_Player.Inst.Animator.IsAim;
        CasCamera.isCrouching = Character_Player.Inst.Movement.StanceType == EStanceType.Crouch;
    }

    public void Rotate(Vector2 look)
    {
        Yaw   += look.x * Mgr_Camera.Inst.SensitivityX;
        Pitch -= look.y * Mgr_Camera.Inst.SensitivityY;
        Pitch  = Mathf.Clamp(Pitch, MinPitch, MaxPitch);

        if (CasCamera == null) return;
        CasCamera.yawInput   = Yaw;
        CasCamera.pitchInput = Pitch;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Camera cam = GetComponentInChildren<Camera>();
        if (cam == null) return;

        Vector3 pivotPos  = transform.position;
        Vector3 localCamPos = cam.transform.localPosition;
        float   radius    = localCamPos.magnitude;
        float   yaw       = transform.eulerAngles.y;

        // MinPitch / MaxPitch 각도에서의 카메라 실제 위치
        Vector3 minCamPos = pivotPos + Quaternion.Euler(MinPitch, yaw, 0f) * localCamPos;
        Vector3 maxCamPos = pivotPos + Quaternion.Euler(MaxPitch, yaw, 0f) * localCamPos;

        Vector3 fromDir   = (minCamPos - pivotPos).normalized;
        Vector3 arcNormal = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

        // 카메라 이동 범위 3D 구
        Gizmos.color = new Color(1f, 1f, 1f, 0.1f);
        Gizmos.DrawWireSphere(pivotPos, radius);

        // 카메라가 이동하는 범위 호(arc)
        UnityEditor.Handles.color = new Color(1f, 1f, 1f, 0.6f);
        UnityEditor.Handles.DrawWireArc(pivotPos, arcNormal, fromDir, MaxPitch - MinPitch, radius);

        // 상단 한계 수평 원 (MinPitch 위도선)
        Vector3 minCircleCenter = new Vector3(pivotPos.x, minCamPos.y, pivotPos.z);
        float   minCircleRadius = Vector3.ProjectOnPlane(minCamPos - pivotPos, Vector3.up).magnitude;
        UnityEditor.Handles.color = Color.yellow;
        UnityEditor.Handles.DrawWireDisc(minCircleCenter, Vector3.up, minCircleRadius);

        // 하단 한계 수평 원 (MaxPitch 위도선)
        Vector3 maxCircleCenter = new Vector3(pivotPos.x, maxCamPos.y, pivotPos.z);
        float   maxCircleRadius = Vector3.ProjectOnPlane(maxCamPos - pivotPos, Vector3.up).magnitude;
        UnityEditor.Handles.color = Color.yellow;
        UnityEditor.Handles.DrawWireDisc(maxCircleCenter, Vector3.up, maxCircleRadius);
    }
#endif
}
