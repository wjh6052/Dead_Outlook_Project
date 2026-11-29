using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 몸에 맞추기 미리보기의 다른 캐릭터 몸 — 게임과 같은 방식(ArmorBodyFit · 몸 밀어내기)으로 입혀 확인, 자세는 마네킹 뼈 회전을 따라 함
public static class ArmorPreviewBody
{
    private const string PlayerPrefabFolder = "Assets/4.Prefab/Player"; // 플레이어 캐릭터 프리팹 폴더 (PF_Player_*)

    private static List<string> PrefabPaths; // 확인할 수 있는 캐릭터 프리팹 (마네킹 제외)
    private static int          Selected;    // 고른 몸 (0 = 마네킹)
    private static GameObject   Character;   // 띄운 다른 캐릭터
    private static Mesh         FittedMesh;  // 그 몸에 맞춘 입는 메쉬
    private static readonly List<Renderer> HiddenRenderers = new List<Renderer>(); // 숨긴 마네킹 렌더러
    private static readonly List<(Transform From, Transform To)> PoseBones = new List<(Transform, Transform)>(); // 자세를 따라 할 뼈 짝 (마네킹 → 다른 몸)

    public static bool IsOtherBody => Selected > 0; // 마네킹이 아닌 몸을 골랐는지
    public static SkinnedMeshRenderer Body { get; private set; } // 띄운 다른 몸의 몸 메쉬 (윤곽 표시용, 없으면 null)


    // 확인할 몸 드롭다운 — 바뀌면 true
    public static bool DrawPopup()
    {
        List<string> paths  = GetPrefabPaths();
        string[]     labels = new string[paths.Count + 1];
        labels[0] = "마네킹 (맞춤 기준)";
        for (int i = 0; i < paths.Count; i++) labels[i + 1] = Path.GetFileNameWithoutExtension(paths[i]).Replace("PF_Player_", "");

        int next = EditorGUILayout.Popup(new GUIContent("확인할 몸", "자동 맞춤 · 미리보기에서 옷을 입혀 볼 캐릭터 — 맞추기 · 저장은 마네킹 기준"), Mathf.Clamp(Selected, 0, paths.Count), labels);
        bool changed = next != Selected;
        Selected = next;
        return changed;
    }

