using System.Collections;
using UnityEngine;

// 게임 시계 — 로딩 중에만 멈춤, 흐른 게임 시간(분) 보관 · 저장
public class Mgr_Time : MonoBehaviour
{
    [Header("시간")]
    [Tooltip("게임 하루 = 현실 몇 분 — 60이면 게임 1시간 = 현실 2분 30초")]
    [SerializeField, Min(1f)] private float RealMinutesPerDay = 60f;
    [Tooltip("새 게임 시작 시각 (시, 0~23)")]
    [SerializeField, Range(0, 23)] private int StartHour = 8;
    [Tooltip("일차 연출 중 현실 1초에 흐르는 게임 초 — 1이면 현실과 같은 속도")]
    [SerializeField, Min(0f)] private float ForceRunSpeed = 1f;

    [Header("달력")]
    [Tooltip("1일차의 연도")]
    [SerializeField, Min(1)] private int StartYear = 2026;
    [Tooltip("1일차의 월 (1~12)")]
    [SerializeField, Range(1, 12)] private int StartMonth = 5;
    [Tooltip("1일차의 일 — 그 달에 있는 날이어야 함")]
    [SerializeField, Range(1, 31)] private int StartDay = 10;

    public double TotalMinutes { get; private set; } // 게임 시작(1일 0시)부터 흐른 게임 시간 (분)
    public int    Day    => (int)(TotalMinutes / 1440.0) + 1;   // 몇 일째 (1부터)
    public int    Hour   => (int)(TotalMinutes / 60.0) % 24;    // 시 (0~23)
    public int    Minute => (int)TotalMinutes % 60;             // 분 (0~59)
    public int    Second => (int)(TotalMinutes * 60.0) % 60;    // 초 (0~59)
    public System.DateTime Date => new System.DateTime(StartYear, StartMonth, StartDay).AddDays(Day - 1); // 오늘 날짜 (1일차 = 시작 날짜)

    public bool IsForceRun { get; private set; } // 일차 연출 중 — 로딩 · 잠 중에도 시간 흐름
    public void SetForceRun(bool isOn) { IsForceRun = isOn; }
    public double RealSecondsPerHour => RealMinutesPerDay * 60.0 / 24.0; // 게임 1시간 = 현실 몇 초 (평소 흐름)

    public static Mgr_Time Inst { get; private set; }


    // 싱글톤 등록 — 시간 준비는 Mgr_Game이 C_TimeMgrSetUp으로 실행
    private void Awake()
    {
        Inst = this;
    }

    // 시간 흐름 — 로딩 중에는 멈춤
    private void Update()
    {
        if (IsForceRun) { TotalMinutes += Time.deltaTime * ForceRunSpeed / 60.0; return; } // 일차 연출 중 — 느리게 (게임 초 → 분)

        if (!IsForceRun) // 일차 연출 중에는 로딩 · 잠 중에도 흐름
        {
            if (Mgr_Game.Inst == null || Mgr_Game.Inst.GameState == EGameState.Loading) return;
            if (Mgr_PlayerController.Inst != null && Mgr_PlayerController.Inst.PlayState == EPlayState.Sleep) return; // 자는 중 — PlayerSleep이 AddMinutes로 넘김
        }

        TotalMinutes += Time.deltaTime * (24.0 / RealMinutesPerDay); // 현실 1초당 게임 분 = 1440 / (현실 하루 분 × 60)
    }


    #region 매니저 셋팅

    // 준비 — 저장된 시간 불러오기 (파일 없으면 시작 시각), 결과를 onComplete로 전달 (Mgr_Game이 실행 · 대기)
    public IEnumerator C_TimeMgrSetUp(System.Action<bool> onComplete)
    {
        FTimeSave save = Mgr_Save.Inst.LoadTime(out string error);
        if (save == null)
        {
            yield return Mgr_Game.Inst.C_WaitAnyButton($"시간 준비 실패 — {error} (아무 키나 눌러 종료)");
            Mgr_Game.Inst.QuitGame(); // 키 입력 후 게임 종료
            yield break;
        }

        TotalMinutes = save.IsNew ? StartHour * 60.0 : save.TotalMinutes;
        onComplete?.Invoke(true);
    }

    #endregion


    #region 시간 넘기기

    // 게임 시간 넘기기 (분) — 잠자기 (PlayerSleep/C_Sleep)
    public void AddMinutes(double minutes)
    {
        TotalMinutes += minutes;
    }

    #endregion


    #region 저장

    // 저장할 시간 값
    public FTimeSave GetTimeSave() => new FTimeSave { TotalMinutes = TotalMinutes };

    #endregion
}
