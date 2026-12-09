using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EPlayState
{
    Play,    // 조작 가능
    UI,      // UI 열림
    Build,   // 설치 모드
    Grabbed, // 잡힘
    Assassinate, // 암살 중
    Dead,    // 사망
    Sleep    // 잠자는 중 (PlayerSleep)
}

// 무기 종류별 암살 위치 — 페어 애니메이션 배치 기준
[System.Serializable]
public struct FAssassinateDistance
{
    [Tooltip("무기 종류 — 손에 든 근접 무기 (없으면 Fist)")]
    public EWeaponMeleeType WeaponType; // 무기 종류
    [Tooltip("암살할 때 플레이어가 설 좀비 등 뒤 거리 (m) — 언리얼 배치의 두 캐릭터 간격")]
    public float            Distance;   // 플레이어가 설 등 뒤 거리 (m)
}

public class Mgr_PlayerController : MonoBehaviour
{
    [field: Tooltip("플레이어 조작 상태")]
    [field: SerializeField] public EPlayState PlayState { get; private set; } = EPlayState.Play;

    [Tooltip("상호작용 최대 거리 (m) — Player/CameraTarget 기준, 화면 가운데 레이저에 맞은 지점까지")]
    [SerializeField] private float InteractRange = 5f; // 상호작용 최대 거리
    private const float InteractBlockTolerance = 0.05f; // 막는 콜라이더보다 이만큼 뒤에 맞은 대상까지 허용 (가구 면과 상자 면이 겹칠 때, m)
    private Interactable FocusedInteractable;          // 현재 레이에 감지된 상호작용 오브젝트
    private Interactable HoldTarget;                   // F를 누르고 있는 대상 (누르고 있기 상호작용, 없으면 null)
    private float        HoldTimer;                    // 누르고 있은 시간 (초)
    public Interactable_EscapeZone CurrentEscapeZone { get; private set; } // 플레이어가 들어가 있는 탈출 구역 (없으면 null)
    public void SetEscapeZone(Interactable_EscapeZone zone) => CurrentEscapeZone = zone;

    public bool IsWatching { get; private set; } // 손목시계를 보는 중 — 다른 행동을 하면 꺼짐
    [Tooltip("손목시계를 다 올리는 시간 (초) — 이 시간 뒤 시간 UI 표시 (CheckWatch_Start 길이)")]
    [SerializeField] private float WatchRaiseTime = 1.5f;
    [Tooltip("시계 보는 중 카메라를 이만큼(도) 돌리면 그만 봄 — 그보다 작은 움직임은 무시")]
    [SerializeField] private float WatchCancelTurnAngle = 15f;
    private float WatchTurnAngle; // 시계 보는 동안 돌린 카메라 각도 합 (도)
    private Coroutine ShowWatchRoutine; // 팔을 다 올린 뒤 시간 UI 띄우기 (기다리는 중이 아니면 null)

    public InventoryData OpenedBox { get; private set; } // 지금 열어 둔 상자 칸 (메뉴가 닫히면 null) — UI_Inventory가 읽어서 표시
    private ELootSoundType OpenedBoxSound;    // 열어 둔 상자의 여닫기 소리 종류 (닫는 소리용)
    private Vector3        OpenedBoxPosition; // 열어 둔 상자 위치 (닫는 소리용)
    public InventoryComponent_Zombie OpenedZombie { get; private set; } // 지금 뒤지는 좀비 인벤토리 (메뉴가 닫히면 null) — UI_Inventory가 읽어서 표시
    public Interactable_Hideout_WaterPurifier OpenedWaterPurifier { get; private set; } // 지금 열어 둔 정수기 (메뉴가 닫히면 null) — UI_Inventory가 읽어서 표시
    [Tooltip("은신처 설치 최대 거리 (m) — 카메라에서 바닥까지, 이보다 멀면 설치 칸을 고르지 않음")]
    [SerializeField] private float BuildRange = 8f; // 설치 최대 거리 (카메라 기준)

