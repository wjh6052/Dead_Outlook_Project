using System.Collections;
using UnityEngine;

// 씬 컨트롤러 공통 부모 — 씬이 열리면 담당 매니저에 등록, 매니저가 C_SceneSetUp을 실행 · 대기해서 준비
public abstract class SceneController : MonoBehaviour
{
    #region 등록

    // 씬이 열리면 담당 매니저에 등록
    protected virtual void Start() => RegisterToMgr();
    protected abstract void RegisterToMgr();      // 매니저에 등록 (구현 필수) — Start에서 호출

    #endregion


    #region 준비

    // 준비 — 담당 매니저가 실행 · 대기, 결과를 onComplete로 전달 (true = 문제없음, 자식이 반드시 구현 · 마지막에 onComplete 호출 필수)
    public abstract IEnumerator C_SceneSetUp(System.Action<bool> onComplete);

    #endregion


    #region 해제

    // 씬이 닫히면 담당 매니저에 해제
    protected virtual void OnDestroy() => UnregisterFromMgr();
    protected virtual  void UnregisterFromMgr() { } // 매니저에서 해제 (필요한 씬만 덮어쓰기)

    #endregion
}
