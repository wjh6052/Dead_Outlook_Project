using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// 임팩트 종류 — 맞았을 때 튀는 이펙트
public enum EImpactType
{
    Blood_Slash, // 베기 피
    Blood_Blunt, // 둔기 피
}

// 임팩트 강도 — 튀는 양
public enum EImpactStrength
{
    Normal, // 노말
    Heavy,  // 많음
}

// 임팩트 종류별 강도 프리팹
[System.Serializable]
public struct FImpactPrefab
{
    [Tooltip("임팩트 종류")]
    public EImpactType Type;   // 임팩트 종류
    [Tooltip("노말 강도 프리팹 — 루트에 ParticleSystem, 로컬 +Z로 뿜음")]
    [FormerlySerializedAs("Prefab")]
    public GameObject  Normal; // 노말 프리팹
    [Tooltip("많음 강도 프리팹 — 노말보다 많이 튐")]
    public GameObject  Heavy;  // 많음 프리팹
}

public class Mgr_VFX : MonoBehaviour
{
    [Tooltip("임팩트 종류마다 한 줄 — 같은 종류가 여러 줄이면 첫 줄만 씀")]
    [SerializeField] private FImpactPrefab[] ImpactPrefabs;

    private Dictionary<EImpactType, FImpactPrefab> ImpactTable = new Dictionary<EImpactType, FImpactPrefab>(); // 임팩트 종류 → 강도별 프리팹

    public static Mgr_VFX Inst { get; private set; }

    // 싱글톤 등록 + 임팩트 종류별 표
    private void Awake()
    {
        Inst = this;

        ImpactTable.Clear();
        foreach (FImpactPrefab impact in ImpactPrefabs)
        {
            if (ImpactTable.ContainsKey(impact.Type)) continue; // 같은 종류 두 번째 줄부터 무시
            ImpactTable.Add(impact.Type, impact);
        }
    }

    // 임팩트 재생 — position에서 direction 반대쪽으로 뿜음, strength는 튀는 양 (노말 / 많음)
    public void PlayImpact(EImpactType type, Vector3 position, Vector3 direction, EImpactStrength strength)
    {
        ImpactTable.TryGetValue(type, out FImpactPrefab impactPrefab);
        GameObject prefab = strength == EImpactStrength.Heavy ? impactPrefab.Heavy : impactPrefab.Normal;
        if (prefab == null) { Debug.LogWarning($"[Mgr_VFX] {type} {strength} 프리팹 없음"); return; }
        if (direction.sqrMagnitude < 0.0001f) { Debug.LogWarning($"[Mgr_VFX] {type} 방향 없음"); return; }

        GameObject impact = Instantiate(prefab, position, Quaternion.LookRotation(-direction), transform);
        StartCoroutine(C_DestroyWhenDone(impact));
    }

    // 자식 파티클까지 다 끝나면 제거
    private IEnumerator C_DestroyWhenDone(GameObject impact)
    {
        ParticleSystem particle = impact.GetComponent<ParticleSystem>(); // 루트 파티클 — IsAlive(true)로 자식까지 확인

        do yield return null;
        while (impact != null && particle != null && particle.IsAlive(true));

        if (impact != null) Destroy(impact);
    }
}
