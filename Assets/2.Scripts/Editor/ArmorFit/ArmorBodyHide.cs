using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 옷 밑의 몸 숨기기 계산 — 몸 정점의 법선 방향 앞뒤 거리 안에 옷이 있으면 덮임, 세 꼭짓점이 모두 덮인 몸 삼각형을 숨김 (BodyHide가 게임에서 적용)
public static class ArmorBodyHide
{
    private const string MannequinPath = "Assets/1.Assets/Player/Humanoid_Bot/Models/Mannequin_GPT.prefab"; // 입는 메쉬와 같은 기준 몸 (T자)
    private const int    ProgressStep  = 2000; // 진행 창 갱신 간격 (정점)

    public const  float CoverDistance = 0.12f; // 바깥 옷이 덮는 몸 영역 거리 (m) — 몸 숨기기 거리와 별개, 안쪽 옷 숨기기용 (헐렁한 겉옷 옆구리까지)

    public static int HiddenCount { get; private set; } // 최근 계산에서 숨긴 삼각형 수


    // 겹쳐 입기 정보 — 정점별 가장 가까운 몸 삼각형 · 이 옷이 덮는 몸 삼각형 (wornMesh는 몸 공간, 취소하면 false)
    public static bool ComputeLayerData(Mesh wornMesh, out int[] vertexBodyTriangles, out int[] coverBodyTriangles)
    {
        vertexBodyTriangles = new int[0];
        coverBodyTriangles  = new int[0];
        if (wornMesh == null) return true;

        // 1. 정점마다 가장 가까운 몸 삼각형 — 번호는 서브메쉬 순서대로 이어 센 번호 (Mesh.triangles 순서와 같음)
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            SkinnedMeshRenderer body = InstantiateBody(scene);
            if (body == null) return true;

            Mesh bodySurface = new Mesh();
            body.BakeMesh(bodySurface, true); // 지금 자세(T자) 몸 표면 — 몸 공간
            Vector3[] bodyVertices  = bodySurface.vertices;
            int[]     bodyTriangles = bodySurface.triangles;
            Dictionary<long, List<int>> grid = ArmorWeightBuilder.BuildGrid(bodyVertices, bodyTriangles);
            Bounds bounds  = bodySurface.bounds;
            int[]  visited = new int[bodyTriangles.Length / 3];
            int    stamp   = 0;

            Vector3[] vertices = wornMesh.vertices;
            vertexBodyTriangles = new int[vertices.Length];
            for (int v = 0; v < vertices.Length; v++)
            {
                if (v % ProgressStep == 0
                    && EditorUtility.DisplayCancelableProgressBar("겹쳐 입기", $"정점 {v} / {vertices.Length}", (float)v / vertices.Length))
                    return false;

                ArmorWeightBuilder.FindClosest(vertices[v], bounds, grid, bodyVertices, bodyTriangles, visited, ++stamp, out int triangle, out _);
                vertexBodyTriangles[v] = triangle;
            }
            Object.DestroyImmediate(bodySurface);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            EditorSceneManager.ClosePreviewScene(scene);
        }

        // 2. 이 옷이 덮는 몸 삼각형 — 몸 숨기기와 같은 계산, 고정 거리
        int hiddenCount = HiddenCount; // 몸 숨기기 결과 표시는 그대로
        coverBodyTriangles = Compute(wornMesh, CoverDistance);
        HiddenCount = hiddenCount;
        return coverBodyTriangles != null;
    }

    // 기준 몸 — 임시 씬에 Mannequin_GPT를 만들고 뼈가 가장 많은 몸 메쉬 반환 (충돌체는 지움)
    private static SkinnedMeshRenderer InstantiateBody(Scene scene)
    {
        GameObject bodyObject = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MannequinPath), scene);
        foreach (Collider other in bodyObject.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(other); // 옷만 맞도록

        SkinnedMeshRenderer body = null;
        foreach (SkinnedMeshRenderer skin in bodyObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (body == null || skin.bones.Length > body.bones.Length) body = skin;
        return body;
    }


    // 숨길 몸 삼각형 번호 — wornMesh는 몸 공간 정점(ArmorSkinImport 결과), distance(m)가 0 이하면 빈 목록 (취소하면 null)
    public static int[] Compute(Mesh wornMesh, float distance)
    {
        HiddenCount = 0;
        if (wornMesh == null || distance <= 0f) return new int[0];

        Scene scene         = EditorSceneManager.NewPreviewScene(); // 열린 씬 · 물리를 건드리지 않게 임시 씬에서 계산
        bool  hitBackfaces  = Physics.queriesHitBackfaces;
        try
        {
            SkinnedMeshRenderer body = InstantiateBody(scene);
            if (body == null) return new int[0];

            Mesh bodySurface = new Mesh();
            body.BakeMesh(bodySurface, true); // 지금 자세(T자) 몸 표면 — 몸 공간

            // 옷 충돌체 — 입는 메쉬 정점이 몸 공간이므로 몸과 같은 위치에
            GameObject clothObject = new GameObject("ClothCollider");
            SceneManager.MoveGameObjectToScene(clothObject, scene);
            clothObject.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
            clothObject.AddComponent<MeshCollider>().sharedMesh = wornMesh;
            Physics.queriesHitBackfaces = true; // 옷 안쪽 면도 맞게
            PhysicsScene physics = scene.GetPhysicsScene();
            Physics.SyncTransforms();

            // 1. 정점마다 덮였는지 — 법선 방향 뒤(옷 밖으로 튀어나온 몸)부터 앞(옷 안쪽)까지
            Vector3[] vertices = bodySurface.vertices;
            Vector3[] normals  = bodySurface.normals;
            bool[]    covered  = new bool[vertices.Length];
            Matrix4x4 toWorld  = body.transform.localToWorldMatrix;
            for (int v = 0; v < vertices.Length; v++)
            {
                if (v % ProgressStep == 0
                    && EditorUtility.DisplayCancelableProgressBar("몸 숨기기", $"검사 {v} / {vertices.Length}", (float)v / vertices.Length))
                    return null;

                Vector3 point  = toWorld.MultiplyPoint3x4(vertices[v]);
                Vector3 normal = toWorld.MultiplyVector(normals[v]).normalized;
                covered[v] = physics.Raycast(point - normal * distance, normal, out _, distance * 2f);
            }

            // 2. 세 꼭짓점이 모두 덮인 삼각형 — 서브메쉬 순서대로 이어 센 번호
            List<int> hidden = new List<int>();
            int offset = 0;
            for (int s = 0; s < bodySurface.subMeshCount; s++)
            {
                int[] triangles = bodySurface.GetTriangles(s);
                for (int t = 0; t < triangles.Length; t += 3)
                    if (covered[triangles[t]] && covered[triangles[t + 1]] && covered[triangles[t + 2]]) hidden.Add(offset + t / 3);
                offset += triangles.Length / 3;
            }

            Object.DestroyImmediate(bodySurface);
            HiddenCount = hidden.Count;
            return hidden.ToArray();
        }
        finally
        {
            Physics.queriesHitBackfaces = hitBackfaces;
            EditorUtility.ClearProgressBar();
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
