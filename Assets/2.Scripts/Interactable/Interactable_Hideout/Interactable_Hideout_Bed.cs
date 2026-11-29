using UnityEngine;

// 은신처 잠자리 — 침대 · 침낭 (칸 0개 설치 가구), F를 누르면 잠자기 (PlayerSleep/RequestSleep)
public class Interactable_Hideout_Bed : Interactable_Hideout
{
    [Header("잠자리")]
    [Tooltip("잠자리 값 — 시간당 체력 회복 · 배고픔 · 목마름 감소 배율")]
    [SerializeField] private FSleepSetting Setting = new FSleepSetting { HPPerHour = 10f, DecayRate = 0.3f };
    public FSleepSetting SleepSetting => Setting;

    [field: Tooltip("누운 자세 — 침대 위 (Bed) · 바닥 (Ground)")]
    [field: SerializeField] public ESleepPose Pose { get; private set; } = ESleepPose.Bed;

    [field: Tooltip("누울 위치 · 방향 · 높이 — 플레이어 발 기준, 머리가 이 오브젝트의 −X쪽, Y = 엉덩이가 놓일 높이 (비우면 이름이 SleepPoint인 자식)")]
    [field: SerializeField] public Transform SleepPoint { get; private set; }

    [field: Tooltip("걸어가서 앉을 위치 — 누울 위치 앞(앞 · 뒤 중 가까운 쪽) 몇 m")]
    [field: SerializeField] public float ApproachDistance { get; private set; } = 0.6f;


    // 잠자기 요청 — 상자 열기 대신
    public override void Interact()
    {
        if (SleepPoint == null) SleepPoint = transform.Find("SleepPoint");
        Character_Player.Inst.Sleep.RequestSleep(this);
    }
}
