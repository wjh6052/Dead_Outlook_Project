using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

// 누운 자세 — 애니메이션 Sleep_{자세}_* (침대 위 · 바닥)
public enum ESleepPose
{
    Bed,    // 침대 위
    Ground, // 바닥 (침낭)
}

// 잠자리 값 — 침대 · 침낭이 넘김
[System.Serializable]
public struct FSleepSetting
{
    [Tooltip("자는 동안 게임 1시간당 체력 회복")]
    public float HPPerHour; // 시간당 체력 회복
    [Tooltip("자는 동안 배고픔 · 목마름 감소 배율 — 깨어 있을 때 대비 (0.3 = 30%)")]
    public float DecayRate; // 감소 배율
}

// 잠자기 예상 결과 — 시간 고르기 창 미리보기용 (PlayerSleep/PredictSleep → UI_SleepSelect)
public struct FSleepPreview
{
    public float  CurrentHP,     ExpectedHP;
    public float  CurrentHunger, ExpectedHunger;
    public float  CurrentThirst, ExpectedThirst;
    public int    ActualMinutes; // 실제로 자게 될 시간 (분 — 조기 기상 시 선택 시간보다 짧음)
    public string WakeReason;    // 조기 기상 사유 (끝까지 자면 빈 문자열)
}

// 플레이어 잠자기 — 은신처에서만, 시간 고르기 → 검은 화면에서 시간 · 스탯 진행 → 배고프거나 목마르면 깸 (침대 · 침낭이 시작)
public class PlayerSleep : MonoBehaviour
{
    [Tooltip("자는 동안 게임 1시간 = 현실 몇 초")]
    [SerializeField] private float RealSecondsPerHour = 5f;
    [Tooltip("배고픔 · 목마름이 이 값 이하로 떨어지면 깸 (이하면 잠들 수도 없음)")]
    [SerializeField] private float WakeThreshold = 15f;
    [Tooltip("고를 수 있는 최대 시간")]
    [SerializeField] private int   MaxHours = 12;
    [Tooltip("깬 뒤 결과를 보여 주는 시간 (초)")]
    [SerializeField] private float WakeShowTime = 2f;
    [Header("걸어가서 눕기")]
    [Tooltip("다가갈 위치까지 걷는 최대 시간 (초) — 막히면 그 자리에서 눕기 시작")]
    [SerializeField] private float WalkTimeout = 4f;
    [Tooltip("다가갈 위치에 도착했다고 볼 거리 (m)")]
    [SerializeField] private float ArriveDistance = 0.15f;
    [Tooltip("침대를 등지고 돌아서는 시간 (초)")]
    [SerializeField] private float TurnTime = 0.3f;
    [Tooltip("침대 — 눕기 시작 뒤 엉덩이가 내려가기 시작할 때까지 (초), 이 동안은 제자리")]
    [SerializeField] private float BedSitDelay = 1.1f;
    [Tooltip("침대 — 엉덩이가 내려가는 동안 누울 위치로 옮겨 가는 시간 (초)")]
    [SerializeField] private float BedAlignTime = 2.1f;
    [Tooltip("바닥(침낭) — 눕기 시작 뒤 엉덩이가 내려가기 시작할 때까지 (초)")]
    [SerializeField] private float GroundSitDelay = 2.4f;
    [Tooltip("바닥(침낭) — 엉덩이가 내려가는 동안 누울 위치로 옮겨 가는 시간 (초)")]
    [SerializeField] private float GroundAlignTime = 2.4f;
    [Tooltip("침대 누워 있기 클립의 엉덩이 높이 (m) — SleepPoint 높이와의 차이만큼 모델을 옮김")]
    [SerializeField] private float BedHipHeight = 0.45f;
    [Tooltip("바닥(침낭) 누워 있기 클립의 엉덩이 높이 (m)")]
    [SerializeField] private float GroundHipHeight = 0.16f;
    [Tooltip("검은 화면이 켜지고 꺼지는 시간 (초)")]
    [SerializeField] private float FadeTime = 1f;
    [Tooltip("눕기 · 일어나기 동작을 기다리는 최대 시간 (초) — 동작이 끊겨도 진행")]
    [SerializeField] private float MotionTimeout = 10f;