    [Header("암살")]
    [Tooltip("무기 종류별 암살할 때 플레이어가 설 등 뒤 거리 (m) — 언리얼 페어 애니메이션 배치 기준, 목록에 없는 무기는 암살 불가 (왼손 · 오른손 같은 거리)")]
    [SerializeField] private List<FAssassinateDistance> AssassinateDistances = new List<FAssassinateDistance>
    {
        new FAssassinateDistance { WeaponType = EWeaponMeleeType.TwoHand_Blunt, Distance = 1.2475f },
        new FAssassinateDistance { WeaponType = EWeaponMeleeType.Blunt_Weapon,  Distance = 1.40196f },
        new FAssassinateDistance { WeaponType = EWeaponMeleeType.Knife,         Distance = 1.148147f },
    };

    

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
            if (IsWatching) // 시계 보는 중 — 돌리지 않고 각도만 모아서 많이 돌리면 시계 끄기
            {
                Vector2 look = Mgr_Input.Inst.Look;
                WatchTurnAngle += new Vector2(look.x * Mgr_Camera.Inst.SensitivityX, look.y * Mgr_Camera.Inst.SensitivityY).magnitude;
                if (WatchTurnAngle > WatchCancelTurnAngle) StopWatch();
            }
            else Mgr_Camera.Inst.CameraController.Rotate(Mgr_Input.Inst.Look);

            Character_Player.Inst.Movement.MoveInput    = Mgr_Input.Inst.Move;
            Character_Player.Inst.Movement.bJump        = Mgr_Input.Inst.Jump;
            Character_Player.Inst.Movement.bAim         = PlayState == EPlayState.Play && Mgr_Input.Inst.Aim // 조준은 Play에서만
                                                          && Character_Player.Inst.CurrentWeapon != null;     // 맨손이면 우클릭해도 자세 그대로
            Character_Player.Inst.Movement.bRunInput    = Mgr_Input.Inst.Run;
            Character_Player.Inst.Movement.bCrouchInput = Mgr_Input.Inst.Crouch;

