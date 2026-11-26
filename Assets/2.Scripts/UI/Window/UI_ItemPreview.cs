using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 아이템 상세 창 3D 미리보기 — 마우스 드래그로 회전
[RequireComponent(typeof(RawImage))]
public class UI_ItemPreview : MonoBehaviour, IDragHandler
{
    private const string PreviewLayerName = "ItemPreview"; // 미리보기 전용 레이어
    private const float  DragSpeed        = 0.5f;          // 1픽셀당 회전 각도
    private const float  CameraFov        = 20f;           // 카메라 화각
    private const float  FitMargin        = 1.05f;         // 칸에 맞출 때 여백 배율
    private const int    TextureScale     = 2;             // 렌더 텍스처 해상도 배율

    private static readonly Vector3 RigPosition   = new Vector3(0f, -1000f, 0f); // 맵과 떨어진 촬영 위치
    private static readonly Vector2 StartRotation = new Vector2(20f, 30f);       // 처음 보는 각도
    private static readonly Color   AmbientColor  = new Color(0.35f, 0.35f, 0.35f); // 미리보기 환경광

    private GameObject    Rig;            // 모델 · 카메라 · 조명 묶음
    private Camera        PreviewCamera;  // 전용 카메라
    private Light         KeyLight;       // 주 조명
    private Light         FillLight;      // 보조 조명
    private RenderTexture PreviewTexture; // 카메라 결과 텍스처
    private Vector3       Center;         // 모델 중심
    private float         Distance;       // 카메라 거리
    private Vector2       Rotation;       // 현재 회전 (X = 위아래, Y = 좌우)
    private bool          IsDirty;        // 다시 그려야 하는지


    private void LateUpdate()
    {
        if (!IsDirty || Rig == null) return;

        IsDirty = false;
        RenderPreview();
    }

    private void OnDestroy()
    {
        if (Rig != null) Destroy(Rig);
        if (PreviewTexture == null) return;

        PreviewTexture.Release();
        Destroy(PreviewTexture);
    }


    // 프리팹 모델로 미리보기 준비 — 모델이 없으면 꺼지고 false
    public bool Init(GameObject prefab)
    {
        Rig = new GameObject("ItemPreview_Rig");
        Rig.transform.position = RigPosition;

        int layer = LayerMask.NameToLayer(PreviewLayerName);
        if (prefab == null || layer < 0 || !CreateModel(prefab, layer, out Bounds bounds))
        {
            Destroy(Rig);
            gameObject.SetActive(false);
            return false;
        }

        Center   = bounds.center;
        Distance = bounds.extents.magnitude * FitMargin / Mathf.Sin(CameraFov * 0.5f * Mathf.Deg2Rad); // 어느 각도로 돌려도 칸 안에 들어오는 거리
        Rotation = StartRotation;

        CreateTexture();
        CreateCamera(layer, bounds.extents.magnitude);
        KeyLight  = CreateLight("KeyLight", 1.4f, layer);
        FillLight = CreateLight("FillLight", 0.5f, layer);

        RenderPreview();
        return true;
    }

    // 드래그한 만큼 회전 — 아이템 메이커와 같은 방향
    public void OnDrag(PointerEventData eventData)
    {
        Rotation.y += eventData.delta.x * DragSpeed;
        Rotation.x += eventData.delta.y * DragSpeed;
        IsDirty = true;
    }

    // 프리팹의 메쉬 · 머티리얼 · 상대 위치만 복사 (물리 · 상호작용 제외)
    private bool CreateModel(GameObject prefab, int layer, out Bounds bounds)
    {
        bounds = default;
        bool hasMesh = false;

        foreach (MeshRenderer source in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            if (sourceFilter == null || sourceFilter.sharedMesh == null) continue;

            Matrix4x4 matrix = prefab.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
            GameObject part = new GameObject(source.name) { layer = layer };
            part.transform.SetParent(Rig.transform, false);
            part.transform.SetLocalPositionAndRotation(matrix.GetPosition(), matrix.rotation);
            part.transform.localScale = matrix.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = sourceFilter.sharedMesh;

            MeshRenderer partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterials      = source.sharedMaterials;
            partRenderer.shadowCastingMode    = ShadowCastingMode.Off;
            partRenderer.receiveShadows       = false;
            partRenderer.lightProbeUsage      = LightProbeUsage.Off;
            partRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            if (hasMesh) bounds.Encapsulate(partRenderer.bounds);
            else bounds = partRenderer.bounds;
            hasMesh = true;
        }
        return hasMesh;
    }

