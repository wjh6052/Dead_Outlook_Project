using System.Collections.Generic;
using UnityEngine;

// 옷 밑의 몸 숨기기 — 입은 옷이 덮는 몸 삼각형을 뺀 몸 메쉬 (같은 옷 조합은 만든 메쉬 재사용)
public static class BodyHide
{
    private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>(); // 원래 몸 메쉬 + 옷 조합별 숨긴 몸 메쉬
    private static bool WarnedUnreadable; // Read/Write 꺼짐 경고를 한 번만


    // 입은 옷에 맞는 몸 메쉬 — 숨길 삼각형이 없으면 원래 메쉬
    public static Mesh GetMesh(Mesh original, IEnumerable<EquipItem_Armor> armors)
    {
        List<EquipItem_Armor> hiders = new List<EquipItem_Armor>();
        foreach (EquipItem_Armor armor in armors)
            if (armor != null && armor.WornMesh != null && armor.HiddenBodyTriangles != null && armor.HiddenBodyTriangles.Length > 0) hiders.Add(armor);
        if (original == null || hiders.Count == 0) return original;

        if (!original.isReadable)
        {
            if (!WarnedUnreadable) Debug.LogWarning($"[BodyHide] 몸 메쉬의 Read/Write가 꺼져 있어 숨기지 못함 — {original.name}");
            WarnedUnreadable = true;
            return original;
        }

        // 조합 이름 — 원래 메쉬 + 입는 메쉬 번호 (순서 무관)
        List<int> ids = hiders.ConvertAll(armor => armor.WornMesh.GetInstanceID());
        ids.Sort();
        string key = $"{original.GetInstanceID()}|{string.Join("|", ids)}";
        if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        HashSet<int> hidden = new HashSet<int>();
        foreach (EquipItem_Armor armor in hiders) hidden.UnionWith(armor.HiddenBodyTriangles);

        Mesh mesh = CreateMesh(original, hidden);
        Cache[key] = mesh;
        return mesh;
    }

    // 바깥 옷이 덮는 곳을 뺀 안쪽 옷 메쉬 — 세 정점이 모두 바깥 옷이 덮는 몸 삼각형 위에 있는 삼각형을 뺌 (같은 조합은 재사용)
    public static Mesh GetCoveredMesh(Mesh original, int[] vertexBodyTriangles, EquipItem_Armor cover)
    {
        if (original == null || cover == null || cover.WornMesh == null) return original;
        if (vertexBodyTriangles == null || vertexBodyTriangles.Length != original.vertexCount) return original; // 정점 정보 없음 — 다시 저장 필요
        if (cover.CoverBodyTriangles == null || cover.CoverBodyTriangles.Length == 0 || !original.isReadable) return original;

        string key = $"cover|{original.GetInstanceID()}|{cover.WornMesh.GetInstanceID()}";
        if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        HashSet<int> covered = new HashSet<int>(cover.CoverBodyTriangles);
        List<int>    hidden  = new List<int>();
        int offset = 0;
        for (int s = 0; s < original.subMeshCount; s++)
        {
            int[] triangles = original.GetTriangles(s);
            for (int t = 0; t < triangles.Length; t += 3)
                if (covered.Contains(vertexBodyTriangles[triangles[t]]) && covered.Contains(vertexBodyTriangles[triangles[t + 1]]) && covered.Contains(vertexBodyTriangles[triangles[t + 2]]))
                    hidden.Add(offset + t / 3);
            offset += triangles.Length / 3;
        }

        Mesh mesh = hidden.Count > 0 ? CreateMesh(original, new HashSet<int>(hidden)) : original;
        Cache[key] = mesh;
        return mesh;
    }

    // 삼각형을 뺀 몸 메쉬 복사본 — 번호는 서브메쉬 순서대로 이어 센 삼각형 번호 (Mesh LOD는 첫 단계만 남음)
    public static Mesh CreateMesh(Mesh original, ICollection<int> hidden)
    {
        Mesh mesh = Object.Instantiate(original);
        mesh.name = original.name + "_Hide";
        if (mesh.lodCount > 1) mesh.lodCount = 1; // LOD가 있으면 삼각형을 바꿀 수 없음 — 게임 중엔 LOD를 다시 만들 수 없어 첫 단계만

        int offset = 0;
        for (int s = 0; s < original.subMeshCount; s++)
        {
            int[]     triangles = original.GetTriangles(s);
            List<int> kept      = new List<int>(triangles.Length);
            for (int t = 0; t < triangles.Length; t += 3)
            {
                if (hidden.Contains(offset + t / 3)) continue;
                kept.Add(triangles[t]); kept.Add(triangles[t + 1]); kept.Add(triangles[t + 2]);
            }
            mesh.SetTriangles(kept, s, false);
            offset += triangles.Length / 3;
        }
        return mesh;
    }
}
