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

    private Character_Zombie        Prefab;                        // 좀비 프리팹
    private readonly List<Vector3>  Used = new List<Vector3>();    // 이번 방문에 좀비를 놓은 위치


    // 구역에 count마리 생성 — 시작 지점 minDistance 안 · 다른 좀비와 가까운 곳 제외, 생성한 좀비 목록 반환 (자리가 없으면 거기서 멈춤)
    public List<Character_Zombie> SpawnZone(ZombieZone zone, int count, Vector3 avoidPoint, float minDistance, Scene scene)
    {
        List<Character_Zombie> spawned = new List<Character_Zombie>();
        if (!LoadPrefab()) return spawned;

        BoxCollider box = zone.GetComponent<BoxCollider>();
        for (int i = 0; i < count; i++)
        {
            if (!TryFindPoint(box, avoidPoint, minDistance, out Vector3 point))
            {
                Debug.LogWarning($"[FieldZombieSpawner] {zone.name} 자리 부족 — {i}/{count}마리만 생성");
                break;
            }
            spawned.Add(Create(point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), System.Guid.NewGuid().ToString(), scene));
        }
        return spawned;
    }

    // 저장된 시체용 좀비 생성 — 씬에 없는 스폰 좀비 (눕히기는 MapController_Field에서 LoadCorpse)
    public Character_Zombie SpawnCorpse(FZombieSave save, Scene scene)
    {
        if (!LoadPrefab()) return null;
        return Create(save.Position, save.Rotation, save.ZombieId, scene);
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

    // 구역 박스 안 무작위 점 → NavMesh 위 — 박스 밖 · 시작 지점 근처 · 다른 좀비 근처면 다시 뽑음
    private bool TryFindPoint(BoxCollider box, Vector3 avoidPoint, float minDistance, out Vector3 point)
    {
        point = Vector3.zero;
        Vector3 half = box.size * 0.5f;
        for (int t = 0; t < TriesPerZombie; t++)
        {
            Vector3 local = box.center + new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.z, half.z));
            if (!NavMesh.SamplePosition(box.transform.TransformPoint(local), out NavMeshHit hit, NavSampleRadius + half.y, NavMesh.AllAreas)) continue;

            Vector3 inBox = box.transform.InverseTransformPoint(hit.position) - box.center;
            if (Mathf.Abs(inBox.x) > half.x || Mathf.Abs(inBox.z) > half.z) continue; // 구역 밖으로 밀림
            if (Vector3.Distance(hit.position, avoidPoint) < minDistance) continue;   // 시작 지점 근처
            if (Used.Exists(used => Vector3.Distance(used, hit.position) < MinZombieGap)) continue; // 다른 좀비와 겹침

            point = hit.position;
            return true;
        }
        return false;
    }

    // 프리팹 불러오기 — 없으면 에러 로그 후 false
    private bool LoadPrefab()
    {
        if (Prefab == null) Prefab = Resources.Load<Character_Zombie>(PrefabPath);
        if (Prefab == null) Debug.LogError($"[FieldZombieSpawner] 프리팹 없음 — Resources/{PrefabPath}");
        return Prefab != null;
    }
}
