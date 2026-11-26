using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 좀비 머리 위 체력 바 — 어드민일 때 좀비가 생성 (Character_Zombie.Start), 표시만 함
public class WUI_ZombieHP : MonoBehaviour
{
    [Tooltip("머리 뼈 위로 띄울 높이 (m)")]
    [SerializeField] private float HeadOffset = 0.35f;
    [Tooltip("체력 비율만큼 채울 바 (Image Type = Filled)")]
    [SerializeField] private Image Fill_Image;
    [Tooltip("체력 숫자 (현재 / 최대)")]
    [SerializeField] private TextMeshProUGUI HP_TMP;
    [Tooltip("숨길 때 끌 내용 (캔버스 아래 묶음)")]
    [SerializeField] private GameObject Content;

    private Character_Zombie Zombie;   // 표시할 좀비
    private Transform        HeadBone; // 따라갈 머리 뼈
    private float            ShownHP = -1f; // 마지막으로 표시한 체력 — 바뀔 때만 갱신


    private void LateUpdate()
    {
        if (Zombie == null) return;

        bool show = Mgr_Game.Inst.IsAdmin && !Zombie.HP.IsEmpty; // 죽거나 어드민이 꺼지면 숨김
        if (Content.activeSelf != show) Content.SetActive(show);
        if (!show) return;

        // 머리 위 · 카메라 방향 (WUI_Interact와 같은 방식)
        transform.position = (HeadBone != null ? HeadBone.position : Zombie.transform.position) + Vector3.up * HeadOffset;
        Camera cam = Mgr_Camera.Inst.CameraController?.MainCamera;
        if (cam != null) transform.rotation = cam.transform.rotation;

        if (ShownHP == Zombie.HP.Current) return;
        ShownHP = Zombie.HP.Current;
        Fill_Image.fillAmount = Zombie.HP.Ratio;
        HP_TMP.text = $"{Mathf.CeilToInt(Zombie.HP.Current)} / {Mathf.CeilToInt(Zombie.HP.Max)}";
    }


    // 표시할 좀비 지정 — 생성 직후 호출
    public void Init(Character_Zombie zombie)
    {
        Zombie   = zombie;
        HeadBone = zombie.MeshComp.HeadBone;
    }
}
