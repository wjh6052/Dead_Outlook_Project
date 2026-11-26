using UnityEngine;

// 설치 · 해체 모드 키 안내 — 설치 모드 동안만 생성 (Mgr_UI/ShowBuildGuide)
public class UI_BuildGuide : MonoBehaviour
{
    [Tooltip("설치 모드 안내")] [SerializeField] private GameObject Install_Guide;
    [Tooltip("해체 모드 안내")] [SerializeField] private GameObject Demolish_Guide;
    [Tooltip("이동 모드 안내")] [SerializeField] private GameObject Move_Guide;


    // 안내 표시 — 종류에 맞는 안내만 켬
    public void Init(EBuildType type)
    {
        Install_Guide.SetActive(type == EBuildType.Install);
        Demolish_Guide.SetActive(type == EBuildType.Demolish);
        Move_Guide.SetActive(type == EBuildType.Move);
    }
}
