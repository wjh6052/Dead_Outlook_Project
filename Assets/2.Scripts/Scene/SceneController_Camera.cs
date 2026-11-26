using System.Collections;
using UnityEngine;

// 카메라 씬 컨트롤러 — CameraController를 준비해 Mgr_Camera에 전달
public class SceneController_Camera : SceneController
{
    private CameraController CameraController; // 같은 씬에서 찾은 카메라 컨트롤러


    #region 등록

    // Mgr_Camera에 등록 — Start에서 호출
    protected override void RegisterToMgr()
    {
        Mgr_Camera.Inst.SetSceneCamera(this);
    }

    #endregion


    #region 준비

    // 준비 작업 — 결과를 onComplete로 전달
    public override IEnumerator C_SceneSetUp(System.Action<bool> onComplete)
    {
        bool success = true;

        // 같은 씬에서 CameraController 찾기
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            CameraController = root.GetComponentInChildren<CameraController>(true);
            if (CameraController != null) break;
        }
        if (CameraController == null)
        {
            success = false;
            yield return Mgr_Game.Inst.C_WaitAnyButton("카메라 준비 실패 — 같은 씬에 CameraController 없음 (아무 키나 눌러 종료)"); // 로딩창에 알림
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // CameraController의 자식 카메라 찾기 — 메인 카메라
        Camera mainCamera = CameraController.transform.Find("Camera_Main")?.GetComponent<Camera>();
        if (mainCamera == null)
        {
            success = false;
            yield return Mgr_Game.Inst.C_WaitAnyButton("카메라 준비 실패 — Camera_Main 없음 (아무 키나 눌러 종료)"); // 로딩창에 알림
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // CameraController의 자식 카메라 찾기 — 월드 UI 카메라
        Camera worldUICamera = CameraController.transform.Find("Camera_WorldUI")?.GetComponent<Camera>();
        if (worldUICamera == null)
        {
            success = false;
            yield return Mgr_Game.Inst.C_WaitAnyButton("카메라 준비 실패 — Camera_WorldUI 없음 (아무 키나 눌러 종료)"); // 로딩창에 알림
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // CameraController와 같은 오브젝트의 카메라 연출 찾기
        CameraEffect cameraEffect = CameraController.GetComponent<CameraEffect>();
        if (cameraEffect == null)
        {
            success = false;
            yield return Mgr_Game.Inst.C_WaitAnyButton("카메라 준비 실패 — CameraEffect 없음 (아무 키나 눌러 종료)"); // 로딩창에 알림
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        CameraController.Init(mainCamera, worldUICamera); // 카메라 저장 · 위치 적용 (위치는 Mgr_Camera/SetTarget에서 → CameraController.CameraOffset)
        Mgr_Camera.Inst.RegisterCamera(CameraController); // Mgr_Camera에 카메라 등록
        Mgr_Camera.Inst.RegisterEffect(cameraEffect);     // Mgr_Camera에 카메라 연출 등록

        onComplete?.Invoke(success);
    }

    #endregion


    #region 해제

    // Mgr_Camera에서 해제
    protected override void UnregisterFromMgr()
    {
        if (Mgr_Camera.Inst != null) Mgr_Camera.Inst.SetSceneCamera(null); // 종료 시 매니저가 먼저 사라질 수 있음
    }

    #endregion
}
