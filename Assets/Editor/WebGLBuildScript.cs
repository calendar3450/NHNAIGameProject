using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// WebGL 사전 점검 빌드 — MainMenu를 부팅 씬으로 지정해 Builds/WebGL에 출력한다.
    /// 에디터 메뉴(Game/Build/WebGL 사전 점검) 또는 배치 모드(-executeMethod)로 실행한다.
    /// EditorBuildSettings의 SampleScene 0번 문제를 우회하기 위해 씬 순서를 직접 지정한다.
    /// </summary>
    public static class WebGLBuildScript
    {
        private const string OutputPath = "Builds/WebGL";

        private static readonly string[] Scenes =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Development/Dev_Integration.unity",
            "Assets/Scenes/Development/Dev_ActionEnemy.unity",
            "Assets/Scenes/Development/Dev_CoreCard.unity",
        };

        [MenuItem("Game/Build/WebGL 사전 점검")]
        public static void BuildFromMenu()
        {
            BuildReport report = RunBuild();
            if (report.summary.result == BuildResult.Succeeded)
            {
                EditorUtility.RevealInFinder(OutputPath);
            }
        }

        // 배치 모드 진입점: -executeMethod Game.EditorTools.WebGLBuildScript.BuildBatch
        public static void BuildBatch()
        {
            BuildReport report = RunBuild();
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static BuildReport RunBuild()
        {
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log(
                $"[WebGLBuildScript] 결과: {summary.result} · 크기: {summary.totalSize / (1024 * 1024)}MB"
                + $" · 오류 {summary.totalErrors}건 · 경고 {summary.totalWarnings}건 · 소요 {summary.totalTime:mm\\:ss}");
            return report;
        }
    }
}