    private Character_Player Player;    // 같은 오브젝트의 플레이어
    private Transform        Model;     // 보이는 캐릭터 모델 (Animator) — 누운 높이만큼 올리고 내림
    private float            ModelBaseY; // 모델 원래 높이 (로컬)
    private Coroutine        ModelHeightRoutine; // 모델 높이 옮기는 중 — 취소 · 일어나기에서 멈추고 다시

    private bool IsMoveInput => Mgr_Input.Inst.Move.sqrMagnitude > 0.01f; // 이동 입력 — 눕기 전까지 들어오면 취소

    public bool IsSleeping { get; private set; } // 자는 중 — 평소 배고픔 · 목마름 · 시간 흐름 멈춤
    public bool IsWalking  { get; private set; } // 잠자리로 걸어가는 중 — 이동 입력을 PlayerSleep이 넣음


    private void Awake()
    {
        Player     = GetComponent<Character_Player>();
        Model      = GetComponentInChildren<Animator>().transform;
        ModelBaseY = Model.localPosition.y;
    }

    // 모델이 바뀌면 새 모델로 (기준 높이는 그대로) — PlayerModel/ChangeModel
    public void RebindModel(Transform model) => Model = model;


    // 잠자기 요청 — 은신처 · 배고픔 · 목마름 확인 후 시간 고르기 창 (침대 · 침낭 상호작용)
    public void RequestSleep(Interactable_Hideout_Bed bed)
    {
        if (IsSleeping) return;
        if (!(Mgr_Map.Inst.CurrentMap is MapController_Hideout)) { Mgr_UI.Inst.ShowSystemMessage("여기서는 잘 수 없습니다"); return; }
        if (Player.Hunger.Current <= WakeThreshold) { Mgr_UI.Inst.ShowSystemMessage("배가 고파 잠들 수 없습니다"); return; }
        if (Player.Thirst.Current <= WakeThreshold) { Mgr_UI.Inst.ShowSystemMessage("목이 말라 잠들 수 없습니다"); return; }

        Mgr_PlayerController.Inst.SetPlayState(EPlayState.UI); // 커서 표시 · 조작 잠금
        Mgr_UI.Inst.ShowSleepSelect(MaxHours, minutes => StartSleep(minutes, bed), CancelSleep, minutes => PredictSleep(minutes, bed.SleepSetting));
    }

    // 선택한 시간(분)만큼 잤을 때의 예상 체력 · 배고픔 · 목마름 계산 (조기 기상 포함)
    public FSleepPreview PredictSleep(int minutes, FSleepSetting setting)
    {
        float hours         = minutes / 60f;
        float secPerHour    = Mgr_Time.Inst != null ? (float)Mgr_Time.Inst.RealSecondsPerHour : 60f;
        float hungerPerHour = Player.HungerDecay * secPerHour * setting.DecayRate;
        float thirstPerHour = Player.ThirstDecay * secPerHour * setting.DecayRate;

        float maxHungerHours = hungerPerHour > 0f ? Mathf.Max(0f, (Player.Hunger.Current - WakeThreshold) / hungerPerHour) : hours;
        float maxThirstHours = thirstPerHour > 0f ? Mathf.Max(0f, (Player.Thirst.Current - WakeThreshold) / thirstPerHour) : hours;
        float actualHours    = Mathf.Min(hours, Mathf.Min(maxHungerHours, maxThirstHours));

        string wakeReason = "";
        if (actualHours < hours - 0.001f)
            wakeReason = maxHungerHours <= maxThirstHours ? "배고픔으로 깸" : "목마름으로 깸";

        return new FSleepPreview
        {
            CurrentHP      = Player.HP.Current,
            ExpectedHP     = Mathf.Clamp(Player.HP.Current + setting.HPPerHour * actualHours, 0f, Player.HP.Max),
            CurrentHunger  = Player.Hunger.Current,
            ExpectedHunger = Mathf.Clamp(Player.Hunger.Current - hungerPerHour * actualHours, 0f, Player.Hunger.Max),
            CurrentThirst  = Player.Thirst.Current,
            ExpectedThirst = Mathf.Clamp(Player.Thirst.Current - thirstPerHour * actualHours, 0f, Player.Thirst.Max),
            ActualMinutes  = Mathf.Max(1, Mathf.RoundToInt(actualHours * 60f)),
            WakeReason     = wakeReason,
        };
    }

