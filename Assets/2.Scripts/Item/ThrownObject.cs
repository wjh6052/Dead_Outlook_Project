using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// 던진 물건 — 물리로 날아가다 부딪히면 그 자리에서 소음 내고 사라짐 (PlayerThrow/Release가 생성)
public class ThrownObject : MonoBehaviour
{
    private const float LifeTime        = 10f; // 아무것도 안 맞으면 이 시간 뒤 삭제 (초)
    private const float NavSampleRadius = 3f;  // 소음 위치를 NavMesh 위로 옮길 때 찾는 거리 (m) — 경로 계산은 NavMesh 위에서만 됨

    private ENoiseType NoiseType; // 부딪힐 때 소음 종류
    private bool       IsBroken;  // 이미 깨짐 — 소음 한 번만


    private void Start()
    {
        Destroy(gameObject, LifeTime);
    }

    // 부딪힘 — 소음 후 삭제 (깨지는 효과 · 소리는 추후)
    private void OnCollisionEnter(Collision collision)
    {
        if (IsBroken) return;
        IsBroken = true;
        if (NoiseType == ENoiseType.GlassBreak) Mgr_Sound.Inst.PlayAt(ESoundType.GlassBreak, transform.position); // 깨지는 소리 — 부딪힌 자리에서

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, NavSampleRadius, NavMesh.AllAreas))
            transform.position = hit.position; // 벽 · 공중에서 깨져도 가까운 바닥 기준으로 소음

        Mgr_Noise.Inst.MakeNoise(gameObject, NoiseType);
        Destroy(gameObject);
    }


    // 던진 물건 생성 — 아이템 프리팹으로 만들고 바닥 아이템 · 장착 기능은 끔, 던진 사람과는 부딪히지 않음
    public static void Spawn(Item_Throwable item, Vector3 position, Vector3 velocity, GameObject thrower)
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

        go.AddComponent<ThrownObject>().NoiseType = item.NoiseType;
    }
}
