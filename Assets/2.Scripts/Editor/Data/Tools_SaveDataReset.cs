using System.IO;
using UnityEditor;
using UnityEngine;

// 세이브 초기화 — SaveData 폴더를 통째로 지움 (게임 데이터 · 음량 설정은 그대로)
public static class Tools_SaveDataReset
{
    [MenuItem("Tools/Dead Outlook/데이터/세이브 초기화")]
    public static void ResetSaveData()
    {
        // 플레이 중에는 자동 저장이 바로 다시 만들어서 막음
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("세이브 초기화", "플레이를 멈춘 뒤 사용하세요.", "확인");
            return;
        }

        string saveRoot = Path.Combine(Path.GetDirectoryName(Application.dataPath), "SaveData"); // Mgr_Save의 세이브 루트와 같음
        if (!Directory.Exists(saveRoot))
        {
            EditorUtility.DisplayDialog("세이브 초기화", $"지울 세이브가 없습니다.\n{saveRoot}", "확인");
            return;
        }

        // 확인 — 지울 경로와 세이브 목록
        string[] saves = Directory.GetDirectories(saveRoot);
        string   list  = saves.Length > 0 ? string.Join(", ", System.Array.ConvertAll(saves, Path.GetFileName)) : "(폴더 없음 — 파일만 있음)";
        if (!EditorUtility.DisplayDialog("세이브 초기화",
                $"저장 데이터를 모두 지웁니다. 되돌릴 수 없습니다.\n\n경로 : {saveRoot}\n세이브 : {list}", "지우기", "취소"))
            return;

        try
        {
            Directory.Delete(saveRoot, true);
            Debug.Log($"[Tools_SaveDataReset] 세이브 초기화 완료 — {saveRoot}");
            EditorUtility.DisplayDialog("세이브 초기화", "저장 데이터를 지웠습니다.", "확인");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[Tools_SaveDataReset] 세이브 초기화 실패 — {saveRoot}\n{e.Message}");
            EditorUtility.DisplayDialog("세이브 초기화", $"지우지 못했습니다.\n{e.Message}", "확인");
        }
    }
}
