using System.Collections;
using UnityEngine;

// 사망 연출 — 위아래 눈꺼풀이 닫히며 화면이 어두워짐 (Mgr_UI로 생성), 표시만
public class UI_DeathFade : MonoBehaviour
{
    [Tooltip("위 눈꺼풀 — 프리팹에서는 화면 위쪽 밖에 둠")]       [SerializeField] private RectTransform TopLid;
    [Tooltip("아래 눈꺼풀 — 프리팹에서는 화면 아래쪽 밖에 둠")]    [SerializeField] private RectTransform BottomLid;
    [Tooltip("화면 전체 어둡기 (검은 이미지)")]                  [SerializeField] private CanvasGroup   Dark;
    [Tooltip("눈 감기는 시간 (초)")]                            [SerializeField] private float CloseTime = 3f;
    [Tooltip("다 감겼을 때 눈꺼풀이 화면 안으로 들어오는 거리 (화면 높이 비율)")] [SerializeField] private float Travel = 0.76f;
    [Tooltip("시간별 눈 감긴 정도 (가로 0~1 진행, 세로 0 뜸 ~ 1 감김)")]
    [SerializeField] private AnimationCurve CloseCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 0.55f), new Keyframe(0.55f, 0.35f), new Keyframe(1f, 1f));
    [Tooltip("시간별 화면 어둡기 (가로 0~1 진행, 세로 0 ~ 1)")]
    [SerializeField] private AnimationCurve DarkCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.6f, 0.35f), new Keyframe(1f, 1f));

    private Vector2 TopLidAnchor;    // 위 눈꺼풀 처음 앵커 세로 (min, max) — 화면 밖
    private Vector2 BottomLidAnchor; // 아래 눈꺼풀 처음 앵커 세로 (min, max) — 화면 밖


    private void Awake()
    {
        TopLidAnchor    = new Vector2(TopLid.anchorMin.y, TopLid.anchorMax.y);
        BottomLidAnchor = new Vector2(BottomLid.anchorMin.y, BottomLid.anchorMax.y);
    }


    // 연출 — CloseTime 동안 눈이 감기며 어두워짐 (끝나면 검은 화면 유지, 삭제는 Mgr_UI/HideDeathFade)
    public IEnumerator C_Play()
    {
        for (float t = 0f; t < CloseTime; t += Time.deltaTime) { Apply(t / CloseTime); yield return null; }
        Apply(1f);
    }

    // 진행도(0~1)에 맞춰 눈꺼풀 위치 · 어둡기 적용
    private void Apply(float progress)
    {
        float close = CloseCurve.Evaluate(progress) * Travel; // 눈꺼풀이 들어온 거리 (화면 높이 비율)
        MoveLid(TopLid, TopLidAnchor, -close);
        MoveLid(BottomLid, BottomLidAnchor, close);
        Dark.alpha = DarkCurve.Evaluate(progress);
    }

    // 눈꺼풀을 처음 앵커에서 세로로 offset만큼 옮김 (화면 높이 비율)
    private static void MoveLid(RectTransform lid, Vector2 baseAnchor, float offset)
    {
        lid.anchorMin = new Vector2(lid.anchorMin.x, baseAnchor.x + offset);
        lid.anchorMax = new Vector2(lid.anchorMax.x, baseAnchor.y + offset);
    }
}
