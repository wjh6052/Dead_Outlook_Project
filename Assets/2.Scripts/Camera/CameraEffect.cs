using System;
using System.Collections.Generic;
using UnityEngine;

// 무기별 암살 클로즈업 위치 — 좀비 기준 (X 오른쪽 · Y 높이 · Z 앞, 좀비가 보는 방향 기준)
[System.Serializable]
public struct FCloseUpSetting
{
    public EWeaponMeleeType WeaponType;     // 무기 종류 (왼손 · 오른손 같은 값)
    public Vector3          CameraPosition; // 카메라 위치
    public Vector3          LookPosition;   // 바라볼 점
}

// 암살 카메라 경로의 한 지점 — 좀비 기준 (X 오른쪽 · Y 높이 · Z 앞)
[System.Serializable]
public struct FCloseUpKeyframe
{
    [Tooltip("암살 애니메이션 진행도 (0 = 시작 · 1 = 끝)")]
    [Range(0f, 1f)] public float Time;
    [Tooltip("카메라 위치 — 좀비 기준 (X 오른쪽 · Y 높이 · Z 앞)")]
    public Vector3 CameraPosition;
    [Tooltip("바라볼 점 — 좀비 기준")]
    public Vector3 LookPosition;
    [Tooltip("시야각 변화 (도, 음수면 줌인)")]
    public float FovOffset;
    [Tooltip("카메라 기울기 (도, 음수면 시계 방향)")]
    public float Roll;
}

// 무기별 암살 카메라 경로 — 키프레임이 2개 이상이면 진행도에 따라 이동 (없으면 CloseUpSettings 고정 위치 사용)
[System.Serializable]
public struct FCloseUpPath
{
    [Tooltip("무기 종류")]
    public EWeaponMeleeType WeaponType;
    [Tooltip("원래 카메라로 미리 복귀를 시작할 진행도 (0~1, 1이면 끝난 뒤 복귀)")]
    [Range(0f, 1f)] public float ReturnStartTime;
    [Tooltip("진행도순 카메라 지점 목록 (2개 이상이면 경로 이동)")]
    public List<FCloseUpKeyframe> Keyframes;
}

