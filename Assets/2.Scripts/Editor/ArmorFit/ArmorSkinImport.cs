using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Blender에서 뼈를 붙여 온 옷 모델 → 입는 메쉬 (가중치는 Blender 값 그대로, 정점 · bindposes는 Mannequin_GPT 몸 기준)
public static class ArmorSkinImport
{
    private const string MannequinPath = "Assets/1.Assets/Player/Humanoid_Bot/Models/Mannequin_GPT.prefab"; // 옷 가중치를 칠한 기준 몸 (플레이어 · 좀비와 같은 몸 메쉬)
    private const float  MaxClipPush   = 0.2f; // 뚫림 수정 때 한 정점을 밀 수 있는 최대 거리 (m)


    // 모델 안의 입는 메쉬(뼈 있는 메쉬) — 없으면 null
    public static SkinnedMeshRenderer GetSkin(GameObject model) => model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;

    // 옷 프리팹(바닥용 · 착용용)의 원본 Blender 모델 — 메쉬 자식의 원본에 뼈 있는 메쉬가 없으면 null
    public static GameObject GetSourceModel(GameObject armorPrefab)
    {
        if (armorPrefab == null) return null;

        foreach (Transform child in armorPrefab.transform)
        {
            if (child.GetComponentInChildren<Renderer>(true) == null) continue;

            GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(child.gameObject);
            if (GetSkin(source) != null) return source;
        }
        return null;
    }

