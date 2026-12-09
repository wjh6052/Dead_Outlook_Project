using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 빌드 후 처리 — GameData 아래 폴더(ItemData · RecipeData 등)를 빌드 폴더(exe 옆)로 복사 (Save는 복사 안 함)
public class BuildPostprocess_CopyGameData : IPostprocessBuildWithReport
{
    public int callbackOrder => 0; // 빌드 후 처리 실행 순서

    // 빌드가 끝나면 Unity가 자동 호출
    public void OnPostprocessBuild(BuildReport report)
    {
        string sourceRoot = "GameData";                                         // 프로젝트 루트 기준
        string buildDir   = Path.GetDirectoryName(report.summary.outputPath);    // exe가 있는 폴더
        string destRoot   = Path.Combine(buildDir, "GameData");

        if (!Directory.Exists(sourceRoot))
        {
            Debug.LogError($"[BuildPostprocess_CopyGameData] 복사할 폴더 없음: {sourceRoot} — 구글시트 업데이트 실행 필요");
            return;
        }

        foreach (string source in Directory.GetDirectories(sourceRoot))
        {
            string folderName = Path.GetFileName(source);
            if (folderName.Equals("Save", System.StringComparison.OrdinalIgnoreCase)) continue; // 세이브는 빌드에 넣지 않음

            string dest = Path.Combine(destRoot, folderName);

            // 이전 빌드의 데이터를 지우고 새로 복사
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            Directory.CreateDirectory(dest);
            foreach (string file in Directory.GetFiles(source, "*.json"))
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));

            Debug.Log($"[BuildPostprocess_CopyGameData] {folderName} 복사 완료 → {dest}");
        }
    }
}