// 카메라 연출 — 클로즈업 이동 · 흔들림 (CameraController와 같은 오브젝트, Mgr_Camera.Effect로 사용)
[DefaultExecutionOrder(100)] // CameraController가 중심점을 옮긴 뒤 적용
public class CameraEffect : MonoBehaviour
{
    [Header("클로즈업")]
    [Tooltip("클로즈업 위치로 이동하는 시간 (초)")]
    [SerializeField] private float CloseUpInTime = 0.3f;
    [Tooltip("원래 자리로 돌아오는 시간 (초)")]
    [SerializeField] private float CloseUpOutTime = 0.4f;
    [Tooltip("무기별 암살 클로즈업 위치 — 좀비 기준 (X 오른쪽 · Y 높이 · Z 앞), 목록에 없는 무기는 기본 위치")]
    [SerializeField] private List<FCloseUpSetting> CloseUpSettings = new List<FCloseUpSetting>
    {
        new FCloseUpSetting { WeaponType = EWeaponMeleeType.TwoHand_Blunt, CameraPosition = new Vector3(1.5f, 1.2f, -0.62375f),   LookPosition = new Vector3(0f, 1.2f, -0.62375f) },
        new FCloseUpSetting { WeaponType = EWeaponMeleeType.Blunt_Weapon,  CameraPosition = new Vector3(1.5f, 1.2f, -0.70098f),   LookPosition = new Vector3(0f, 1.2f, -0.70098f) },
        new FCloseUpSetting { WeaponType = EWeaponMeleeType.Knife,         CameraPosition = new Vector3(1.5f, 1.2f, -0.5740735f), LookPosition = new Vector3(0f, 1.2f, -0.5740735f) },
    };
    [Tooltip("무기별 암살 카메라 경로 — 등록된 무기는 진행도에 따라 이동 (없으면 위 고정 위치 사용)")]
    [SerializeField] private List<FCloseUpPath> CloseUpPaths = new List<FCloseUpPath>
    {
        new FCloseUpPath
        {
            WeaponType      = EWeaponMeleeType.Knife,
            ReturnStartTime = 0.78f,
            Keyframes       = new List<FCloseUpKeyframe>
            {
                new FCloseUpKeyframe { Time = 0.00f, CameraPosition = new Vector3(0.85f, 1.15f, -2.15f), LookPosition = new Vector3(0f, 1.35f, -0.45f), FovOffset = -4f,  Roll = -2f },
                new FCloseUpKeyframe { Time = 0.22f, CameraPosition = new Vector3(1.25f, 1.05f, -0.20f), LookPosition = new Vector3(0f, 1.30f, -0.35f), FovOffset = -10f, Roll = -5f },
                new FCloseUpKeyframe { Time = 0.55f, CameraPosition = new Vector3(1.45f, 1.30f, -0.95f), LookPosition = new Vector3(0f, 1.15f, -0.35f), FovOffset = -5f,  Roll = -2f },
                new FCloseUpKeyframe { Time = 0.80f, CameraPosition = new Vector3(0.75f, 1.55f, -2.25f), LookPosition = new Vector3(0f, 1.30f, -0.50f), FovOffset = 0f,   Roll = 0f  },
            }
        }
    };
    [Header("손목시계 클로즈업")]
    [Tooltip("시계 볼 때 카메라 위치 — 플레이어 발 기준 (X 오른쪽 · Y 높이 · Z 앞)")]
    [SerializeField] private Vector3 WatchCameraPosition = new Vector3(0.3f, 1.75f, -0.3f);
    [Tooltip("시계 볼 때 바라볼 점 — 플레이어 발 기준 (기본값은 CheckWatch_Loop 자세의 왼쪽 손목)")]
    [SerializeField] private Vector3 WatchLookPosition = new Vector3(0.14f, 1.33f, 0.32f);
    private static readonly FCloseUpSetting DefaultCloseUp = new FCloseUpSetting { CameraPosition = new Vector3(1.5f, 1.2f, -0.6f), LookPosition = new Vector3(0f, 1.2f, -0.6f) }; // 목록에 없는 무기

    [Header("흔들림")]
    [Tooltip("흔들림 빠르기 — 클수록 잘게 떨림")]
    [SerializeField] private float ShakeFrequency = 25f;

    private CameraController Controller;
    private Vector3    CloseUpPosition;  // 클로즈업 카메라 위치 (월드)
    private Quaternion CloseUpRotation;  // 클로즈업 카메라 방향
    private float      CloseUpFovOffset; // 클로즈업 시야각 변화 (도)
    private float      DefaultFov;       // 원래 카메라 시야각 (도)
    private bool       HasDefaultFov;    // 원래 시야각을 저장했는지
    private bool       IsCloseUp;        // 클로즈업 중 (false면 원래 자리로 복귀)
    private float      CloseUpWeight;    // 0 = 원래 자리 · 1 = 클로즈업 위치
    private float      ShakeStrength;    // 흔들림 세기 (m)
    private float      ShakeDuration;    // 흔들림 전체 시간
    private float      ShakeTime;        // 남은 흔들림 시간
    private bool       IsApplied;        // 연출이 카메라 위치를 바꿔 둔 상태인지
    private FCloseUpPath? ActivePath;    // 진행 중인 암살 카메라 경로 (없으면 고정 클로즈업)
    private Vector3       PathOriginPos; // 경로 기준 원점 (암살 시작 시점 좀비 위치)
    private Quaternion    PathOriginRot; // 경로 기준 회전 (암살 시작 시점 좀비 방향)
    private Func<float>   PathProgress;  // 암살 진행도 조회 함수 (0~1)
    private bool          IsPathMirrored; // 왼손 무기 좌우 반전 여부


    private void Awake()
    {
        Controller = GetComponent<CameraController>();
    }

