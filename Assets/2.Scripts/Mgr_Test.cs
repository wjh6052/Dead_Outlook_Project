using System.Reflection;
using KINEMATION.CharacterAnimationSystem.Scripts.Runtime.Core;
using UnityEngine;
using UnityEngine.InputSystem;

public class Mgr_Test : MonoBehaviour
{
    bool IsTestOn = false;
    public static Mgr_Test Inst { get; private set; }

    [field: Header("어드민")]
    [field: Tooltip("켜면 메뉴에 테스트 탭 표시 (아이템 지급 등)")]
    [field: SerializeField] public bool IsAdmin { get; private set; }

    [Header("테스트 시작")]
    [Tooltip("켜면 게임 시작 때 은신처 대신 Test_Scene으로 바로 들어가고 일차 · 시각 연출을 건너뜀")]
    [SerializeField] private bool IsTestStart = false;

    public static bool IsAdminOn     => Inst != null && Inst.IsAdmin;     // 어드민 기능 사용 — Mgr_Test가 없으면 false
    public static bool IsTestStartOn => Inst != null && Inst.IsTestStart; // 테스트 씬으로 바로 시작 — Mgr_Test가 없으면 false

    private static readonly FieldInfo  CasGlobalWeight = typeof(ProceduralAnimationComponent).GetField("globalWeight", BindingFlags.Instance | BindingFlags.NonPublic); // 인스펙터의 전체 강도
    private static readonly MethodInfo CasOnValidate   = typeof(ProceduralAnimationComponent).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);  // 강도를 출력에 반영


    private void Awake()
    {
        Inst = this;
        IsTestOn = false;
    }

    // 씬 시작 — Mgr_Game/C_GameStart가 로딩을 마친 뒤 호출 (테스트용 초기 작업)
    public void OnSceneStart()
    {
        IsTestOn = true; // 로딩이 끝났으니 테스트 키 사용
    }

    void Update()
    {
        if (!IsTestOn) return; // 테스트 키 꺼짐

        // T — CAS 켜기 · 끄기
        if (Keyboard.current.tKey.wasPressedThisFrame)
            ToggleCas();
    }

    // 플레이어 모델의 CAS 절차적 보정 켜기 · 끄기 — 모델을 바꾸면 새 모델은 켜진 상태로 시작
    private void ToggleCas()
    {
        if (Character_Player.Inst == null) return;

        ProceduralAnimationComponent cas = Character_Player.Inst.GetComponentInChildren<ProceduralAnimationComponent>();
        if (cas == null || CasGlobalWeight == null || CasOnValidate == null)
        {
            Debug.LogWarning("[Mgr_Test] CAS 컴포넌트 또는 전체 강도를 찾지 못함");
            return;
        }

        bool isOn = (float)CasGlobalWeight.GetValue(cas) < 0.5f; // 지금 꺼져 있으면 켬
        CasGlobalWeight.SetValue(cas, isOn ? 1f : 0f);
        CasOnValidate.Invoke(cas, null);

        Mgr_UI.Inst.ShowSystemMessage(isOn ? "CAS 켬" : "CAS 끔");
    }

}
