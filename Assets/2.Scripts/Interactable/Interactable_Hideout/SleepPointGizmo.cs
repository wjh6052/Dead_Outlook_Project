using UnityEngine;

// 누울 위치 표시 — 씬 뷰에 마네킹이 누운 모습 · 다가갈 위치 (잠자리 SleepPoint에 붙임, 에디터 전용)
public class SleepPointGizmo : MonoBehaviour
{
#if UNITY_EDITOR
    private const string MannequinPath = "Assets/1.Assets/Player/Humanoid_Bot/Models/Mannequin_GPT.prefab"; // 기준 마네킹
    private const string BedClipPath   = "Assets/3.Animation/Player/Full Body/Sleep/IP_sleep_bed_loop.FBX";    // 침대 누워 있기
    private const string GroundClipPath = "Assets/3.Animation/Player/Full Body/Sleep/IP_sleep_ground_loop.FBX"; // 바닥 누워 있기

    private static readonly System.Collections.Generic.Dictionary<ESleepPose, Mesh>  PoseMeshes = new System.Collections.Generic.Dictionary<ESleepPose, Mesh>();  // 자세별 굳힌 마네킹 (에디터 켜 있는 동안 재사용)
    private static readonly System.Collections.Generic.Dictionary<ESleepPose, float> HipHeights = new System.Collections.Generic.Dictionary<ESleepPose, float>(); // 자세별 클립의 엉덩이 높이


    private void OnDrawGizmos()
    {
        Interactable_Hideout_Bed bed = GetComponentInParent<Interactable_Hideout_Bed>();
        ESleepPose pose = bed != null ? bed.Pose : ESleepPose.Bed;

        // 누운 마네킹 — 엉덩이가 SleepPoint 높이에 오도록
        if (TryGetPoseMesh(pose, out Mesh mesh, out float hipHeight))
        {
            Vector3 position = transform.position - Vector3.up * hipHeight;
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.35f);
            Gizmos.DrawMesh(mesh, position, transform.rotation);
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.8f);
            Gizmos.DrawWireMesh(mesh, position, transform.rotation);
        }

        // 다가갈 위치 — 앞 · 뒤 (가까운 쪽으로 걸어가 앉음)
        if (bed == null) return;
        Gizmos.color = Color.yellow;
        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 approach = transform.position + transform.forward * (bed.ApproachDistance * side);
            approach.y = bed.transform.position.y;
            Gizmos.DrawWireSphere(approach, 0.1f);
            Gizmos.DrawLine(approach, new Vector3(transform.position.x, approach.y, transform.position.z));
        }
    }

    // 자세별 누운 마네킹 메쉬 — 처음 한 번 클립을 적용해 굳힘 (미리보기 씬에서, 스킨 메쉬는 BakeMesh로)
    private static bool TryGetPoseMesh(ESleepPose pose, out Mesh mesh, out float hipHeight)
    {
        if (PoseMeshes.TryGetValue(pose, out mesh) && mesh != null) { hipHeight = HipHeights[pose]; return true; }
        hipHeight = 0f;

        GameObject    prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(MannequinPath);
        AnimationClip clip   = null;
        foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(pose == ESleepPose.Bed ? BedClipPath : GroundClipPath))
            if (o is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
        if (prefab == null || clip == null) return false;

        UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Animator anim = go.GetComponentInChildren<Animator>();
            clip.SampleAnimation(anim.gameObject, 0f);
            hipHeight = anim.GetBoneTransform(HumanBodyBones.Hips).position.y;

            // 스킨 메쉬들을 굳혀 하나로 합침
            var combine = new System.Collections.Generic.List<CombineInstance>();
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh baked = new Mesh();
                smr.BakeMesh(baked, true);
                for (int i = 0; i < baked.subMeshCount; i++)
                    combine.Add(new CombineInstance { mesh = baked, subMeshIndex = i, transform = smr.transform.localToWorldMatrix });
            }
            mesh = new Mesh { name = $"SleepGizmo_{pose}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateNormals();
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }

        PoseMeshes[pose] = mesh;
        HipHeights[pose] = hipHeight;
        return true;
    }
#endif
}
