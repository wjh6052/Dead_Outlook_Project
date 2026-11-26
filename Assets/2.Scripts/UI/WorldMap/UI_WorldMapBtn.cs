using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 지도 위 출격지 버튼 — 맵 이름 표시 · 누르면 출격 요청만 (판단 · 확인 창 · 전환은 Mgr_PlayerController/RequestDeploy)
[RequireComponent(typeof(Button))]
public class UI_WorldMapBtn : MonoBehaviour
{
    [Tooltip("갈 맵")]                    [SerializeField] private EScene          TargetScene = EScene.Field;
    [Tooltip("이름 글자 (없으면 비워둠)")] [SerializeField] private TextMeshProUGUI Name_TMP;


    private void Awake()
    {
        if (Name_TMP != null) Name_TMP.text = Mgr_Map.GetMapName(TargetScene);

        GetComponent<Button>().onClick.AddListener(() => Mgr_PlayerController.Inst.RequestDeploy(TargetScene));
    }
}
