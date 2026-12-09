using System.Collections.Generic;
using ASP;
using UnityEngine;

// ASP 테스트 씬에서 미리보기 머티리얼을 프리팹에 적용
public class ASPMaterialPreview : MonoBehaviour
{
    [System.Serializable]
    public class MaterialPair
    {
        [Tooltip("씬에서 미리 보며 수정하는 머티리얼")]
        public Material Preview;
        [Tooltip("프리팹이 원래 쓰던 머티리얼 (적용하면 옆에 _ASP 머티리얼로 저장)")]
        public Material Original;
        [Tooltip("ASP 적용 전 머티리얼 (비교용)")]
        public Material Before;
    }

    private const string PreviewFolder = "Assets/99.Test/Claude/ASP_Test"; // 미리보기 머티리얼 저장 폴더

    [Tooltip("미리 볼 원본 모델 (프리팹 · FBX), 넣으면 (0,0,0)에 불러옴")]
    public GameObject Source;

    [HideInInspector] public GameObject Instance; // 불러온 원본 모델 인스턴스
    [HideInInspector] public bool ShowBefore; // ASP 적용 전 모습을 보이는 중

    [Tooltip("미리보기 → 원본 머티리얼 목록")]
    public List<MaterialPair> Pairs = new List<MaterialPair>();

#if UNITY_EDITOR
    // 원본 모델을 자식으로 불러오고 머티리얼마다 미리보기 머티리얼을 연결
    public void LoadSource()
    {
        UnityEditor.Undo.RecordObject(this, "ASP 원본 모델 불러오기");
        if (Instance != null) UnityEditor.Undo.DestroyObjectImmediate(Instance);
        Instance = null;
        ShowBefore = false;
        Pairs.Clear();

        if (Source != null)
        {
            Instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(Source, transform);
            UnityEditor.Undo.RegisterCreatedObjectUndo(Instance, "ASP 원본 모델 불러오기");
            Instance.transform.position = Vector3.zero;

            Dictionary<Material, Material> previewByOriginal = new Dictionary<Material, Material>();
            foreach (Renderer renderer in Instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material original = materials[i];
                    if (original == null) continue;

                    Material preview;
                    if (!previewByOriginal.TryGetValue(original, out preview))
                    {
                        preview = GetOrCreatePreview(original);
                        previewByOriginal.Add(original, preview);
                        Pairs.Add(new MaterialPair { Preview = preview, Original = original, Before = FindBefore(original) });
                    }
                    materials[i] = preview;
                }
                renderer.sharedMaterials = materials;
            }

            // 캐릭터 패널이 없으면 붙이고 초기값 설정
            if (Instance.GetComponent<ASPCharacterPanel>() == null)
                SetupPanel(UnityEditor.Undo.AddComponent<ASPCharacterPanel>(Instance));
        }

        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    // 인스턴스 머티리얼을 ASP 적용 전(Before) ↔ 적용 후(Preview)로 바꿔 끼움
    public void SetShowBefore(bool show)
    {
        if (Instance == null) return;

        UnityEditor.Undo.RecordObject(this, "ASP 적용 전/후 보기");
        ShowBefore = show;

        foreach (Renderer renderer in Instance.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                foreach (MaterialPair pair in Pairs)
                {
                    if (pair.Preview == null || pair.Before == null) continue;
                    if (show && materials[i] == pair.Preview) materials[i] = pair.Before;
                    else if (!show && materials[i] == pair.Before) materials[i] = pair.Preview;
                }
            }
            UnityEditor.Undo.RecordObject(renderer, "ASP 적용 전/후 보기");
            renderer.sharedMaterials = materials;
        }

        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    // 이 짝의 머티리얼(미리보기 · 적용 전)을 쓰는 렌더러가 하나라도 켜져 있으면 true
    public bool IsPairVisible(MaterialPair pair)
    {
        if (Instance == null) return false;
        foreach (Renderer renderer in Instance.GetComponentsInChildren<Renderer>(true))
            if (UsesPair(renderer, pair) && renderer.enabled) return true;
        return false;
    }

