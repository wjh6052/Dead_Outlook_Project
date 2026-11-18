using System.Collections;
using UnityEngine;

public enum EPlayState
{
    Play,    // 조작 가능
    UI,      // UI 열림
    Build,   // 설치 모드
    Grabbed, // 잡힘
    Dead     // 사망
}

public class Mgr_PlayerController : MonoBehaviour
{
    [field: Tooltip("플레이어 조작 상태")]
    [field: SerializeField] public EPlayState PlayState { get; private set; } = EPlayState.Play;

    [SerializeField] private float InteractRange = 5f; // 상호작용 최대 거리
    private Interactable FocusedInteractable;          // 현재 레이에 감지된 상호작용 오브젝트

    public InventoryData OpenedBox { get; private set; } // 지금 열어 둔 상자 칸 (메뉴가 닫히면 null) — UI_Inventory가 읽어서 표시

    [SerializeField] private float BuildRange = 8f; // 설치 최대 거리 (카메라 기준)

    

    public static Mgr_PlayerController Inst { get; private set; }

    private void Awake()
    {
        Inst = this;
    }

    private void Update()
    {
        if (Character_Player.Inst == null) return; // 플레이어 생성 전

        bool canControl = Mgr_Game.Inst.GameState == EGameState.Play
                       && (PlayState == EPlayState.Play || PlayState == EPlayState.Build); // 이동 가능한 상태

        if (canControl)
        {
            // 카메라 움직임
            Mgr_Camera.Inst.CameraController.Rotate(Mgr_Input.Inst.Look);

            Character_Player.Inst.Movement.MoveInput    = Mgr_Input.Inst.Move;
            Character_Player.Inst.Movement.bJump        = Mgr_Input.Inst.Jump;
            Character_Player.Inst.Movement.bAim         = PlayState == EPlayState.Play && Mgr_Input.Inst.Aim; // 조준은 Play에서만
            Character_Player.Inst.Movement.bRunInput    = Mgr_Input.Inst.Run;
            Character_Player.Inst.Movement.bCrouchInput = Mgr_Input.Inst.Crouch;

            if (PlayState == EPlayState.Play)       UpdateInteractables(); // 상호작용 감지는 Play에서만
            else if (PlayState == EPlayState.Build) UpdateBuildLookPoint(); // 설치 지점 감지는 Build에서만
        }
        else
        {
            // Play가 아닐 때(UI·잡힘·사망·로딩) 마지막 입력이 남아 계속 움직이지 않도록 입력 없음으로 전달
            Character_Player.Inst.Movement.MoveInput = Vector2.zero;
            Character_Player.Inst.Movement.bAim      = false;
            Character_Player.Inst.Movement.bRunInput = false;
        }
    }


    #region 입력 — 공통

    // 회전 / Mgr_Input에서 R키를 눌렀을 경우 호출 — 조작 상태에 따라 나눠 보냄
    public void OnRotate()
    {
        switch (PlayState)
        {
            case EPlayState.UI:    OnRotateItem();  break; // 인벤토리 — 드래그 중인 아이템 회전
            case EPlayState.Build: OnRotateBuild(); break; // 설치 모드 — 설치물 회전
        }
    }

    // 좌클릭 / Mgr_Input에서 마우스 좌클릭 시 호출 — 조작 상태에 따라 나눠 보냄
    public void OnLeftClick()
    {
        switch (PlayState)
        {
            case EPlayState.Play:  OnAttack();       break; // 공격
            case EPlayState.Build: OnConfirmBuild(); break; // 설치 모드 — 설치 확정
        }
    }

    // 우클릭 / Mgr_Input에서 마우스 우클릭을 눌렀을 때 호출 — 조작 상태에 따라 나눠 보냄
    public void OnRightClick()
    {
        switch (PlayState)
        {
            case EPlayState.Build: OnBuildMode(false); break; // 설치 모드 — 취소
        }
    }

    #endregion



    #region 입력 — UI

