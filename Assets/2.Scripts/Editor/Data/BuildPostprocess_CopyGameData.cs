using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 빌드 후 처리 — GameData/ItemData를 빌드 폴더(exe 옆)로 복사 (Save는 복사 안 함)
public class BuildPostprocess_CopyGameData : IPostprocessBuildWithReport
{
    public int callbackOrder => 0; // 빌드 후 처리 실행 순서

    // 빌드가 끝나면 Unity가 자동 호출
    public void OnPostprocessBuild(BuildReport report)
    {
        string source   = Path.Combine("GameData", "ItemData");                // 프로젝트 루트 기준
        string buildDir = Path.GetDirectoryName(report.summary.outputPath);    // exe가 있는 폴더
        string dest     = Path.Combine(buildDir, "GameData", "ItemData");

        if (!Directory.Exists(source))
        {
            Debug.LogError($"[BuildPostprocess_CopyGameData] 복사할 폴더 없음: {source} — 구글시트 업데이트 실행 필요");
            return;
        }

        // 이전 빌드의 ItemData를 지우고 새로 복사
        if (Directory.Exists(dest)) Directory.Delete(dest, true);
        Directory.CreateDirectory(dest);
        foreach (string file in Directory.GetFiles(source, "*.json"))
            File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));

        Debug.Log($"[BuildPostprocess_CopyGameData] ItemData 복사 완료 → {dest}");
    }
}