    // 이 짝의 머티리얼(미리보기 · 적용 전)을 쓰는 렌더러를 켜고 끔
    public void SetPairVisible(MaterialPair pair, bool visible)
    {
        if (Instance == null) return;
        foreach (Renderer renderer in Instance.GetComponentsInChildren<Renderer>(true))
        {
            if (!UsesPair(renderer, pair)) continue;
            UnityEditor.Undo.RecordObject(renderer, "ASP 메쉬 보이기");
            renderer.enabled = visible;
            UnityEditor.EditorUtility.SetDirty(renderer);
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    // 렌더러가 이 짝의 미리보기 또는 적용 전 머티리얼을 쓰는지
    private static bool UsesPair(Renderer renderer, MaterialPair pair)
    {
        foreach (Material material in renderer.sharedMaterials)
        {
            if (material == null) continue;
            if (material == pair.Preview || (pair.Before != null && material == pair.Before)) return true;
        }
        return false;
    }

    // ASP가 아니면 원본 그대로, ASP면 같은 폴더의 {기본 이름}.mat을 적용 전 머티리얼로 찾음
    private Material FindBefore(Material original)
    {
        if (!original.shader.name.StartsWith("ASP/")) return original;

        string originalPath = UnityEditor.AssetDatabase.GetAssetPath(original);
        if (!originalPath.EndsWith(".mat")) return null;

        string path = System.IO.Path.GetDirectoryName(originalPath).Replace('\\', '/') + "/" + GetBaseName(original.name) + ".mat";
        Material before = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (before == null || before.shader.name.StartsWith("ASP/")) return null;
        return before;
    }

    // 캐릭터 패널 초기값 (머리 뼈 · 캐릭터 중심 · 빛 덮어쓰기 값)
    private void SetupPanel(ASPCharacterPanel panel)
    {
        Animator animator = Instance.GetComponent<Animator>();
        if (animator != null && animator.isHuman)
            panel.HeadBoneTransform = animator.GetBoneTransform(HumanBodyBones.Head);

        Renderer[] renderers = Instance.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            panel.CenterPositionOffset = bounds.center - Instance.transform.position;
            panel._CharacterCenterCubeSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        }

        panel._mainLightColorOverrideValue = Color.white;
        panel._mainLightStrengthOverrideValue = 1f;
    }

    // {원본 이름}_Preview.mat이 있으면 그대로 쓰고, 없으면 원본을 복사해 만듦
    private Material GetOrCreatePreview(Material original)
    {
        string path = PreviewFolder + "/" + GetBaseName(original.name) + "_Preview.mat";
        Material preview = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (preview != null) return preview;

        preview = new Material(original);
        UnityEditor.AssetDatabase.CreateAsset(preview, path);
        return preview;
    }

    // 미리보기 머티리얼을 _ASP 머티리얼로 저장하고, 프리팹의 머티리얼 · 캐릭터 패널을 바꿔 저장
    public void ApplyToPrefab()
    {
        string prefabPath = UnityEditor.AssetDatabase.GetAssetPath(Source);
        if (!prefabPath.EndsWith(".prefab") || Instance == null) return;

        Dictionary<Material, Material> aspByOriginal = new Dictionary<Material, Material>();
        foreach (MaterialPair pair in Pairs)
        {
            if (pair.Preview == null || pair.Original == null) continue;
            aspByOriginal[pair.Original] = SaveASPMaterial(pair, prefabPath);
        }

        GameObject root = UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material asp;
                    if (materials[i] != null && aspByOriginal.TryGetValue(materials[i], out asp)) materials[i] = asp;
                }
                renderer.sharedMaterials = materials;
            }

            ASPCharacterPanel srcPanel = Instance.GetComponent<ASPCharacterPanel>();
            if (srcPanel != null)
            {
                ASPCharacterPanel dstPanel = root.GetComponent<ASPCharacterPanel>();
                if (dstPanel == null) dstPanel = root.AddComponent<ASPCharacterPanel>();
                UnityEditor.EditorUtility.CopySerialized(srcPanel, dstPanel);

                // 머리 뼈는 프리팹 안의 같은 경로로 다시 연결
                dstPanel.HeadBoneTransform = null;
                if (srcPanel.HeadBoneTransform != null)
                {
                    string bonePath = UnityEditor.AnimationUtility.CalculateTransformPath(srcPanel.HeadBoneTransform, Instance.transform);
                    dstPanel.HeadBoneTransform = bonePath == "" ? root.transform : root.transform.Find(bonePath);
                }
            }

            UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            UnityEditor.PrefabUtility.UnloadPrefabContents(root);
        }

        UnityEditor.AssetDatabase.SaveAssets();
        LoadSource();
    }

    // 미리보기 값을 원본 머티리얼 옆 {이름}_ASP.mat에 저장 (있으면 덮어씀)
    private Material SaveASPMaterial(MaterialPair pair, string prefabPath)
    {
        string originalPath = UnityEditor.AssetDatabase.GetAssetPath(pair.Original);
        string folder = System.IO.Path.GetDirectoryName(originalPath.EndsWith(".mat") ? originalPath : prefabPath).Replace('\\', '/');
        string path = folder + "/" + GetBaseName(pair.Original.name) + "_ASP.mat";

        Material asp = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (asp == null)
        {
            asp = new Material(pair.Preview);
            UnityEditor.AssetDatabase.CreateAsset(asp, path);
            return asp;
        }

        UnityEditor.Undo.RecordObject(asp, "ASP 프리팹에 적용");
        asp.shader = pair.Preview.shader;
        asp.CopyPropertiesFromMaterial(pair.Preview);
        asp.renderQueue = pair.Preview.renderQueue;
        UnityEditor.EditorUtility.SetDirty(asp);
        return asp;
    }

    // 이름 끝의 _ASP · _Preview를 뗀 기본 이름
    private static string GetBaseName(string name)
    {
        if (name.EndsWith("_Preview")) name = name.Substring(0, name.Length - "_Preview".Length);
        if (name.EndsWith("_ASP")) name = name.Substring(0, name.Length - "_ASP".Length);
        return name;
    }
#endif
}