    // 히트 스톱(게임 시간 정지) 중에도 움직이도록 실제 시간 사용
    private void LateUpdate()
    {
        if (Controller.MainCamera == null) return; // 카메라 준비 전

        // CAS 카메라가 방금 계산한 자리 = 원래 카메라 자리 — 월드 UI 카메라를 같은 자리로, 벽에 줄어든 거리 기록
        Transform main = Controller.MainCamera.transform;
        Vector3    basePosition = main.position;
        Quaternion baseRotation = main.rotation;
        Controller.WorldUICamera.transform.SetPositionAndRotation(basePosition, baseRotation);
        if (Mgr_Camera.Inst.Target != null) Controller.SetDistance(Vector3.Distance(basePosition, Mgr_Camera.Inst.Target.position));

        if (!HasDefaultFov)
        {
            DefaultFov    = Controller.MainCamera.fieldOfView;
            HasDefaultFov = true;
        }

        // 경로 클로즈업 — 암살 진행도에 따라 목표 위치 · 시야각 갱신
        if (ActivePath.HasValue) UpdatePathPose(ActivePath.Value);

        float time = IsCloseUp ? CloseUpInTime : CloseUpOutTime;
        CloseUpWeight = Mathf.MoveTowards(CloseUpWeight, IsCloseUp ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(time, 0.01f));
        if (ShakeTime > 0f) ShakeTime -= Time.unscaledDeltaTime;

        if (CloseUpWeight <= 0f && ShakeTime <= 0f)
        {
            if (IsApplied) ResetPose(); // 연출 끝 — 원래 자리로 정리
            return;
        }

        // 원래 위치 → 클로즈업 위치 섞기
        float t = Mathf.SmoothStep(0f, 1f, CloseUpWeight);
        Vector3    position = Vector3.Lerp(basePosition, CloseUpPosition, t);
        Quaternion rotation = Quaternion.Slerp(baseRotation, CloseUpRotation, t);
        float      fov      = DefaultFov + CloseUpFovOffset * t;

        // 흔들림 — 남은 시간만큼 약해짐
        if (ShakeTime > 0f)
        {
            float power = ShakeStrength * Mathf.Clamp01(ShakeTime / ShakeDuration);
            float noise = Time.unscaledTime * ShakeFrequency;
            Vector3 shake = new Vector3(Mathf.PerlinNoise(noise, 0f) - 0.5f, Mathf.PerlinNoise(0f, noise) - 0.5f, 0f) * 2f * power;
            position += rotation * shake;
        }

        Controller.MainCamera.transform.SetPositionAndRotation(position, rotation);
        Controller.WorldUICamera.transform.SetPositionAndRotation(position, rotation);
        Controller.MainCamera.fieldOfView    = fov;
        Controller.WorldUICamera.fieldOfView = fov;
        IsApplied = true;
    }


    // 클로즈업 시작 — position에서 lookAt 지점을 바라봄
    public void PlayCloseUp(Vector3 position, Vector3 lookAt)
    {
        ActivePath       = null;
        CloseUpPosition  = position;
        CloseUpRotation  = Quaternion.LookRotation(lookAt - position);
        CloseUpFovOffset = 0f;
        IsCloseUp        = true;
    }

    // 암살 클로즈업 — 무기별 위치를 좀비 위치 · 방향 기준으로 계산 (Character_Player.Assassinate에서 호출)
    public void PlayAssassinateCloseUp(EWeaponMeleeType weaponType, Transform zombie, Func<float> progressGetter = null, bool isMirrored = false)
    {
        // 경로가 등록된 무기면 진행도 기반 궤적 재생
        if (TryGetCloseUpPath(weaponType, out FCloseUpPath path))
        {
            ActivePath     = path;
            PathOriginPos  = zombie.position;
            PathOriginRot  = zombie.rotation;
            PathProgress   = progressGetter;
            IsPathMirrored = isMirrored;
            IsCloseUp      = true;
            UpdatePathPose(path);
            return;
        }

        FCloseUpSetting setting = DefaultCloseUp;
        foreach (FCloseUpSetting entry in CloseUpSettings)
        {
            if (entry.WeaponType != weaponType) continue;
            setting = entry;
            break;
        }

        PlayCloseUp(zombie.TransformPoint(setting.CameraPosition), zombie.TransformPoint(setting.LookPosition));
    }

