using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Mgr_Input : MonoBehaviour
{
    public Vector2 Move;
    public Vector2 Look;
    public bool    Jump;
    public bool    Aim;
    public bool    Run;
    public bool    Crouch;
    public bool    Interact; // F를 누르고 있는지 (누르고 있기 상호작용)

    private PlayerInput Input;
    public static Mgr_Input Inst { get; private set; }


    // 싱글톤 등록 — 입력 준비는 Mgr_Game이 C_InputMgrSetUp으로 실행
    void Awake()
    {
        Inst = this;
    }

    // 준비 — PlayerInput · 입력 액션 확인, 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기)
    public IEnumerator C_InputMgrSetUp(System.Action<bool> onComplete)
    {
        // PlayerInput 확인 — 없으면 알림 후 키 입력 시 게임 종료
        Input = GetComponent<PlayerInput>();
        if (Input == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("입력 준비 실패 — PlayerInput 없음 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // 입력 액션 확인 — 연결이 없으면 Resources에서 불러오고, 그래도 없으면 알림 후 키 입력 시 게임 종료
        if (Input.actions == null) Input.actions = Resources.Load<InputActionAsset>("Input/InputSystem");
        if (Input.actions == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton("입력 준비 실패 — 입력 액션 없음 (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        // 시계 보기 · 둘러보기 외의 입력을 누르면 시계 끄기 — 다른 행동을 하면 그만 봄
        foreach (InputAction action in Input.actions)
        {
            if (action.name == "Look" || action.name == "Watch") continue;
            action.performed += _ => Mgr_PlayerController.Inst.StopWatch();
        }

        onComplete?.Invoke(true);
    }
    #region InputSystem
    void OnMove(InputValue value)        => Move   = value.Get<Vector2>();
    void OnLook(InputValue value)        => Look   = value.Get<Vector2>();
    void OnJump(InputValue value)        { if (!IsTyping) Jump = value.isPressed; }
    void OnAim(InputValue value)
    {
        Aim = value.isPressed;
        if (Aim) Mgr_PlayerController.Inst.OnRightClick(); // 누른 순간만
    }
    void OnRun(InputValue value)         => Run    = value.isPressed;
    void OnCrouch(InputValue value)      { if (!IsTyping) Crouch = value.isPressed; }

    void OnInventory(InputValue value)   { if (!IsTyping) Mgr_PlayerController.Inst.OnInventory(); }
    void OnInteractable(InputValue value)
    {
        Interact = value.isPressed && !IsTyping;
        if (Interact) Mgr_PlayerController.Inst.OnInteractable(); // 누른 순간만
    }
    void OnRotateItem(InputValue value)  { if (!IsTyping) Mgr_PlayerController.Inst.OnRotate(); }

    void OnWeaponSlot1(InputValue value) { if (!IsTyping) Mgr_PlayerController.Inst.OnWeaponSlot(1); }
    void OnWeaponSlot2(InputValue value) { if (!IsTyping) Mgr_PlayerController.Inst.OnWeaponSlot(2); }
    void OnWeaponSlot3(InputValue value) { if (!IsTyping) Mgr_PlayerController.Inst.OnWeaponSlot(3); }
    void OnWeaponSlot4(InputValue value) { if (!IsTyping) Mgr_PlayerController.Inst.OnWeaponSlot(4); }

    void OnAttack(InputValue value)      => Mgr_PlayerController.Inst.OnLeftClick();
    void OnWatch(InputValue value)       { if (!IsTyping) Mgr_PlayerController.Inst.OnWatch(); }
    #endregion

    // 입력칸에 글자를 치는 중인지 — 이때는 키보드 단축키(Tab · F · R · 숫자 등) 무시 (마우스는 그대로)
    private bool IsTyping
    {
        get
        {
            if (EventSystem.current == null) return false;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null) return false;

            TMP_InputField field = selected.GetComponent<TMP_InputField>();
            return field != null && field.isFocused;
        }
    }
}
