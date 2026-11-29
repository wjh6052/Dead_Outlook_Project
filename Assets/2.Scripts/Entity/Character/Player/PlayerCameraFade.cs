using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 카메라가 벽에 밀려 가까워지면 플레이어 반투명 — 가까운 동안만 머티리얼을 투명 복사본으로 바꿈 (URP Lit · Complex Lit 기준)
public class PlayerCameraFade : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit 색 (알파 포함)

    [Tooltip("카메라가 이 거리(m, 중심점 기준)보다 가까우면 흐려지기 시작")]
    [SerializeField] private float FadeStartDistance = 1f;
    [Tooltip("이 거리(m) 이하면 가장 흐림")]
    [SerializeField] private float FadeEndDistance   = 0.4f;
    [Tooltip("가장 흐릴 때 불투명도 (0~1)")]
    [Range(0f, 1f)]
    [SerializeField] private float MinAlpha          = 0.25f;

    private readonly Dictionary<Renderer, Material[]> Originals = new Dictionary<Renderer, Material[]>(); // 렌더러 → 원래 머티리얼
    private readonly Dictionary<Renderer, Material[]> Copies    = new Dictionary<Renderer, Material[]>(); // 렌더러 → 투명 복사본
    private readonly List<Renderer>                   Found     = new List<Renderer>();                   // 찾은 렌더러 (재사용)
    private readonly List<Renderer>                   Removed   = new List<Renderer>();                   // 지워진 렌더러 (재사용)


    private void LateUpdate()
    {
        float alpha = GetAlpha();
        if (alpha >= 1f) { if (Originals.Count > 0) RestoreAll(); return; }

        ApplyNewRenderers();
        foreach (KeyValuePair<Renderer, Material[]> pair in Copies)
            foreach (Material copy in pair.Value)
                if (copy != null) SetAlpha(copy, alpha);
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    // 카메라 거리 → 불투명도 (멀면 1)
    private float GetAlpha()
    {
        if (Mgr_Camera.Inst == null || Mgr_Camera.Inst.CameraController == null) return 1f;

        float distance = Mgr_Camera.Inst.CameraController.Offset.magnitude; // 벽에 줄어든 거리 (클로즈업은 안 바꿈)
        float t = Mathf.InverseLerp(FadeStartDistance, FadeEndDistance, distance);
        return Mathf.Lerp(1f, MinAlpha, t);
    }

    // 아직 안 바꾼 렌더러 (흐린 동안 옷 · 모델이 바뀐 것 포함)를 투명 복사본으로
    private void ApplyNewRenderers()
    {
        // 지워졌거나 다른 머티리얼로 바뀐 렌더러는 목록에서 뺌 (바뀐 건 아래에서 다시 처리)
        Removed.Clear();
        foreach (KeyValuePair<Renderer, Material[]> pair in Copies)
            if (!IsUsingCopies(pair.Key, pair.Value)) Removed.Add(pair.Key);
        foreach (Renderer renderer in Removed) Forget(renderer);

        GetComponentsInChildren(Found);
        foreach (Renderer renderer in Found)
        {
            if (Copies.ContainsKey(renderer)) continue;
            if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue; // 파티클 · UI 등 제외

            Material[] originals = renderer.sharedMaterials;
            if (originals.Length == 0) continue;

            Material[] copies = new Material[originals.Length];
            for (int i = 0; i < originals.Length; i++) copies[i] = originals[i] != null ? MakeTransparent(originals[i]) : null;

            Originals[renderer] = originals;
            Copies[renderer]    = copies;
            renderer.sharedMaterials = copies;
        }
    }

    // 투명 복사본 — Surface Type Transparent · Alpha 블렌드 · 깊이 쓰기는 켬 (옷 안쪽 · 반대쪽 팔이 비치지 않게)
    private static Material MakeTransparent(Material original)
    {
        Material copy = new Material(original) { name = original.name + " (Fade)" };
        copy.SetFloat("_Surface", 1f);
        copy.SetFloat("_Blend",   0f);
        copy.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        copy.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        copy.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        copy.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        copy.SetFloat("_ZWrite",  1f);
        copy.SetOverrideTag("RenderType", "Transparent");
        copy.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        copy.renderQueue = (int)RenderQueue.Transparent;
        return copy;
    }

    // 불투명도 적용 — _BaseColor의 알파만
    private static void SetAlpha(Material material, float alpha)
    {
        if (!material.HasProperty(BaseColorId)) return;
        Color color = material.GetColor(BaseColorId);
        color.a = alpha;
        material.SetColor(BaseColorId, color);
    }

    // 모든 렌더러를 원래 머티리얼로 되돌리고 복사본 삭제
    private void RestoreAll()
    {
        Removed.Clear();
        Removed.AddRange(Copies.Keys);
        foreach (Renderer renderer in Removed) Forget(renderer);
    }

    // 렌더러 하나 정리 — 아직 복사본을 쓰고 있으면 원래 머티리얼로 되돌림
    private void Forget(Renderer renderer)
    {
        if (Copies.TryGetValue(renderer, out Material[] copies))
        {
            if (IsUsingCopies(renderer, copies)) renderer.sharedMaterials = Originals[renderer];
            foreach (Material copy in copies) if (copy != null) Destroy(copy);
        }
        Originals.Remove(renderer);
        Copies.Remove(renderer);
    }

    // 렌더러가 아직 투명 복사본을 쓰는지 — 지워졌거나 다른 머티리얼로 바뀌면 false
    private static bool IsUsingCopies(Renderer renderer, Material[] copies)
    {
        if (renderer == null) return false;
        Material[] current = renderer.sharedMaterials;
        return current.Length > 0 && current[0] == copies[0];
    }
}
