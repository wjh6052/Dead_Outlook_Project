using UnityEngine;
using UnityEngine.InputSystem;

public class Mgr_Test : MonoBehaviour
{
    bool IsTestOn = false;
    public static Mgr_Test Inst { get; private set; }

    public float NoiseIntensity;
    public float NoiseRadius;

    // V키 시스템 메시지 테스트용 — 짧은 것부터 긴 것까지
    private string[] TestMessages =
    {
        "저장 완료",
        "재료 부족 — 나무 3/5",
        "상자 안에 아이템이 있어 해체할 수 없습니다",
        "가방이 가득 찼습니다. 필요 없는 아이템을 버리고 다시 시도하세요",
        "근처에서 좀비 무리가 접근하고 있습니다. 소리를 줄이고 안전한 곳으로 이동하세요",
        "탈출 지점이 열렸습니다. 제한 시간 안에 도착하지 못하면 가지고 있는 모든 아이템을 잃게 됩니다. 서둘러 이동하세요",
    };
    private int LastTestMessage = -1; // 직전에 띄운 메시지 번호 (같은 메시지 연속 방지)

    // 게임 시작 시 지급할 테스트 아이템 (ID · 개수) — 인벤토리 → 공간 없으면 플레이어 앞에 스폰
    private FItemEntry[] TestItems =
    {
        new FItemEntry { ID = "Container_Vest_VestWork", Count = 1  }, // 조끼 자동 장착
        new FItemEntry { ID = "Container_Bag_Hiking",    Count = 1  }, // 가방 자동 장착
        new FItemEntry { ID = "Container_Bag_Laptop",    Count = 1  }, // 예비 가방
        new FItemEntry { ID = "WeaponMelee_Bet",         Count = 1  }, // 무기 1
        new FItemEntry { ID = "WeaponMelee_Axe",         Count = 1  }, // 무기 2
        new FItemEntry { ID = "General_Battery",         Count = 15 }, // 부분 스택 (최대 20)
        new FItemEntry { ID = "General_Battery",         Count = 10 },
        new FItemEntry { ID = "Food_EnergyBar",          Count = 3  }, // 부분 스택 (최대 5)
        new FItemEntry { ID = "Food_EnergyBar",          Count = 3  },
        new FItemEntry { ID = "General_GraphicsCard",    Count = 1  }, // 회전 배치 (2×1)
        new FItemEntry { ID = "Food_WaterBottle",        Count = 2  }, // 마시기 · 회전 (1×2)
        new FItemEntry { ID = "General_DuctTape",        Count = 5  }, // 완전 스택 · 분할
    };

    


    private void Awake()
    {
        Inst = this;
        IsTestOn = false;
    }

    // 씬 시작 — Mgr_Game/C_GameStart가 로딩을 마친 뒤 호출 (테스트용 초기 작업)
    public void OnSceneStart()
    {
        IsTestOn = true; // 로딩이 끝났으니 테스트 키 사용



        // 테스트 ------------------------------------------

        // 플레이어 인벤토리에 테스트 아이템 지급 — 인벤토리 저장 파일이 없을 때만 (첫 실행)
        if (!Mgr_Save.Inst.HasPlayerInventory())
            foreach (FItemEntry entry in TestItems) Character_Player.Inst.InventoryComp.GiveItem(entry.ID, entry.Count); // 공간 없으면 앞에 스폰
    }

    void Update()
    {
        if (!IsTestOn) return; // 테스트 키 꺼짐

        // T
        if (Keyboard.current.tKey.wasPressedThisFrame)
        {
            Mgr_Noise.Inst.MakeNoise(Character_Player.Inst.gameObject, NoiseIntensity, NoiseRadius);
        }

        // Y

        if (Keyboard.current.yKey.wasPressedThisFrame)
        {
            //Test_Character_Zombie?.TakeDamage(0.5f, this.gameObject, this.gameObject);
            // 플레이어에게 배트 지급
            Character_Player.Inst?.InventoryComp.TryAddItem(Mgr_Item.Inst.GetItem("WeaponMelee_Bet"));
        }


        // Z — 모든 레시피 재료를 플레이어 앞에 스폰 (제작 테스트용)
        if (Keyboard.current.zKey.wasPressedThisFrame)
        {
            Transform player = Character_Player.Inst.transform;
            Vector3   front  = player.position + player.forward * 1.5f + Vector3.up * 0.5f; // 플레이어 앞

            int index = 0;
            foreach (FRecipe recipe in Mgr_Item.Inst.GetAllRecipes())
                foreach (FRecipeMaterial material in recipe.Materials)
                {
                    int left = material.Count;
                    while (left > 0) // 최대 스택을 넘으면 여러 덩어리로
                    {
                        Item item = Mgr_Item.Inst.GetItem(material.ID);
                        if (item == null) break; // 없는 재료는 건너뜀 (Mgr_Item이 불러올 때 이미 경고)
                        item.SetAmount(Mathf.Min(left, item.MaxStack));
                        if (item.Amount <= 0) break; // MaxStack 0이면 무한 반복 방지
                        left -= item.Amount;

                        Mgr_Item.Inst.SpawnItem(item, front + player.right * (index++ * 0.4f)); // 옆으로 조금씩 띄워서
                    }
                }
        }

        // X
        if (Keyboard.current.xKey.wasPressedThisFrame)
        {

        }

        // V — 시스템 메시지 테스트 (랜덤, 직전과 다른 메시지)
        if (Keyboard.current.vKey.wasPressedThisFrame)
        {
            int index;
            do index = Random.Range(0, TestMessages.Length);
            while (index == LastTestMessage);
            LastTestMessage = index;

            Mgr_UI.Inst.ShowSystemMessage(TestMessages[index]);
        }
    }

}