    // UI 칸 크기에 맞는 렌더 텍스처 생성
    private void CreateTexture()
    {
        RawImage image = GetComponent<RawImage>();
        Rect rect = image.rectTransform.rect;
        PreviewTexture = new RenderTexture(Mathf.CeilToInt(rect.width) * TextureScale, Mathf.CeilToInt(rect.height) * TextureScale, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        PreviewTexture.antiAliasing = 2;
        image.texture = PreviewTexture;
    }

    // 직접 호출할 때만 찍는 전용 카메라 생성
    private void CreateCamera(int layer, float radius)
    {
        GameObject cameraObject = new GameObject("PreviewCamera") { layer = layer };
        cameraObject.transform.SetParent(Rig.transform, false);

        PreviewCamera = cameraObject.AddComponent<Camera>();
        PreviewCamera.enabled         = false;
        PreviewCamera.clearFlags      = CameraClearFlags.SolidColor;
        PreviewCamera.backgroundColor = Color.clear;
        PreviewCamera.cullingMask     = 1 << layer;
        PreviewCamera.fieldOfView     = CameraFov;
        PreviewCamera.nearClipPlane   = Mathf.Max(0.001f, Distance - radius * FitMargin);
        PreviewCamera.farClipPlane    = Distance + radius * FitMargin;
        PreviewCamera.allowHDR        = false;
        PreviewCamera.useOcclusionCulling = false;
        PreviewCamera.targetTexture   = PreviewTexture;

        UniversalAdditionalCameraData cameraData = PreviewCamera.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = false;
        cameraData.renderShadows        = false;
    }

    // 미리보기 레이어만 비추는 조명 생성
    private Light CreateLight(string lightName, float intensity, int layer)
    {
        GameObject lightObject = new GameObject(lightName) { layer = layer };
        lightObject.transform.SetParent(Rig.transform, false);

        Light previewLight = lightObject.AddComponent<Light>();
        previewLight.type        = LightType.Directional;
        previewLight.intensity   = intensity;
        previewLight.shadows     = LightShadows.None;
        previewLight.cullingMask = 1 << layer;
        return previewLight;
    }

    // 씬 조명 · 안개를 잠시 끄고 모델만 촬영
    private void RenderPreview()
    {
        Quaternion rotation = Quaternion.Euler(Rotation.x, Rotation.y, 0f);
        PreviewCamera.transform.SetPositionAndRotation(Center + rotation * (Vector3.back * Distance), rotation);
        KeyLight.transform.rotation  = rotation * Quaternion.Euler(40f, 40f, 0f);
        FillLight.transform.rotation = rotation * Quaternion.Euler(20f, -40f, 0f);

        Rig.SetActive(false); // 자기 조명이 씬 조명 목록에 잡히지 않게
        Light[] sceneLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        bool[] lightStates  = new bool[sceneLights.Length];
        bool fogState       = RenderSettings.fog;
        SphericalHarmonicsL2 ambientState = RenderSettings.ambientProbe;
        RenderTexture activeTexture = RenderTexture.active;

        try
        {
            for (int i = 0; i < sceneLights.Length; i++)
            {
                lightStates[i] = sceneLights[i].enabled;
                sceneLights[i].enabled = false;
            }

            SphericalHarmonicsL2 ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(AmbientColor);
            RenderSettings.ambientProbe = ambient;
            RenderSettings.fog = false;

            Rig.SetActive(true);
            PreviewCamera.Render();
        }
        finally
        {
            Rig.SetActive(false);
            RenderTexture.active = activeTexture;
            RenderSettings.fog = fogState;
            RenderSettings.ambientProbe = ambientState;
            for (int i = 0; i < sceneLights.Length; i++) sceneLights[i].enabled = lightStates[i];
        }
    }
}