    // 인벤토리 창 열기/닫기 Mgr_Input에서 Tab키를 눌렀을 경우 호출
    public void OnInventory()
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play) return; // 로딩 중이면 무시

        switch (PlayState)
        {
            case EPlayState.Play:
                {
                    Mgr_UI.Inst.OnInventory(true);
                    SetPlayState(EPlayState.UI);
                }
                break;
            case EPlayState.UI:
                {
                    Mgr_UI.Inst.OnInventory(false);
                    SetPlayState(EPlayState.Play);
                }
                break;
            case EPlayState.Build:
                {
                    OnBuildMode(false);                            // 설치 모드 취소 (Build → Play)
                    Mgr_UI.Inst.OnInventory(true, EMenuTab.Craft); // 제작 탭으로 메뉴 열기
                    SetPlayState(EPlayState.UI);
                }
                break;
            case EPlayState.Grabbed:
            case EPlayState.Dead:
                {

                }
                break;
        }


    }

    // 아이템 회전 / OnRotate에서 UI일 때 호출
    private void OnRotateItem()
    {
        if (PlayState == EPlayState.UI) // 메뉴가 열린 조작 상태일 때만
        {
            Mgr_UI.Inst.OnRotateItem();
        }
    }

    #endregion



    #region 입력 — 설치 모드

    // 설치 모드 켜기/끄기 — 은신처에서만, 켤 때 종류(설치 · 해체)와 설치할 상자를 받음 (UI_Craft의 제작 · 해체 버튼, 우클릭 · Tab 취소에서 호출)
    public void OnBuildMode(bool isOn, EBuildType buildType = EBuildType.Install, EHideoutBoxType? boxType = null)
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play) return;          // 로딩 중이면 무시
        if (!Mgr_Hideout.Inst.CanBuildHere) return; // 은신처가 아니면 무시
        MapController_Hideout hideout = (MapController_Hideout)Mgr_Map.Inst.CurrentMap;

        if (isOn && PlayState == EPlayState.Play) // 켜기 — Play에서만
        {
            if (FocusedInteractable != null) { FocusedInteractable.OnLoseFocus(); FocusedInteractable = null; } // 상호작용 포커스 해제
            if (!Mgr_Hideout.Inst.StartBuild(buildType, boxType)) return; // 시작 못 하면 켜지 않음
            SetPlayState(EPlayState.Build);
            Mgr_UI.Inst.ShowBuildGuide(buildType); // 키 안내 표시
        }
        else if (!isOn && PlayState == EPlayState.Build) // 끄기 — Build에서만
        {
            hideout.SetBuildLookPoint(null); // 바라보는 칸 지우기
            Mgr_Hideout.Inst.EndBuild();
            SetPlayState(EPlayState.Play);
            Mgr_UI.Inst.HideBuildGuide(); // 키 안내 삭제
        }
    }

    // 상자 열기 — 열린 상자를 기억하고 메뉴 열기 (Interactable_Box/Interact에서 호출)
    public void OpenBox(InventoryData box)
    {
        if (PlayState != EPlayState.Play) return; // 메뉴를 열 수 있을 때만

        OpenedBox = box; // 메뉴보다 먼저 — UI_Inventory/Init이 읽어서 상자 칸 표시
        OnInventory();
        if (PlayState != EPlayState.UI) OpenedBox = null; // 메뉴가 안 열렸으면 취소
    }

    // 아이템 사용 — 사용 시작에 성공하면 메뉴 닫기, from은 아이템이 있는 칸 (UI_ContextMenu의 사용 버튼에서 호출)
    public void UseItem(Item item, InventoryData from)
    {
        if (Character_Player.Inst.UseItem(item, from)) OnInventory();
    }

    // 제작 시작 — 재료 확인만 하고 메뉴 닫은 뒤 설치 모드 (재료는 설치 확정 때 소모, UI_Craft의 제작 버튼에서 호출)
    public void StartCraft(FRecipe recipe)
    {
        if (!Mgr_Hideout.Inst.CanCraft(recipe.Result, out string error))
        {
            Mgr_UI.Inst.ShowSystemMessage(error); // 재료 부족 등 이유 표시
            return;
        }

        OnInventory(); // 메뉴 닫기 — 설치 모드는 Play 상태에서만 켜짐
        OnBuildMode(true, EBuildType.Install, recipe.BoxType);
    }

    // 해체 시작 — 메뉴 닫은 뒤 해체 모드 (빈 상자만 해체, UI_Craft의 해체 버튼에서 호출)
    public void StartDemolish()
    {
        OnInventory(); // 메뉴 닫기 — 설치 모드는 Play 상태에서만 켜짐
        OnBuildMode(true, EBuildType.Demolish);
    }

    // 설치물 회전 / OnRotate에서 Build일 때 호출
    private void OnRotateBuild()
    {
        Mgr_Hideout.Inst.RotateBuild(); // 90도 회전
    }

    // 설치 확정 / OnLeftClick에서 Build일 때 호출
    private void OnConfirmBuild()
    {
        bool success = Mgr_Hideout.Inst.ConfirmBuild(out string error);
        if (!string.IsNullOrEmpty(error)) Mgr_UI.Inst.ShowSystemMessage(error); // 실패 이유 화면에 표시
        if (success) OnBuildMode(false); // 설치되면 설치 모드 끄기
    }

    #endregion



    #region 입력 — 행동

    // 상호작용 / Mgr_Input에서 F를 눌렀을 경우 호출
    public void OnInteractable()
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Play) return; // UI · 잡힘 등 조작 불가 상태면 무시

        if (FocusedInteractable != null)
        {
            //Debug.Log(FocusedInteractable.gameObject.name);

            FocusedInteractable.Interact();
        }
    }


    // 무기 슬롯 선택 / Mgr_Input에서 1·2·3키를 눌렀을 경우 호출
    public void OnWeaponSlot(int slot)
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Play) return;
        Character_Player.Inst.OnWeaponSlot(slot);
    }

    // 공격 / OnLeftClick에서 Play일 때 호출
    private void OnAttack()
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Play) return;
        Character_Player.Inst.Attack();
    }

    #endregion



    #region 상태

    // 플레이어 고정 · 해제
    public void SetFreeze(bool isFrozen)
    {
        if (Character_Player.Inst == null) return; // 플레이어 없음
        Character_Player.Inst.Movement.SetFreeze(isFrozen);
    }

    // 조작 상태 변경 — UI면 커서 표시, 나머지는 잠금
    public void SetPlayState(EPlayState newPlayState)
    {
        PlayState = newPlayState;
        Mgr_Camera.Inst.SetCursorLock(PlayState != EPlayState.UI);
        if (PlayState != EPlayState.UI) OpenedBox = null; // 메뉴가 닫히면 열린 상자도 닫힘
    }

    #endregion



    #region 상호작용 감지

    // 시야 상태 갱신 + 레이캐스트 포커스 탐색
    private void UpdateInteractables()
    {
        Camera cam = Mgr_Camera.Inst.CameraController.MainCamera;
        Plane[] frustumPlanes = GeometryUtility.CalculateFrustumPlanes(cam);

        foreach (Interactable interactable in Interactable.All)
            interactable.UpdateViewState(cam, frustumPlanes);

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Interactable hit = null;
        float minDist = float.MaxValue;

        foreach (RaycastHit hitInfo in Physics.RaycastAll(ray, InteractRange))
        {
            Interactable interactable = hitInfo.collider.GetComponentInParent<Interactable>();
            if (interactable == null || interactable.IsDisabled) continue;
            if (hitInfo.distance >= minDist) continue;

            minDist = hitInfo.distance;
            hit = interactable;
        }

        if (hit != FocusedInteractable)
        {
            if (FocusedInteractable != null) FocusedInteractable.OnLoseFocus();
            FocusedInteractable = hit;
            if (FocusedInteractable != null) FocusedInteractable.OnFocus();
        }
    }

    #endregion



    #region 설치 지점 감지

    // 화면 가운데 레이저가 바닥(y = 0)과 만나는 지점 찾기
    private void UpdateBuildLookPoint()
    {
        if (!(Mgr_Map.Inst.CurrentMap is MapController_Hideout hideout)) return; // 은신처가 아니면 무시

        // 화면 가운데에서 레이저 생성 (상호작용과 같은 방식)
        Camera cam = Mgr_Camera.Inst.CameraController.MainCamera;
        Ray    ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        // 바닥 평면과 만나는 지점 — 위를 보거나 설치 거리보다 멀면 null
        Plane floor = new Plane(Vector3.up, 0f); // 은신처 바닥 (y = 0 가정)
        Vector3? point = null;
        if (floor.Raycast(ray, out float dist) && dist <= BuildRange) point = ray.GetPoint(dist);

        // 만나는 점 전달 (칸 계산은 MapController_Hideout에서)
        hideout.SetBuildLookPoint(point);
    }

    #endregion





#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;
        if (Mgr_Camera.Inst?.CameraController?.MainCamera == null) return;

        Camera cam = Mgr_Camera.Inst.CameraController.MainCamera;
        Ray    ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        // 감지됐으면 초록, 아니면 빨강
        Gizmos.color = FocusedInteractable != null ? Color.green : Color.red;
        Gizmos.DrawRay(ray.origin, ray.direction * InteractRange);
    }
#endif
}
