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
    private static readonly FCloseUpSetting DefaultCloseUp = new FCloseUpSetting { CameraPosition = new Vector3(1.5f, 1.2f, -0.6f), LookPosition = new Vector3(0f, 1.2f, -0.6f) }; // 목록에 없는 무기

    [Header("흔들림")]
    [Tooltip("흔들림 빠르기 — 클수록 잘게 떨림")]
    [SerializeField] private float ShakeFrequency = 25f;

    private CameraController Controller;
    private Vector3    CloseUpPosition; // 클로즈업 카메라 위치 (월드)
    private Quaternion CloseUpRotation; // 클로즈업 카메라 방향
    private bool       IsCloseUp;       // 클로즈업 중 (false면 원래 자리로 복귀)
    private float      CloseUpWeight;   // 0 = 원래 자리 · 1 = 클로즈업 위치
    private float      ShakeStrength;   // 흔들림 세기 (m)
    private float      ShakeDuration;   // 흔들림 전체 시간
    private float      ShakeTime;       // 남은 흔들림 시간
    private bool       IsApplied;       // 연출이 카메라 위치를 바꿔 둔 상태인지


    private void Awake()
    {
        Controller = GetComponent<CameraController>();
    }

    // 히트 스톱(게임 시간 정지) 중에도 움직이도록 실제 시간 사용
    private void LateUpdate()
    {
        if (Controller.MainCamera == null) return; // 카메라 준비 전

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
        Vector3    position = Vector3.Lerp(transform.TransformPoint(Controller.Offset), CloseUpPosition, t);
        Quaternion rotation = Quaternion.Slerp(transform.rotation, CloseUpRotation, t);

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
        IsApplied = true;
    }


    // 클로즈업 시작 — position에서 lookAt 지점을 바라봄
    public void PlayCloseUp(Vector3 position, Vector3 lookAt)
    {
        CloseUpPosition = position;
        CloseUpRotation = Quaternion.LookRotation(lookAt - position);
        IsCloseUp       = true;
    }

    // 암살 클로즈업 — 무기별 위치를 좀비 위치 · 방향 기준으로 계산 (Character_Player.Assassinate에서 호출)
    public void PlayAssassinateCloseUp(EWeaponMeleeType weaponType, Transform zombie)
    {
        FCloseUpSetting setting = DefaultCloseUp;
        foreach (FCloseUpSetting entry in CloseUpSettings)
        {
            if (entry.WeaponType != weaponType) continue;
            setting = entry;
            break;
        }

        PlayCloseUp(zombie.TransformPoint(setting.CameraPosition), zombie.TransformPoint(setting.LookPosition));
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

    // 카메라를 CameraController가 정한 자리로 되돌림
    private void ResetPose()
    {
        foreach (Camera cam in new[] { Controller.MainCamera, Controller.WorldUICamera })
        {
            cam.transform.localPosition = Controller.Offset;
            cam.transform.localRotation = Quaternion.identity;
        }
        IsApplied = false;
    }
}