    // 손목시계 클로즈업 — 플레이어 위치 · 방향 기준 (Mgr_PlayerController/OnWatch에서 호출)
    public void PlayWatchCloseUp(Transform player)
    {
        PlayCloseUp(player.TransformPoint(WatchCameraPosition), player.TransformPoint(WatchLookPosition));
    }

    // 클로즈업 종료 — 원래 자리로 복귀
    public void StopCloseUp()
    {
        IsCloseUp = false;
    }

    // 흔들림 — strength(m) 세기로 duration초 동안
    public void Shake(float strength, float duration)
    {
        ShakeStrength = strength;
        ShakeDuration = Mathf.Max(duration, 0.01f);
        ShakeTime     = ShakeDuration;
    }

    // 무기 종류의 암살 경로 찾기 — 키프레임이 2개 이상일 때만 유효
    private bool TryGetCloseUpPath(EWeaponMeleeType weaponType, out FCloseUpPath path)
    {
        foreach (FCloseUpPath entry in CloseUpPaths)
        {
            if (entry.WeaponType != weaponType) continue;
            if (entry.Keyframes == null || entry.Keyframes.Count < 2) continue;
            path = entry;
            return true;
        }

        path = default;
        return false;
    }

    // 암살 진행도에 맞는 카메라 위치 · 방향 · 시야각 계산 (Catmull-Rom 곡선 보간)
    private void UpdatePathPose(FCloseUpPath path)
    {
        float progress = PathProgress != null ? Mathf.Clamp01(PathProgress()) : 0f;
        if (IsCloseUp && path.ReturnStartTime < 1f && progress >= path.ReturnStartTime) IsCloseUp = false; // 마무리 구간 선복귀

        List<FCloseUpKeyframe> keys = path.Keyframes;
        int last = keys.Count - 1;
        int i1   = 0;
        while (i1 < last - 1 && progress >= keys[i1 + 1].Time) i1++;

        int   i2       = Mathf.Min(i1 + 1, last);
        int   i0       = Mathf.Max(i1 - 1, 0);
        int   i3       = Mathf.Min(i2 + 1, last);
        float span     = keys[i2].Time - keys[i1].Time;
        float segmentT = span > 0.0001f ? Mathf.Clamp01((progress - keys[i1].Time) / span) : 1f;

        Vector3 localCam  = EvaluateCatmullRom(keys[i0].CameraPosition, keys[i1].CameraPosition, keys[i2].CameraPosition, keys[i3].CameraPosition, segmentT);
        Vector3 localLook = EvaluateCatmullRom(keys[i0].LookPosition,   keys[i1].LookPosition,   keys[i2].LookPosition,   keys[i3].LookPosition,   segmentT);
        float   smoothT   = Mathf.SmoothStep(0f, 1f, segmentT);
        float   fovOffset = Mathf.Lerp(keys[i1].FovOffset, keys[i2].FovOffset, smoothT);
        float   roll      = Mathf.Lerp(keys[i1].Roll,      keys[i2].Roll,      smoothT);

        if (IsPathMirrored)
        {
            localCam.x  = -localCam.x;
            localLook.x = -localLook.x;
            roll        = -roll;
        }

        Vector3 worldCam  = PathOriginPos + PathOriginRot * localCam;
        Vector3 worldLook = PathOriginPos + PathOriginRot * localLook;
        CloseUpPosition   = worldCam;
        CloseUpRotation   = Quaternion.LookRotation(worldLook - worldCam) * Quaternion.Euler(0f, 0f, roll);
        CloseUpFovOffset  = fovOffset;
    }

    // Catmull-Rom 곡선 보간 — 키프레임 사이를 호(arc) 형태로 부드럽게 연결
    private static Vector3 EvaluateCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((2f * p1)
            + (-p0 + p2) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
            + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    // 카메라를 CameraController가 정한 자리로 되돌림 — 위치 · 방향은 CAS 카메라가 매 프레임 다시 계산
    private void ResetPose()
    {
        foreach (Camera cam in new[] { Controller.MainCamera, Controller.WorldUICamera })
        {
            if (HasDefaultFov) cam.fieldOfView = DefaultFov;
        }
        ActivePath       = null;
        PathProgress     = null;
        CloseUpFovOffset = 0f;
        IsApplied        = false;
    }
}