    // 다른 몸 띄우고 입히기 — 마네킹 숨김, 입는 메쉬(마네킹 몸 공간)를 그 몸에 맞춤 (실패하면 null)
    public static GameObject Show(EquipItemSettingStage stage, SkinnedMeshRenderer mannequinBody, Mesh wornMesh, Material[] materials, EArmorType type, out ArmorClothCollision collision)
    {
        collision = null;
        Clear();

        List<string> paths  = GetPrefabPaths();
        GameObject   prefab = Selected > 0 && Selected <= paths.Count ? AssetDatabase.LoadAssetAtPath<GameObject>(paths[Selected - 1]) : null;
        if (prefab == null) return null;

        Character = (GameObject)Object.Instantiate((Object)prefab, stage.scene);
        Character.hideFlags = HideFlags.HideAndDontSave;
        Character.transform.SetPositionAndRotation(stage.Character.transform.position, stage.Character.transform.rotation);
        foreach (Behaviour behaviour in Character.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false; // 게임 스크립트 · 애니메이터 끔

        SkinnedMeshRenderer body = Character.GetComponentInChildren<SkinnedMeshRenderer>(true); // 게임의 MeshComponent와 같은 몸
        if (body == null || !body.sharedMesh.isReadable)
        {
            Debug.LogWarning($"[ArmorPreviewBody] {prefab.name}의 몸 메쉬가 없거나 Read/Write가 꺼져 있음");
            Clear();
            return null;
        }

        // 입는 메쉬의 뼈(마네킹 순서) → 그 몸의 같은 이름 뼈
        Dictionary<string, Transform> bodyBones = new Dictionary<string, Transform>();
        foreach (Transform bone in body.bones)
            if (bone != null) bodyBones[bone.name] = bone;
        Transform[] bones = new Transform[mannequinBody.bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            Transform source = mannequinBody.bones[i];
            if (source != null && bodyBones.TryGetValue(source.name, out bones[i])) continue;

            Debug.LogWarning($"[ArmorPreviewBody] {prefab.name}에 없는 뼈 — {(source != null ? source.name : "(비어 있음)")}");
            Clear();
            return null;
        }

        Mesh fitted = ArmorBodyFit.Fit(wornMesh, bones, body, body.sharedMesh, type, false, mannequinBody.sharedMesh); // 게임의 BindToBody와 같은 맞춤
        if (fitted == null) { Clear(); return null; }
        FittedMesh = fitted != wornMesh ? fitted : null; // 그대로 돌려받으면 원래 메쉬는 툴이 정리

        GameObject worn = EditorUtility.CreateGameObjectWithHideFlags("Worn Preview (Other Body)", HideFlags.HideAndDontSave, typeof(SkinnedMeshRenderer));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(worn, stage.scene);
        worn.transform.SetParent(Character.transform, false);
        SkinnedMeshRenderer skin = worn.GetComponent<SkinnedMeshRenderer>();
        skin.sharedMesh          = fitted;
        skin.bones               = bones;
        skin.rootBone            = body.rootBone;
        skin.updateWhenOffscreen = true;
        skin.sharedMaterials     = materials;

        // 마네킹 숨김 — 아이템(옷 · 기즈모 대상)은 그대로
        foreach (Renderer renderer in stage.Character.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || renderer.transform.IsChildOf(stage.ItemRoot)) continue;
            renderer.enabled = false;
            HiddenRenderers.Add(renderer);
        }

        // 같은 이름 뼈끼리 자세 짝
        Dictionary<string, Transform> targets = new Dictionary<string, Transform>();
        foreach (Transform t in Character.GetComponentsInChildren<Transform>(true))
            if (t != Character.transform) targets[t.name] = t;
        foreach (Transform t in stage.Character.GetComponentsInChildren<Transform>(true))
            if (t != stage.Character.transform && !t.IsChildOf(stage.ItemRoot) && targets.TryGetValue(t.name, out Transform target)) PoseBones.Add((t, target));

        SyncPose();
        collision = EquipItem_Armor.AddClothCollision(type, skin, body, body.sharedMesh);
        Body = body;
        return worn;
    }

    // 마네킹 뼈 회전을 다른 몸에 복사 — 다른 몸이 없으면 무시
    public static void SyncPose()
    {
        if (Character == null) return;
        foreach ((Transform from, Transform to) in PoseBones)
            if (from != null && to != null) to.localRotation = from.localRotation;
    }

    // 다른 몸 정리 — 마네킹 다시 표시
    public static void Clear()
    {
        foreach (Renderer renderer in HiddenRenderers)
            if (renderer != null) renderer.enabled = true;
        HiddenRenderers.Clear();
        PoseBones.Clear();

        if (Character != null) Object.DestroyImmediate(Character);
        if (FittedMesh != null && !AssetDatabase.Contains(FittedMesh)) Object.DestroyImmediate(FittedMesh);
        Character  = null;
        FittedMesh = null;
        Body       = null;
    }

    // 플레이어 캐릭터 프리팹 목록 — PF_Player_*, 마네킹 제외 (한 번 읽고 재사용)
    private static List<string> GetPrefabPaths()
    {
        if (PrefabPaths != null) return PrefabPaths;

        PrefabPaths = new List<string>();
        if (!AssetDatabase.IsValidFolder(PlayerPrefabFolder)) return PrefabPaths;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PlayerPrefabFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (name.StartsWith("PF_Player_") && !name.Contains("Mannequin")) PrefabPaths.Add(path);
        }
        PrefabPaths.Sort();
        return PrefabPaths;
    }
}