    // 고르기 취소 — 창 닫고 조작 복귀
    private void CancelSleep()
    {
        Mgr_UI.Inst.HideSleepSelect();
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Play);
    }

    // 고른 시간(분)만큼 자기 시작
    private void StartSleep(int minutes, Interactable_Hideout_Bed bed)
    {
        Mgr_UI.Inst.HideSleepSelect();
        StartCoroutine(C_Sleep(minutes, bed));
    }

    // 자기 — 걸어가서 앉아 눕기 → 검은 화면에서 시간 · 스탯 진행 (배고프거나 목마르면 깸) → 밝아짐 → 일어나기 → 자동 저장
    private IEnumerator C_Sleep(int minutes, Interactable_Hideout_Bed bed)
    {
        IsSleeping = true;
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Sleep);
        FSleepSetting setting = bed.SleepSetting;
        string        lieLoop = $"Sleep_{bed.Pose}_Loop";
        float         hours   = minutes / 60f;

        // 1. 누울 방향 · 다가갈 위치 — 앞 · 뒤 중 플레이어와 가까운 쪽 (반대쪽이면 눕는 방향 180도)
        Player.Movement.SetIgnoreCollision(bed.transform); // 잠자리에 걸리지 않게
        Transform  point    = bed.SleepPoint != null ? bed.SleepPoint : bed.transform;
        Quaternion lieRot   = point.rotation;
        Vector3    forward  = point.forward;
        Vector3    toPlayer = Vector3.ProjectOnPlane(transform.position - point.position, Vector3.up);
        if (Vector3.Dot(toPlayer, forward) < 0f) { lieRot *= Quaternion.Euler(0f, 180f, 0f); forward = -forward; }
        Vector3 approach = point.position + forward * bed.ApproachDistance;

        // 2. 다가갈 위치까지 걷기
        IsWalking = true;
        float wait = 0f;
        bool  isCanceled = false; // 이동 입력으로 취소
        while (wait < WalkTimeout)
        {
            if (IsMoveInput) { isCanceled = true; break; }
            Vector3 to = Vector3.ProjectOnPlane(approach - transform.position, Vector3.up);
            if (to.magnitude <= ArriveDistance) break;
            Player.Movement.SetAutoMove(to.normalized);
            Player.Movement.MoveInput = Vector2.up; // 걷기 (뛰지 않음)
            Player.Movement.bRunInput = false;
            wait += Time.deltaTime;
            yield return null;
        }
        Player.Movement.SetAutoMove(null);
        Player.Movement.MoveInput = Vector2.zero;
        IsWalking = false;
        if (isCanceled) { EndSleep(false); yield break; }

        // 3. 침대를 등지고 돌아서기 → 눕기 (서 있는 구간은 제자리, 앉는 구간에 누울 위치로)
        Player.Movement.StartAlign(transform.position, lieRot, TurnTime);
        for (float t = 0f; t < TurnTime; t += Time.deltaTime)
        {
            if (IsMoveInput)
            {
                Player.Movement.StartAlign(transform.position, transform.rotation, 0f); // 돌던 것 멈춤
                EndSleep(false);
                yield break;
            }
            yield return null;
        }
        Vector3 sitPos = transform.position; // 앉기 전 위치 — 일어날 때 돌아옴
        Player.Animator.PlaySleep(bed.Pose);
        bool  isBed     = bed.Pose == ESleepPose.Bed;
        float sitDelay  = isBed ? BedSitDelay  : GroundSitDelay;  // 자세별 — 눕기 클립마다 앉는 때가 다름
        float alignTime = isBed ? BedAlignTime : GroundAlignTime;
        string lieState = $"Sleep_{bed.Pose}_Lie";
        float  lieTime  = 0f;    // 눕기 동작 길이 (초) — 일어나기도 같은 클립 · 같은 속도
        bool   isAligned = false; // 누울 위치로 옮기기 시작했는지
        float  hipHeight = bed.Pose == ESleepPose.Bed ? BedHipHeight : GroundHipHeight; // 클립에 이미 들어 있는 엉덩이 높이
        wait = 0f; // 눕기 시작 뒤 지난 시간
        while (!Player.Animator.IsFullState(lieLoop) && wait < MotionTimeout)
        {
            if (lieTime <= 0f && Player.Animator.IsFullState(lieState)) lieTime = Player.Animator.GetFullStateDuration();
            if (IsMoveInput && lieTime > 0f) // 취소 — 지금 자세에서 거꾸로 일어나기 (길이를 알아야 이어서 재생)
            {
                yield return StartCoroutine(C_GetUp(bed.Pose, lieTime, wait, sitPos, lieRot, sitDelay, alignTime));
                EndSleep(false);
                yield break;
            }
            if (!isAligned && wait >= sitDelay)
            {
                isAligned = true;
                Player.Movement.StartAlign(point.position, lieRot, alignTime);
                MoveModelHeight(point.position.y - bed.transform.position.y - hipHeight, alignTime); // 엉덩이가 SleepPoint 높이에 오도록
            }
            yield return null;
            wait += Time.deltaTime;
        }

        // 2. 검은 화면 서서히
        UI_Sleep ui = Mgr_UI.Inst.ShowSleep();
        if (ui != null) ui.Show(0f, minutes, Player.HP.Current, Player.Hunger.Current, Player.Thirst.Current);
        for (float t = 0f; t < FadeTime; t += Time.deltaTime) { if (ui != null) ui.SetAlpha(t / FadeTime); yield return null; }
        if (ui != null) ui.SetAlpha(1f);

        float hungerPerHour = Player.HungerDecay * (float)Mgr_Time.Inst.RealSecondsPerHour * setting.DecayRate; // 깨어 있을 때 게임 1시간 감소량 × 배율
        float thirstPerHour = Player.ThirstDecay * (float)Mgr_Time.Inst.RealSecondsPerHour * setting.DecayRate;

        float  slept  = 0f; // 잔 시간 (시)
        string reason = "";
        bool   isWakePressed = false; // 키보드 · 패드 버튼이 눌렸는지 (마우스는 무시)
        System.IDisposable wakeInput = InputSystem.onAnyButtonPress.Call(control => { if (!(control.device is Mouse)) isWakePressed = true; });
        while (slept < hours)
        {
            if (isWakePressed) { reason = "잠에서 깼습니다"; break; }

            float step = Mathf.Min(hours - slept, Time.deltaTime / RealSecondsPerHour); // 이번 프레임에 흐른 게임 시간 (시)
            slept += step;
            Mgr_Time.Inst.AddMinutes(step * 60.0);
            Player.HP.Add(setting.HPPerHour * step);
            Player.Hunger.Add(-hungerPerHour * step);
            Player.Thirst.Add(-thirstPerHour * step);
            if (ui != null) ui.Show(slept * 60f, minutes, Player.HP.Current, Player.Hunger.Current, Player.Thirst.Current);

            if      (Player.Hunger.Current <= WakeThreshold) { reason = "배가 고파 깼습니다"; break; }
            else if (Player.Thirst.Current <= WakeThreshold) { reason = "목이 말라 깼습니다"; break; }
            yield return null;
        }
        wakeInput.Dispose(); // 입력 듣기 해제

        if (ui != null) ui.ShowWake(reason == "" ? $"{UI_Sleep.FormatTime(minutes)} 잤습니다" : reason);
        yield return new WaitForSeconds(WakeShowTime);

        // 3. 밝아짐 · 일어나기 — 잠 화면을 일차 · 시각 연출로 바꿔 서서히 밝아짐
        UI_DayFade dayFade = Mgr_UI.Inst.ShowDayFade();
        Mgr_UI.Inst.HideSleep();
        Mgr_Time.Inst.SetForceRun(true); // 연출 동안 시간 흐름 (자는 중이어도)
        if (dayFade != null) yield return StartCoroutine(dayFade.C_Play(Player.InventoryComp.HasTimeDevice())); // 시계 · 휴대폰 없으면 글자 없음
        Mgr_Time.Inst.SetForceRun(false);
        Mgr_UI.Inst.HideDayFade();
        yield return StartCoroutine(C_GetUp(bed.Pose, lieTime, lieTime, sitPos, lieRot, sitDelay, alignTime)); // 다 누운 상태에서 처음부터
        EndSleep(true);
    }

    // 일어나기 — 눕기를 거꾸로, 엉덩이가 내려가던 구간과 짝인 구간에 앉기 전 위치 · 원래 높이로
    // lieElapsed : 눕기 동작이 진행된 시간 (다 누웠으면 lieTime)
    private IEnumerator C_GetUp(ESleepPose pose, float lieTime, float lieElapsed, Vector3 sitPos, Quaternion rot, float sitDelay, float alignTime)
    {
        float startTime = Mathf.Clamp(lieTime - lieElapsed, 0f, lieTime); // 일어나기 동작에서 시작할 시간
        Player.Animator.PlayGetUp(pose, lieTime > 0f ? startTime / lieTime : 0f);

        float moveStart = lieTime - sitDelay - alignTime; // 엉덩이가 올라가기 시작하는 때
        float moveEnd   = lieTime - sitDelay;             // 다 올라온 때
        if (startTime < moveStart) yield return new WaitForSeconds(moveStart - startTime);
        float moveTime = Mathf.Max(0f, moveEnd - Mathf.Max(startTime, moveStart));
        Player.Movement.StartAlign(sitPos, rot, moveTime);
        MoveModelHeight(0f, moveTime);

        yield return null; // 일어나기 상태로 바뀔 때까지 한 프레임
        float wait = 0f;
        while (!Player.Animator.IsFullState("Empty") && wait < MotionTimeout) { wait += Time.deltaTime; yield return null; }
    }

    // 잠자기 끝 — 높이 · 충돌 · 조작 되돌림, 잤으면 자동 저장
    private void EndSleep(bool isSlept)
    {
        if (ModelHeightRoutine != null) StopCoroutine(ModelHeightRoutine);
        SetModelHeight(0f); // 혹시 덜 내려왔으면 원래 높이로
        Player.Movement.SetIgnoreCollision(null); // 겹쳐 있으면 KCC가 밀어냄
        IsSleeping = false;
        Mgr_PlayerController.Inst.SetPlayState(EPlayState.Play);
        if (isSlept) Mgr_Game.Inst.AutoSave(); // 은신처 저장 — 시간 · 스탯
    }

    // 모델 높이 옮기기 시작 — 옮기던 것은 멈추고 새로
    private void MoveModelHeight(float height, float duration)
    {
        if (ModelHeightRoutine != null) StopCoroutine(ModelHeightRoutine);
        ModelHeightRoutine = StartCoroutine(C_MoveModelHeight(height, duration));
    }

    // 모델 높이를 duration초 동안 height(원래 높이 기준, m)로
    private IEnumerator C_MoveModelHeight(float height, float duration)
    {
        float start = Model.localPosition.y - ModelBaseY;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            SetModelHeight(Mathf.Lerp(start, height, t / duration));
            yield return null;
        }
        SetModelHeight(height);
    }

    // 모델 높이 바로 적용 (원래 높이 기준, m)
    private void SetModelHeight(float height)
    {
        Vector3 pos = Model.localPosition;
        pos.y = ModelBaseY + height;
        Model.localPosition = pos;
    }
}
