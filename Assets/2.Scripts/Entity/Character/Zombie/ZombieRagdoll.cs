using System.Collections.Generic;
using UnityEngine;

// 좀비 래그돌 — 사망 동작이 끝나면 물리로 쓰러지고, 멈추면 굳힘 · 자세 저장/복원
public class ZombieRagdoll : MonoBehaviour
{
    [Tooltip("사망 동작이 끝나지 않아도 래그돌로 넘어가는 최대 대기 시간 (초)")]
    [SerializeField] private float MaxWaitTime = 6f;
    [Tooltip("래그돌이 움직이는 최대 시간 (초) — 지나면 멈추지 않아도 굳힘")]
    [SerializeField] private float MaxSimulateTime = 5f;

    private Animator         Anim;              // 자식 모델의 애니메이터
    private Rigidbody[]      Bodies;            // 뼈 Rigidbody (부모 → 자식 순서)
    private List<Collider>   BoneCols = new List<Collider>(); // 뼈 콜라이더

    private int   WaitStateHash; // 끝나기를 기다리는 사망 동작 상태
    private bool  IsWaiting;     // 사망 동작 재생 중 — 끝나면 래그돌
    private bool  IsSimulating;  // 물리로 쓰러지는 중
    private float Timer;         // 대기 · 물리 경과 시간

    public bool IsRagdoll { get; private set; } // 래그돌 상태 (움직이는 중 · 굳힘 포함)


    private void Awake()
    {
        Anim = GetComponentInChildren<Animator>();
        Rigidbody rootBody = GetComponent<Rigidbody>();

        List<Rigidbody> bodies = new List<Rigidbody>();
        foreach (Rigidbody rb in Anim.GetComponentsInChildren<Rigidbody>(true))
        {
            if (rb == rootBody) continue; // 루트 몸통 Rigidbody 제외
            bodies.Add(rb);
            BoneCols.AddRange(rb.GetComponents<Collider>());
        }
        Bodies = bodies.ToArray();
    }

    private void Update()
    {
        if (IsWaiting)
        {
            Timer += Time.deltaTime;
            AnimatorStateInfo info = Anim.GetCurrentAnimatorStateInfo(0);
            bool isEnd = !Anim.IsInTransition(0) && info.shortNameHash == WaitStateHash && info.normalizedTime >= 1f;
            if (isEnd || Timer >= MaxWaitTime) SetRagdoll(true);
            return;
        }

        if (!IsSimulating) return;

        Timer += Time.deltaTime;
        if (Timer >= MaxSimulateTime || IsAllSleeping()) Freeze();
    }


    // 사망 동작이 끝나면 래그돌 — 상태가 없으면 바로 (Character_Zombie.OnDeath에서 호출)
    public void PlayAfterState(string stateName)
    {
        WaitStateHash = Animator.StringToHash(stateName);
        if (string.IsNullOrEmpty(stateName) || !Anim.HasState(0, WaitStateHash)) { SetRagdoll(true); return; }

        IsWaiting = true;
        Timer     = 0f;
    }

    // 래그돌 켜기 · 끄기 — 끄면 애니메이터로 되돌림 (Revive에서 끔)
    public void SetRagdoll(bool isOn)
    {
        IsWaiting    = false;
        IsSimulating = isOn;
        IsRagdoll    = isOn;
        Timer        = 0f;

        Anim.enabled = !isOn;
        foreach (Rigidbody rb in Bodies)
        {
            rb.isKinematic   = !isOn;
            rb.interpolation = isOn ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        }
        foreach (Collider col in BoneCols) col.enabled = isOn;
    }

    // 멈춘 래그돌 굳힘 — 물리 끄고 뼈 콜라이더 끔 (길을 막지 않음, 뒤지기는 시체 콜라이더)
    private void Freeze()
    {
        IsSimulating = false;
        foreach (Rigidbody rb in Bodies)
        {
            rb.isKinematic   = true;
            rb.interpolation = RigidbodyInterpolation.None;
        }
        foreach (Collider col in BoneCols) col.enabled = false;
    }

    private bool IsAllSleeping()
    {
        foreach (Rigidbody rb in Bodies) if (!rb.IsSleeping()) return false;
        return true;
    }

    // 래그돌 자세 — 뼈마다 루트 기준 위치 · 회전, 래그돌이 아니면 null (Mgr_Save.SaveZombies에서 호출)
    public List<FBonePose> GetPose()
    {
        if (!IsRagdoll) return null;

        List<FBonePose> pose = new List<FBonePose>(Bodies.Length);
        foreach (Rigidbody rb in Bodies)
        {
            Transform bone = rb.transform;
            pose.Add(new FBonePose
            {
                Position = transform.InverseTransformPoint(bone.position),
                Rotation = Quaternion.Inverse(transform.rotation) * bone.rotation,
            });
        }
        return pose;
    }

    // 저장된 자세로 굳힌 래그돌 — 뼈 수가 다르면 실패 (Character_Zombie.LieDead에서 호출)
    public bool ApplyPose(List<FBonePose> pose)
    {
        if (pose == null || pose.Count != Bodies.Length) return false;

        SetRagdoll(true);
        for (int i = 0; i < Bodies.Length; i++) // 부모 → 자식 순서라 부모를 먼저 놓음
            Bodies[i].transform.SetPositionAndRotation(transform.TransformPoint(pose[i].Position), transform.rotation * pose[i].Rotation);
        Freeze();
        return true;
    }

    // point에서 가장 가까운 뼈 콜라이더 표면 — 꺼진 콜라이더도 모양으로 계산 (Character_Zombie.GetHitPoint에서 호출)
    public Vector3 GetClosestSurfacePoint(Vector3 point)
    {
        Vector3 closest     = point; // 뼈 콜라이더가 없으면 그대로
        float   minDistance = float.MaxValue;
        foreach (Collider col in BoneCols)
        {
            Vector3 surface = ColliderSurface.GetSurfacePoint(col, point, out float distance);
            if (distance >= minDistance) continue;
            minDistance = distance;
            closest     = surface;
        }
        return closest;
    }
}
