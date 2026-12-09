using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// 던진 물건 — 물리로 날아가다 부딪히면 그 자리에서 소음 내고 사라짐 (PlayerThrow/Release가 생성) · 다시 주울 물건은 멈추면 바닥 아이템으로
public class ThrownObject : MonoBehaviour
{
    private const float LifeTime        = 10f; // 아무것도 안 맞으면 이 시간 뒤 삭제 (초)
    private const float NavSampleRadius = 3f;  // 소음 위치를 NavMesh 위로 옮길 때 찾는 거리 (m) — 경로 계산은 NavMesh 위에서만 됨
    private const float SettleSpeed     = 0.1f; // 이 속도 아래면 멈춘 것으로 (m/s)
    private const float SettleDuration  = 0.3f; // 이 시간 동안 멈춰 있으면 바닥 아이템으로 (초) — 튀어 오른 꼭대기에서 바뀌지 않게

    private ENoiseType     NoiseType;  // 부딪힐 때 소음 종류
    private bool           IsBroken;   // 이미 깨짐 — 소음 한 번만
    private Item_Throwable PickupItem; // 멈추면 바닥에 놓을 아이템 (null = 부딪히면 부서짐)
    private Rigidbody      Rb;         // 멈췄는지 확인용
    private float          SpawnTime;  // 던진 시각
    private float          StillTime;  // 계속 멈춰 있던 시간 (초)


    private void Start()
    {
        SpawnTime = Time.time;
        if (PickupItem == null) Destroy(gameObject, LifeTime);
    }

    // 다시 주울 물건 — 부딪힌 뒤 멈추면 바닥 아이템으로, 오래 안 맞으면 삭제
    private void FixedUpdate()
    {
        if (PickupItem == null) return;

        if (Time.time - SpawnTime > LifeTime)
        {
            if (IsBroken) ToFloorItem(); // 계속 굴러가도 그 자리에
            else Destroy(gameObject);    // 아무것도 안 맞음 — 맵 밖으로 떨어짐
            return;
        }

        if (!IsBroken) return; // 아직 날아가는 중
        bool still = Rb.linearVelocity.sqrMagnitude < SettleSpeed * SettleSpeed;
        StillTime = still ? StillTime + Time.fixedDeltaTime : 0f;
        if (StillTime >= SettleDuration) ToFloorItem();
    }

    // 부딪힘 — 소음 후 삭제 (깨지는 효과 · 소리는 추후)
    private void OnCollisionEnter(Collision collision)
    {
        if (IsBroken) return;
        IsBroken = true;
        if (NoiseType == ENoiseType.GlassBreak) Mgr_Sound.Inst.PlayAt(ESoundType.GlassBreak, transform.position); // 깨지는 소리 — 부딪힌 자리에서

        Vector3 hitPosition = transform.position; // 다시 주울 물건은 소음 뒤 이 자리로 되돌림
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, NavSampleRadius, NavMesh.AllAreas))
            transform.position = hit.position; // 벽 · 공중에서 깨져도 가까운 바닥 기준으로 소음

        Mgr_Noise.Inst.MakeNoise(gameObject, NoiseType);
        if (PickupItem != null) { transform.position = hitPosition; return; } // 다시 주울 물건 — 계속 굴러감
        Destroy(gameObject);
    }


    // 던진 물건 생성 — 아이템 프리팹으로 만들고 바닥 아이템 · 장착 기능은 끔, 던진 사람과는 부딪히지 않음
    // throwCount : 이번까지 던진 횟수 — 최대 사용 횟수 미만이면 멈춘 뒤 다시 주울 수 있음
    public static void Spawn(Item_Throwable item, int throwCount, Vector3 position, Vector3 velocity, GameObject thrower)
    {
        if (item.Prefab == null) { Debug.LogWarning($"[ThrownObject] 프리팹 없음 — {item.ID}"); return; }

        GameObject go = Instantiate(item.Prefab, position, Random.rotation);
        go.tag = "Untagged"; // 상호작용 레이저에 안 걸리게
        foreach (Interactable interactable in go.GetComponentsInChildren<Interactable>(true)) Destroy(interactable);
        foreach (EquipItem equip in go.GetComponentsInChildren<EquipItem>(true)) Destroy(equip);

        if (Mgr_Map.Inst.CurrentMap != null) SceneManager.MoveGameObjectToScene(go, Mgr_Map.Inst.CurrentMap.gameObject.scene); // 맵과 함께 정리

        Collider[] own = go.GetComponentsInChildren<Collider>(true);
        foreach (Collider throwerCol in thrower.GetComponentsInChildren<Collider>(true))
            foreach (Collider col in own) Physics.IgnoreCollision(col, throwerCol);

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = go.AddComponent<Rigidbody>();
        rb.isKinematic            = false;
        rb.useGravity             = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // 빠르게 날아도 벽 통과 안 함
        rb.linearVelocity         = velocity;
        rb.angularVelocity        = Random.insideUnitSphere * 10f; // 빙글빙글

        ThrownObject thrown = go.AddComponent<ThrownObject>();
        thrown.NoiseType = item.NoiseType;
        thrown.Rb        = rb;
        if (!item.IsBrokenAt(throwCount))
        {
            Item_Throwable pickup = (Item_Throwable)Mgr_Item.Inst.GetItem(item.ID); // 새 1개
            pickup.LoadThrowCounts(new List<float> { throwCount });
            thrown.PickupItem = pickup;
        }
    }

    // 바닥 아이템으로 바꾸기 — 멈춘 자리에 던진 횟수 그대로 (맵 등록 · 저장은 Mgr_Item/SpawnItem)
    private void ToFloorItem()
    {
        Mgr_Item.Inst.SpawnItem(PickupItem, transform.position);
        PickupItem = null;
        Destroy(gameObject);
    }
}