            if (PlayState == EPlayState.Play)       UpdateInteractables(); // 상호작용 감지는 Play에서만
            else if (PlayState == EPlayState.Build) UpdateBuildLookPoint(); // 설치 지점 감지는 Build에서만
        }
        else if (!Character_Player.Inst.Sleep.IsWalking) // 잠자리로 걸어가는 중이면 PlayerSleep이 입력을 넣음
        {
            // Play가 아닐 때(UI·잡힘·사망·로딩) 마지막 입력이 남아 계속 움직이지 않도록 입력 없음으로 전달
            Character_Player.Inst.Movement.MoveInput = Vector2.zero;
            Character_Player.Inst.Movement.bAim      = false;
            Character_Player.Inst.Movement.bRunInput = false;
        }

        UpdateHold(); // 누르고 있기 상호작용 — 진행 · 취소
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
            case EPlayState.Grabbed: OnStruggle();   break; // 잡힘 — 힘겨루기 연타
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
                    if (Character_Player.Inst != null && Character_Player.Inst.IsFocusing) return; // 집중 중에는 열지 않음
                    Mgr_UI.Inst.OnInventory(true);
                    SetPlayState(EPlayState.UI);
                }
                break;
            case EPlayState.UI:
                {
                    Mgr_UI.Inst.OnInventory(false);
                    SetPlayState(EPlayState.Play);
                    Mgr_Game.Inst.AutoSave(); // 메뉴를 닫으면 은신처 저장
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
            case EPlayState.Assassinate:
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

    // 설치 모드 켜기/끄기 — 은신처에서만, 켤 때 종류(설치 · 해체 · 이동)와 설치할 상자를 받음 (UI_Craft의 제작 · 해체 · 이동 버튼, 우클릭 · Tab 취소에서 호출)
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
    // sound · position : 여닫기 소리 종류 · 상자 위치
    public void OpenBox(InventoryData box, ELootSoundType sound, Vector3 position)
    {
        if (PlayState != EPlayState.Play) return; // 메뉴를 열 수 있을 때만

        OpenedBox = box; // 메뉴보다 먼저 — UI_Inventory/Init이 읽어서 상자 칸 표시
        OnInventory();
        if (PlayState != EPlayState.UI) { OpenedBox = null; return; } // 메뉴가 안 열렸으면 취소

        OpenedBoxSound    = sound;
        OpenedBoxPosition = position;
        Mgr_Sound.Inst.PlayLoot(sound, true, position); // 여는 소리
    }

    // 좀비 뒤지기 — 뒤지는 좀비를 기억하고 메뉴 열기 (Interactable_Zombie/Interact에서 호출)
    public void OpenZombie(InventoryComponent_Zombie zombie)
    {
        if (PlayState != EPlayState.Play) return; // 메뉴를 열 수 있을 때만

        OpenedZombie = zombie; // 메뉴보다 먼저 — UI_Inventory/Init이 읽어서 좀비 패널 표시
        OnInventory();
        if (PlayState != EPlayState.UI) { OpenedZombie = null; return; } // 메뉴가 안 열렸으면 취소

        Mgr_Sound.Inst.PlayAt(ESoundType.CorpseSearch, zombie.transform.position); // 뒤지는 소리
    }

    // 정수기 열기 — 열린 정수기를 기억하고 메뉴 열기 (Interactable_Hideout_WaterPurifier/Interact에서 호출)
    public void OpenWaterPurifier(Interactable_Hideout_WaterPurifier purifier)
    {
        if (PlayState != EPlayState.Play) return; // 메뉴를 열 수 있을 때만

        OpenedWaterPurifier = purifier; // 메뉴보다 먼저 — UI_Inventory/Init이 읽어서 정수기 패널 표시
        OnInventory();
        if (PlayState != EPlayState.UI) OpenedWaterPurifier = null; // 메뉴가 안 열렸으면 취소
    }

    // 출격 지도 열기 — 지도 화면 표시 후 UI 상태 (닫기는 Tab · 닫기 버튼 → OnInventory, Interactable_Deploy/Interact에서 호출)
    public void OpenDeployMap()
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Play) return; // 조작 가능할 때만

        Mgr_UI.Inst.ShowWorldMap();
        SetPlayState(EPlayState.UI);
    }

    // 지도 없이 바로 출격 확인 창 열기 — 어드민 꺼진 상태의 은신처 출격 문 (Interactable_Deploy/Interact에서 호출)
    public void RequestDeployDirect(EScene scene)
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Play) return;

        SetPlayState(EPlayState.UI);
        Mgr_UI.Inst.ShowConfirmWindow(
            "출격",
            $"{Mgr_Map.GetMapName(scene)}(으)로 출격하시겠습니까?",
            () => Mgr_Game.Inst.ChangeScene(scene),
            "출격",
            "취소",
            () => { if (PlayState == EPlayState.UI) SetPlayState(EPlayState.Play); }
        );
    }

    // 출격 요청 — 확인 창 후 맵 전환, 지금 있는 맵이면 한 번 더 확인 (지도가 열린 UI 상태에서만, UI_WorldMapBtn에서 호출)
    public void RequestDeploy(EScene scene)
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.UI) return; // 로딩 중 · 지도 닫힘이면 무시

        System.Action deploy = () => Mgr_Game.Inst.ChangeScene(scene); // 메뉴 닫기 · 조작 초기화는 Mgr_Game/C_ChangeScene

        bool sameMap = Mgr_Map.Inst.CurrentMap != null && Mgr_Map.Inst.CurrentMap.Map == scene;
        if (sameMap)
            deploy = () => Mgr_UI.Inst.ShowConfirmWindow("출격", "지금 있는 곳입니다.\n정말 다시 가시겠습니까?",
                () => Mgr_Game.Inst.ChangeScene(scene), "출격", "취소"); // 한 번 더 확인

        Mgr_UI.Inst.ShowConfirmWindow("출격", $"{Mgr_Map.GetMapName(scene)}(으)로 출격하시겠습니까?", deploy, "출격", "취소");
    }

    // 아이템 사용 — 사용 시작에 성공하면 메뉴 닫기, from은 아이템이 있는 칸 (UI_ContextMenu의 사용 버튼에서 호출, 상세보기는 freshness로 먹을 음식 지정)
    public void UseItem(Item item, InventoryData from, float? freshness = null, float? eatRatio = null)
    {
        // 나눠 먹는 음식 — 양을 아직 안 골랐으면 고르기 창 (확인하면 eatRatio로 다시 호출), 비었거나 필요 없으면 아래에서 이유 표시
        if (eatRatio == null && item is Item_Food food && Character_Player.Inst.IsEatPartial(food))
        {
            float maxRatio  = food.GetFrontDurability() / food.MaxDurability;  // 남은 양
            float needRatio = Character_Player.Inst.GetEatNeedRatio(food);     // 꽉 채우는 데 필요한 양
            if (maxRatio > 0.01f && needRatio > 0.01f)
            {
                Mgr_UI.Inst.ShowEatAmountWindow(food, from, freshness, Mathf.Min(needRatio, maxRatio), maxRatio);
                return;
            }
        }

        if (Character_Player.Inst.UseItem(item, from, freshness, eatRatio)) OnInventory();
    }

    // 옷 수리 — 바로 회복 (메뉴 유지), 안 되면 이유 표시 (UI_ContextMenu 수리 버튼)
    public void RepairItem(Item item)
    {
        if (!Character_Player.Inst.InventoryComp.Repair(item, out string error)) { Mgr_UI.Inst.ShowSystemMessage(error); return; }
        float durability    = item is Item_Weapon weapon ? weapon.Durability    : ((Item_Armor)item).Durability;    // 옷 · 무기
        float maxDurability = item is Item_Weapon w      ? w.MaxDurability      : ((Item_Armor)item).MaxDurability;
        Mgr_UI.Inst.ShowSystemMessage($"{item.Name} 수리 — 내구도 {durability:0} / {maxDurability:0}");
        Mgr_Game.Inst.AutoSave(); // 은신처면 저장
    }

    // 옷 찢기 — 집중 동작이라 메뉴 닫기 (UI_ContextMenu 찢기 버튼)
    public void TearItem(Item item, InventoryData from)
    {
        if (Character_Player.Inst.TearItem(item, from)) OnInventory();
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

    // 이동 시작 — 메뉴 닫은 뒤 이동 모드 (상자 고르기 → 놓기, UI_Craft의 이동 버튼에서 호출)
    public void StartMove()
    {
        OnInventory(); // 메뉴 닫기 — 설치 모드는 Play 상태에서만 켜짐
        OnBuildMode(true, EBuildType.Move);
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
        if (!success) return;

        OnBuildMode(false);       // 설치되면 설치 모드 끄기
        Mgr_Game.Inst.AutoSave(); // 설치 · 해체 · 이동 확정 후 은신처 저장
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

            if (FocusedInteractable.HoldTime > 0f) { HoldTarget = FocusedInteractable; HoldTimer = 0f; return; } // 누르고 있기 — UpdateHold가 진행
            FocusedInteractable.Interact();
        }
    }


    // 무기 꺼내기 · 넣기 (1번 양손 · 2번 왼손 · 3번 오른손 · 4번 모두 넣기) / Mgr_Input에서 1·2·3·4키를 눌렀을 경우 호출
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

    // 힘겨루기 연타 / OnLeftClick에서 Grabbed일 때 호출
    private void OnStruggle()
    {
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Grabbed) return;
        Character_Player.Inst.Struggle.AddPress();
    }

    // 시계 보기 / Mgr_Input에서 G를 눌렀을 경우 호출 — 보는 중이면 끄기, 손목시계가 없으면 메시지
    public void OnWatch()
    {
        if (IsWatching) { StopWatch(); return; }
        if (Mgr_Game.Inst.GameState != EGameState.Play || PlayState != EPlayState.Play) return;

        if (!Character_Player.Inst.InventoryComp.HasTimeDevice()) // 손목시계 · 휴대폰 — 같은 동작 · UI
        {
            Mgr_UI.Inst.ShowSystemMessage("손목시계나 휴대폰이 없습니다");
            return;
        }

        EquipItem_Weapon weapon = Character_Player.Inst.CurrentWeapon;
        if (weapon != null && weapon.WeaponData is Item_Weapon data && data.HandType == EWeaponHandType.TwoHand)
        {
            Mgr_UI.Inst.ShowSystemMessage("양손 무기를 들고는 시계를 볼 수 없습니다");
            return;
        }

        IsWatching = true;
        WatchTurnAngle = 0f;
        Character_Player.Inst.Animator.PlayWatch();
        ShowWatchRoutine = StartCoroutine(C_ShowWatch());
    }

    // 팔을 다 올린 뒤 카메라 줌 · 시간 UI 표시
    private IEnumerator C_ShowWatch()
    {
        yield return new WaitForSeconds(WatchRaiseTime);
        ShowWatchRoutine = null;
        Mgr_Camera.Inst.Effect.PlayWatchCloseUp(Character_Player.Inst.Movement.transform); // 시계 쪽으로 카메라
        Mgr_UI.Inst.ShowWatch(Character_Player.Inst.MeshComp.HandSocket_L); // 왼손 옆에 표시
    }

    // 시계 그만 보기 — 다른 입력 (Mgr_Input) · 조작 상태 변경 (SetPlayState)
    public void StopWatch()
    {
        if (!IsWatching) return;
        IsWatching = false;
        if (ShowWatchRoutine != null) { StopCoroutine(ShowWatchRoutine); ShowWatchRoutine = null; } // 다 올리기 전이면 UI 안 띄움
        Mgr_UI.Inst.HideWatch();
        Character_Player.Inst.Animator.PlayWatchEnd();
        Mgr_Camera.Inst.Effect.StopCloseUp(); // 카메라 원래 자리로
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
        if (PlayState != EPlayState.Play) StopWatch(); // 메뉴 · 잡힘 · 사망 등 — 시계 끄기
        Mgr_Camera.Inst.SetCursorLock(PlayState != EPlayState.UI);
        if (PlayState != EPlayState.UI) OpenedZombie = null; // 메뉴가 닫히면 뒤지던 좀비도 닫힘
        if (PlayState != EPlayState.UI && OpenedBox != null) Mgr_Sound.Inst.PlayLoot(OpenedBoxSound, false, OpenedBoxPosition); // 닫는 소리
        if (PlayState != EPlayState.UI) OpenedBox = null; // 메뉴가 닫히면 열린 상자도 닫힘
        if (PlayState != EPlayState.UI) OpenedWaterPurifier = null; // 메뉴가 닫히면 열린 정수기도 닫힘
    }
    #endregion



    #region 암살

    // 무기 종류의 암살 거리 찾기 — 목록에 없으면 false (Character_Player.CanAssassinate · Assassinate)
    public bool TryGetAssassinateDistance(EWeaponMeleeType weaponType, out float distance)
    {
        foreach (FAssassinateDistance entry in AssassinateDistances)
        {
            if (entry.WeaponType != weaponType) continue;
            distance = entry.Distance;
            return true;
        }

        distance = 0f;
        return false;
    }

    #endregion



    #region 상호작용 감지

    // 레이저 길이 — 카메라에서 CameraTarget까지 + InteractRange (CameraTarget 너머까지 닿게)
    private float GetInteractRayLength(Ray ray)
    {
        return Vector3.Distance(ray.origin, Character_Player.Inst.CameraTarget.position) + InteractRange;
    }

    // 막는 콜라이더까지 가장 가까운 거리 — 트리거 · 플레이어 몸 제외, 없으면 무한대
    private float GetBlockDistance(RaycastHit[] hits)
    {
        Transform player = Character_Player.Inst.transform;
        float dist = float.MaxValue;
        foreach (RaycastHit hitInfo in hits)
        {
            if (hitInfo.collider.isTrigger || hitInfo.collider.transform.IsChildOf(player)) continue;
            if (hitInfo.distance < dist) dist = hitInfo.distance;
        }
        return dist;
    }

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
        Vector3 origin = Character_Player.Inst.CameraTarget.position; // 거리 기준 (Player/CameraTarget)

        RaycastHit[] hits = Physics.RaycastAll(ray, GetInteractRayLength(ray));
        float blockDist = GetBlockDistance(hits); // 벽 등 막는 콜라이더까지 거리

        foreach (RaycastHit hitInfo in hits)
        {
            Interactable interactable = hitInfo.collider.GetComponentInParent<Interactable>();
            if (interactable == null || !interactable.CanInteract) continue;
            if ((hitInfo.point - origin).magnitude > InteractRange) continue; // CameraTarget에서 너무 멂
            if (hitInfo.distance > blockDist + InteractBlockTolerance) continue; // 벽 너머
            if (hitInfo.distance >= minDist) continue;

            minDist = hitInfo.distance;
            hit = interactable;
        }

        // 레이에 맞은 게 없으면 들어가 있는 탈출 구역 — 구역 안에서는 레이가 구역을 못 맞힘
        if (hit == null && CurrentEscapeZone != null && CurrentEscapeZone.CanInteract) hit = CurrentEscapeZone;

        if (hit != FocusedInteractable)
        {
            if (FocusedInteractable != null) FocusedInteractable.OnLoseFocus();
            FocusedInteractable = hit;
            if (FocusedInteractable != null) FocusedInteractable.OnFocus();
        }
    }

    // 누르고 있기 상호작용 — 시간이 다 차면 Interact, F를 떼거나 · 대상이 바뀌거나 · Play가 아니면 취소
    private void UpdateHold()
    {
        if (HoldTarget == null) { if (HoldTimer > 0f) CancelHold(); return; } // 대상이 사라짐

        bool keep = Mgr_Game.Inst.GameState == EGameState.Play && PlayState == EPlayState.Play && Mgr_Input.Inst.Interact
                 && FocusedInteractable == HoldTarget && HoldTarget.CanInteract && HoldTarget.HoldTime > 0f;
        if (!keep) { CancelHold(); return; }

        HoldTimer += Time.deltaTime;
        Mgr_UI.Inst.SetInteractProgress(HoldTimer / HoldTarget.HoldTime);
        if (HoldTimer < HoldTarget.HoldTime) return;

        Interactable target = HoldTarget;
        CancelHold(); // 진행 표시 지우기
        target.Interact();
    }

    // 누르고 있기 취소 — 진행 표시 지움
    private void CancelHold()
    {
        HoldTarget = null;
        HoldTimer  = 0f;
        Mgr_UI.Inst.SetInteractProgress(0f);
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
        if (Character_Player.Inst == null) return; // 거리 기준(CameraTarget) 없음

        Camera cam = Mgr_Camera.Inst.CameraController.MainCamera;
        Ray    ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        // 감지됐으면 초록, 아니면 빨강
        Gizmos.color = FocusedInteractable != null ? Color.green : Color.red;
        Gizmos.DrawRay(ray.origin, ray.direction * GetInteractRayLength(ray));
        Gizmos.DrawWireSphere(Character_Player.Inst.CameraTarget.position, InteractRange); // 상호작용 범위 (CameraTarget 기준)
    }
#endif
}
