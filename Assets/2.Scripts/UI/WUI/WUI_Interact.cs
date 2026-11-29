using TMPro;
using UnityEngine;

// 월드 공간에 표시되는 상호작용 UI — Mgr_PlayerController가 포커스 변경 시 호출
public class WUI_Interact : MonoBehaviour
{
    [SerializeField] private GameObject     Interact_Dot;
    [SerializeField] private TextMeshProUGUI InteractName_TMP;

    private Interactable CurrentTarget; // 현재 표시 중인 대상 — 플레이어 이동에 따라 앞면 위치 실시간 갱신

    private void Awake()
    {
        this.gameObject.SetActive(false);
        Interact_Dot.SetActive(true);
    }

    private void LateUpdate()
    {
        if (CurrentTarget != null) transform.position = CurrentTarget.InteractUIPosition;
        transform.rotation = Mgr_Camera.Inst.CameraController.MainCamera.transform.rotation;
    }

    public void Show(bool show, Interactable target = null, string interactText = "")
    {
        CurrentTarget = show ? target : null;
        this.gameObject.SetActive(show);
        if (show && target != null)
        {
            this.transform.position = target.InteractUIPosition;
            InteractName_TMP.text   = interactText; // 문구는 대상이 정함 (Interactable/GetInteractText)
        }
    }

    
}
