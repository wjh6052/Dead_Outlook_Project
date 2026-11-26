using UnityEngine;

public class Mgr_Camera : MonoBehaviour
{
    [Header("감도")]
    public float SensitivityX = 1f;
    public float SensitivityY = 1f;

    [Header("커서 잠금")]
    [field: SerializeField] public bool IsCursorLocked { get; private set; }


    // 카메라 등록 — SceneController_Camera.C_SceneSetUp에서 호출
    public CameraController CameraController { get; private set; }
    public void RegisterCamera(CameraController cameraController) { CameraController = cameraController; }

    // 카메라 연출 등록 — SceneController_Camera.C_SceneSetUp에서 호출
    public CameraEffect Effect { get; private set; }
    public void RegisterEffect(CameraEffect effect) { Effect = effect; }


    public SceneController_Camera SceneCamera { get; private set; } // 카메라 씬 컨트롤러
    public void SetSceneCamera(SceneController_Camera scene) { SceneCamera = scene; }


    // 카메라가 따라갈 대상 설정
    [field: Tooltip("카메라가 따라가는 대상")]
    [field: SerializeField] public Transform Target { get; private set; }

    // 대상 저장 — 플레이어 것이면 플레이어의 카메라 위치(CameraOffset) 적용 → 카메라 위치는 CameraController가 가짐 (대상 저장만)
    public void SetTarget(Transform target)
    {
        Target = target;
    }



    public static Mgr_Camera Inst { get; private set; }

    // 싱글톤 등록 + 커서 잠금
    private void Awake()
    {
        Inst = this;
        SetCursorLock(true);
    }

    // 커서 잠금 (true: 숨김 / false: 표시)
    public void SetCursorLock(bool isLocked)
    {
        Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !isLocked;

        IsCursorLocked = isLocked;
    }
}
