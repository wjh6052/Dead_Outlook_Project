using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// 필드 좀비 생성 — 구역 안 NavMesh 위 무작위 위치 · 저장된 시체 되살리기 (MapController_Field가 맵 준비 때 사용)
public class FieldZombieSpawner
{
    private const string PrefabPath      = "Prefab/Zombie"; // 좀비 프리팹 (Resources)
    private const int    TriesPerZombie  = 20; // 한 마리 자리 찾기 시도 횟수
    private const float  NavSampleRadius = 2f; // 뽑은 점을 NavMesh 위로 옮길 때 찾는 거리 (m, 구역 높이 절반을 더함)
    private const float  MinZombieGap    = 1f; // 좀비끼리 최소 간격 (m)
    private const float  SpawnClearance  = 0.3f; // 좀비 콜라이더 바깥으로 비워 둘 거리 (m) — 가구 · 벽 틈 스폰 방지
    private const float  SpawnFloorGap   = 0.1f; // 비움 검사 캡슐을 바닥에서 띄우는 높이 (m)
    private const int    SpawnBlockMask  = 1;    // 비움 검사 레이어 — Default (맵, NavMesh 굽기와 같음)

    private Character_Zombie        Prefab;                        // 좀비 프리팹
    private readonly List<Vector3>  Used = new List<Vector3>();    // 이번 방문에 좀비를 놓은 위치


    // 구역에 저장된 살아 있는 좀비(같은 ID · 아이템) + 새 좀비 newCount마리 생성 — 시작 지점 minDistance 안 · 다른 좀비와 가까운 곳 제외, 생성한 좀비 목록 반환 (자리가 없으면 거기서 멈춤)
    public List<Character_Zombie> SpawnZone(ZombieZone zone, List<FZombieSave> aliveSaves, int newCount, Vector3 avoidPoint, float minDistance, Scene scene)
    {
        List<Character_Zombie> spawned = new List<Character_Zombie>();
        if (!LoadPrefab()) return spawned;

        BoxCollider box = zone.GetComponent<BoxCollider>();
        int count = aliveSaves.Count + newCount; // 저장된 좀비 먼저, 그다음 새 좀비
        for (int i = 0; i < count; i++)
        {
            if (!TryFindPoint(box, avoidPoint, minDistance, out Vector3 point))
            {
                Debug.LogWarning($"[FieldZombieSpawner] {zone.name} 자리 부족 — {i}/{count}마리만 생성");
                break;
            }

            bool isSaved = i < aliveSaves.Count;
            string id = isSaved ? aliveSaves[i].ZombieId : System.Guid.NewGuid().ToString();
            Character_Zombie zombie = Create(point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), id, scene);
            zombie.SetZoneId(zone.ZoneId);
            if (isSaved) zombie.InventoryComp.LoadCorpseItems(aliveSaves[i].Equips); // 저장된 아이템 — 시작 아이템 대신
            spawned.Add(zombie);
        }
        return spawned;
    }

    // 저장된 시체용 좀비 생성 — 씬에 없는 스폰 좀비 (눕히기는 MapController_Field에서 LoadCorpse)
    public Character_Zombie SpawnCorpse(FZombieSave save, Scene scene)
    {
        if (!LoadPrefab()) return null;
        Character_Zombie zombie = Create(save.Position, save.Rotation, save.ZombieId, scene);
        zombie.SetZoneId(save.ZoneId); // 구역 인원 계산 · 다음 저장용
        return zombie;
    }

    // 좀비 하나 생성 — 맵 씬으로 옮겨 맵과 함께 정리, 저장용 ID 지정
    private Character_Zombie Create(Vector3 position, Quaternion rotation, string id, Scene scene)
    {
        Character_Zombie zombie = Object.Instantiate(Prefab, position, rotation);
        SceneManager.MoveGameObjectToScene(zombie.gameObject, scene);
        zombie.SetSpawnId(id);
        Used.Add(position);
        return zombie;
    }

    // 구역 박스 안 무작위 점 → NavMesh 위 — 박스 밖 · 시작 지점 근처 · 다른 좀비 근처 · 가구 · 벽에 가까우면 다시 뽑음
    private bool TryFindPoint(BoxCollider box, Vector3 avoidPoint, float minDistance, out Vector3 point)
    {
        point = Vector3.zero;
        Vector3 half = box.size * 0.5f;
        for (int t = 0; t < TriesPerZombie; t++)
        {
            Vector3 local = box.center + new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.z, half.z));
            if (!NavMesh.SamplePosition(box.transform.TransformPoint(local), out NavMeshHit hit, NavSampleRadius + half.y, NavMesh.AllAreas)) continue;

            Vector3 inBox = box.transform.InverseTransformPoint(hit.position) - box.center;
            if (Mathf.Abs(inBox.x) > half.x || Mathf.Abs(inBox.y) > half.y || Mathf.Abs(inBox.z) > half.z) continue; // 구역 밖으로 밀림 (높이 포함 — 계단 · 다른 층 제외)
            if (Vector3.Distance(hit.position, avoidPoint) < minDistance) continue;   // 시작 지점 근처
            if (Used.Exists(used => Vector3.Distance(used, hit.position) < MinZombieGap)) continue; // 다른 좀비와 겹침
            if (!HasClearance(hit.position)) continue; // 가구 · 벽에 너무 가까움

            point = hit.position;
            return true;
        }
        return false;
    }

    // 스폰 자리 비움 확인 — 좀비 캡슐보다 SpawnClearance만큼 큰 캡슐이 맵 콜라이더에 닿지 않으면 true
    private bool HasClearance(Vector3 point)
    {
        CapsuleCollider capsule = Prefab.GetComponent<CapsuleCollider>();
        if (capsule == null) return true; // 캡슐이 없으면 검사 생략

        float   radius = capsule.radius + SpawnClearance;
        Vector3 bottom = point + Vector3.up * (radius + SpawnFloorGap);
        Vector3 top    = point + Vector3.up * Mathf.Max(capsule.height - radius, radius + SpawnFloorGap);
        return !Physics.CheckCapsule(bottom, top, radius, SpawnBlockMask, QueryTriggerInteraction.Ignore);
    }

    // 프리팹 불러오기 — 없으면 에러 로그 후 false
    private bool LoadPrefab()
    {
        if (Prefab == null) Prefab = Resources.Load<Character_Zombie>(PrefabPath);
        if (Prefab == null) Debug.LogError($"[FieldZombieSpawner] 프리팹 없음 — Resources/{PrefabPath}");
        return Prefab != null;
    }
}