    // 입는 메쉬 에셋 저장 — Mesh LOD 생성, 이미 있으면 내용만 교체 (저장된 에셋 반환)
    public static Mesh SaveWornMesh(Mesh built, string path)
    {
        Mesh mesh = Object.Instantiate(built);
        mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
        MeshLodUtility.GenerateMeshLods(mesh, -1);

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        EditorUtility.CopySerialized(mesh, existing);
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssetIfDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // 입는 메쉬 만들기 — 몸에 없는 뼈의 가중치는 몸에 있는 부모 뼈로, clipGap(m)이 0보다 크면 몸 밖으로 밀어냄 (실패 · 취소면 null + 이유)
    public static Mesh Build(GameObject model, float clipGap, out string[] boneNames, out string error)
    {
        boneNames = null;
        error     = "";

        Scene scene = EditorSceneManager.NewPreviewScene(); // 열린 씬을 건드리지 않게 임시 씬에서 계산
        try
        {
            GameObject clothObject = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            GameObject bodyObject  = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MannequinPath), scene);

            SkinnedMeshRenderer cloth = GetSkin(clothObject);
            SkinnedMeshRenderer body  = GetBodySkin(bodyObject);
            if (cloth == null || cloth.sharedMesh == null) { error = "모델에 뼈 있는 메쉬가 없습니다"; return null; }
            if (body == null)                              { error = $"기준 몸을 찾지 못했습니다\n{MannequinPath}"; return null; }
            if (!cloth.sharedMesh.isReadable)              { error = "옷 모델의 Read/Write가 꺼져 있습니다"; return null; }

            // 옷 뼈 번호 → 몸 뼈 번호
            int[] boneMap = MapBones(cloth.bones, body.bones, out List<string> missing);

            // 정점 · 가중치 — 옷 메쉬 공간 → 몸 메쉬 공간
            Mesh      source      = cloth.sharedMesh;
            Matrix4x4 clothToBody = body.transform.worldToLocalMatrix * cloth.transform.localToWorldMatrix;
            Vector3[] vertices    = source.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = clothToBody.MultiplyPoint3x4(vertices[i]);

            if (!BuildWeights(source, boneMap, cloth.bones, out int[] boneIndices, out float[] boneValues, out string weightError))
            {
                error = weightError;
                return null;
            }

            // 뚫림 수정 — 지금 자세(T자)의 몸 표면 기준으로 정점만 밀어냄 (가중치는 그대로)
            if (clipGap > 0f)
            {
                Mesh bodySurface = new Mesh();
                body.BakeMesh(bodySurface, true);
                bool isDone = ArmorClippingFixer.Fix(vertices, bodySurface, clipGap, MaxClipPush);
                Object.DestroyImmediate(bodySurface);
                if (!isDone) { error = ArmorWeightBuilder.CanceledError; return null; }
            }

            // bindposes — 지금 몸 자세(옷을 칠한 T자)를 기준 자세로
            Matrix4x4[] bindposes = new Matrix4x4[body.bones.Length];
            for (int i = 0; i < bindposes.Length; i++) bindposes[i] = body.bones[i].worldToLocalMatrix * body.transform.localToWorldMatrix;

            int[] groupOf = new int[vertices.Length];
            for (int i = 0; i < groupOf.Length; i++) groupOf[i] = i; // 정점마다 자기 가중치

            boneNames = System.Array.ConvertAll(body.bones, bone => bone.name);
            if (missing.Count > 0) Debug.Log($"[ArmorSkinImport] 몸에 없는 뼈는 부모 뼈로 합침 — {string.Join(", ", missing)}");
            return ArmorWeightBuilder.CreateMesh(source, bindposes, vertices, clothToBody, groupOf, boneIndices, boneValues);
        }
        finally
        {
            EditorUtility.ClearProgressBar(); // 뚫림 수정 진행 창
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // 기준 몸 메쉬 — 뼈가 가장 많은 SkinnedMeshRenderer
    private static SkinnedMeshRenderer GetBodySkin(GameObject bodyObject)
    {
        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer skin in bodyObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (body == null || skin.bones.Length > body.bones.Length) body = skin;
        return body;
    }

    // 옷 뼈마다 몸 뼈 번호 — 이름이 같은 뼈, 없으면 몸에 있는 가장 가까운 부모 (끝까지 없으면 -1)
    private static int[] MapBones(Transform[] clothBones, Transform[] bodyBones, out List<string> missing)
    {
        Dictionary<string, int> bodyIndex = new Dictionary<string, int>();
        for (int i = 0; i < bodyBones.Length; i++)
            if (bodyBones[i] != null) bodyIndex[bodyBones[i].name] = i;

        missing = new List<string>();
        int[] map = new int[clothBones.Length];
        for (int i = 0; i < clothBones.Length; i++)
        {
            map[i] = -1;
            if (clothBones[i] == null) continue;
            if (!bodyIndex.ContainsKey(clothBones[i].name)) missing.Add(clothBones[i].name);

            for (Transform bone = clothBones[i]; bone != null; bone = bone.parent)
                if (bodyIndex.TryGetValue(bone.name, out map[i])) break;
        }
        return map;
    }

    // 정점마다 몸 뼈 기준 가중치 4개 — 같은 몸 뼈로 합쳐진 값은 더하고, 큰 순 4개를 합 1로 (몸에 없는 뼈에 가중치가 있으면 실패)
    private static bool BuildWeights(Mesh source, int[] boneMap, Transform[] clothBones, out int[] boneIndices, out float[] boneValues, out string error)
    {
        error = "";
        int vertexCount = source.vertexCount;
        boneIndices = new int[vertexCount * 4];
        boneValues  = new float[vertexCount * 4];

        var bonesPerVertex = source.GetBonesPerVertex();
        var weights        = source.GetAllBoneWeights();
        if (bonesPerVertex.Length != vertexCount) { error = "옷 메쉬에 뼈 가중치가 없습니다"; return false; }

        HashSet<string>         unmapped = new HashSet<string>();
        Dictionary<int, float>  merged   = new Dictionary<int, float>();
        List<KeyValuePair<int, float>> sorted = new List<KeyValuePair<int, float>>();
        int w = 0;
        for (int v = 0; v < vertexCount; v++)
        {
            merged.Clear();
            int count = bonesPerVertex[v];
            for (int k = 0; k < count; k++, w++)
            {
                BoneWeight1 weight = weights[w];
                if (weight.weight <= 0f) continue;

                int bodyBone = boneMap[weight.boneIndex];
                if (bodyBone < 0) { unmapped.Add(clothBones[weight.boneIndex] != null ? clothBones[weight.boneIndex].name : $"#{weight.boneIndex}"); continue; }
                merged.TryGetValue(bodyBone, out float sum);
                merged[bodyBone] = sum + weight.weight;
            }

            sorted.Clear();
            sorted.AddRange(merged);
            sorted.Sort((a, b) => b.Value.CompareTo(a.Value));

            float total = 0f;
            for (int k = 0; k < 4 && k < sorted.Count; k++) total += sorted[k].Value;
            for (int k = 0; k < 4; k++)
            {
                bool has = k < sorted.Count && total > 0f;
                boneIndices[v * 4 + k] = has ? sorted[k].Key : 0;
                boneValues[v * 4 + k]  = has ? sorted[k].Value / total : 0f;
            }
            if (sorted.Count == 0) boneValues[v * 4] = 1f; // 가중치 없는 정점 — 첫 뼈에 고정
        }

        if (unmapped.Count > 0)
        {
            error = $"몸에 없는 뼈에 가중치가 있습니다\n{string.Join(", ", unmapped)}";
            return false;
        }
        return true;
    }
}
