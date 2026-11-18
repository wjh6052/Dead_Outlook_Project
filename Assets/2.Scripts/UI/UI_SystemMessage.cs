using TMPro;
using UnityEngine;

// 시스템 메시지 하나 — 화면 가운데 위에 띄운 뒤 정해진 시간이 지나면 삭제
public class UI_SystemMessage : MonoBehaviour
{
    [Tooltip("메시지 텍스트 (자식)")] [SerializeField] private TextMeshProUGUI Message_TMP;

    // 메시지 표시 — time초 뒤 삭제 (Mgr_UI/ShowSystemMessage에서 호출)
    public void Init(string message, float time)
    {
        Message_TMP.text = message;
        Destroy(gameObject, time); // time초 뒤 삭제
    }
}
