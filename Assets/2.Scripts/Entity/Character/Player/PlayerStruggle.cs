using System.Collections.Generic;
using UnityEngine;

// 잡힘 힘겨루기 게이지 — 좌클릭마다 오르고, 잡은 좀비 힘만큼 계속 내려감 (1 = 밀쳐냄 성공, 0 = 바닥)
public class PlayerStruggle : MonoBehaviour
{
    [Tooltip("좌클릭 한 번에 오르는 게이지 — 플레이어 잡힘 힘(GrabStrength)에 곱함")]
    [SerializeField] private float PushPerPress        = 0.05f;
    [Tooltip("초당 내려가는 게이지 — 잡고 있는 좀비 힘(Strength) 합계에 곱함")]
    [SerializeField] private float ZombiePushPerSecond = 0.15f;
    [Tooltip("잡혔을 때 시작 게이지 (0~1)")]
    [Range(0f, 1f)]
    [SerializeField] private float StartGauge          = 0.5f;
    [Tooltip("이 값보다 낮으면 밀리는 중 — 게이지 표시용")]
    [Range(0f, 1f)]
    [SerializeField] private float LosingGauge         = 0.5f;
    [Tooltip("이 횟수째 물리면 실패 — 데미지 후 밀쳐냄")]
    [SerializeField] private int   MaxBites            = 2;
    [Tooltip("실패까지 걸리는 시간 (초) — 표시용, MaxBites번째 물림 시점에 맞춤")]
    [SerializeField] private float FailTime            = 4.7f;
    [Tooltip("힘겨루기 소음 간격 (초)")]
    [SerializeField] private float NoiseInterval       = 2f;

    public float Gauge    { get; private set; } // 지금 게이지 (0~1)
    public bool  IsActive { get; private set; } // 힘겨루기 중
    public bool  IsLosing => IsActive && Gauge < LosingGauge; // 밀리는 중

    public event System.Action OnWin;    // 게이지 1 — 밀쳐냄 성공
    public event System.Action OnBottom; // 게이지 0 — 데미지 후 밀쳐냄 (물림 횟수 초과도)

    private int                    BiteCount;                                // 이번 잡힘에서 물린 횟수
    private float                  ElapsedTime;                              // 잡힌 뒤 흐른 시간 (초)
    private float                  NoiseTimer;                               // 다음 소음까지 남은 시간 (초)
    private Character_Player       Player;                                   // 잡힘 힘
    private List<Character_Zombie> Zombies = new List<Character_Zombie>();   // 잡고 있는 좀비 (힘 합계)
    private UI_StruggleGauge       GaugeUI;                                  // 표시 중인 게이지 UI (없으면 null)


    private void Awake()
    {
        Player = GetComponent<Character_Player>();
    }

    // 좀비 힘만큼 내려감 — 0 · 1에 닿으면 끝 신호
    private void Update()
    {
        if (!IsActive) return;

        float zombieStrength = 0f;
        foreach (Character_Zombie zombie in Zombies)
            if (zombie != null) zombieStrength += zombie.Strength;

        Gauge       -= ZombiePushPerSecond * zombieStrength * Time.deltaTime;
        ElapsedTime += Time.deltaTime;

        // 몸싸움 소음 — NoiseInterval마다
        NoiseTimer -= Time.deltaTime;
        if (NoiseTimer <= 0f)
        {
            NoiseTimer += NoiseInterval;
            Mgr_Noise.Inst.MakeNoise(gameObject, ENoiseType.Struggle);
        }

        CheckEnd();
        if (GaugeUI != null) GaugeUI.UpdateGauge(Gauge, IsLosing, ElapsedTime / FailTime); // ?.는 삭제된 UI를 못 거름
    }

    // 시작 — 처음 잡은 좀비
    public void Begin(Character_Zombie zombie)
    {
        Zombies.Clear();
        Zombies.Add(zombie);
        Gauge     = StartGauge;
        BiteCount   = 0;
        ElapsedTime = 0f;
        NoiseTimer  = NoiseInterval;
        IsActive    = true;
        GaugeUI  = Mgr_UI.Inst.ShowStruggleGauge();
        if (GaugeUI != null) GaugeUI.UpdateGauge(Gauge, IsLosing, 0f);
    }

    // 다른 좀비 합류 — 내려가는 힘이 더해짐
    public void AddZombie(Character_Zombie zombie)
    {
        if (IsActive && !Zombies.Contains(zombie)) Zombies.Add(zombie);
    }

    // 좌클릭 한 번
    public void AddPress()
    {
        if (!IsActive) return;
        Gauge += PushPerPress * Player.GrabStrength;
        CheckEnd();
    }

    // 물림 — 처음 잡은 좀비의 물기 이벤트만 횟수를 셈, 데미지 없음 (MaxBites째는 실패)
    public void OnBite(Character_Zombie zombie)
    {
        if (!IsActive || Zombies.Count == 0 || Zombies[0] != zombie) return;

        BiteCount++;
        if (BiteCount >= MaxBites) { End(); OnBottom?.Invoke(); }
    }

    // 종료 — 밀쳐냄 · 사망 등
    public void End()
    {
        IsActive = false;
        Zombies.Clear();
        if (GaugeUI != null) Mgr_UI.Inst.HideStruggleGauge();
        GaugeUI = null;
    }

    // 1 · 0에 닿았는지 — 끝내고 신호
    private void CheckEnd()
    {
        Gauge = Mathf.Clamp01(Gauge);
        if (Gauge >= 1f)      { End(); OnWin?.Invoke(); }
        else if (Gauge <= 0f) { End(); OnBottom?.Invoke(); }
    }
}
